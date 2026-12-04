using System;
using System.Collections.Generic;
using System.Linq;

namespace Vocab
{
    // Content of a "table" block. Column widths are relative (the table always fills the block).
    public sealed class BoardTable
    {
        public const double DefaultWidth = 100;

        public List<double> widths { get; set; }
        public List<List<BoardCell>> rows { get; set; }
        public bool header { get; set; }   // first row drawn as a header

        public BoardTable()
        {
            widths = new List<double>();
            rows = new List<List<BoardCell>>();
            header = true;
        }

        // A method, so it is not written to boards.json (see BoardLink.LineStyle).
        public int ColumnCount()
        {
            return widths.Count;
        }

        public static BoardTable Create(int rowCount, int columnCount)
        {
            var table = new BoardTable();
            for (int c = 0; c < columnCount; c++)
                table.widths.Add(DefaultWidth);
            for (int r = 0; r < rowCount; r++)
                table.rows.Add(Enumerable.Range(0, columnCount).Select(i => new BoardCell()).ToList());
            return table;
        }

        public const int MaxRows = 60;
        public const int MaxColumns = 12;

        public void InsertRow(int at)
        {
            if (rows.Count >= MaxRows)
                return;
            at = Math.Max(0, Math.Min(rows.Count, at));
            rows.Insert(at, Enumerable.Range(0, ColumnCount()).Select(i => new BoardCell()).ToList());
        }

        public void RemoveRow(int at)
        {
            if (rows.Count > 1 && at >= 0 && at < rows.Count)
                rows.RemoveAt(at);
        }

        public void InsertColumn(int at)
        {
            if (ColumnCount() >= MaxColumns)
                return;
            at = Math.Max(0, Math.Min(ColumnCount(), at));
            widths.Insert(at, DefaultWidth);
            foreach (var row in rows)
                row.Insert(at, new BoardCell());
        }

        public void RemoveColumn(int at)
        {
            if (ColumnCount() <= 1 || at < 0 || at >= ColumnCount())
                return;
            widths.RemoveAt(at);
            foreach (var row in rows)
                row.RemoveAt(at);
        }

        // Every row gets exactly one cell per column; widths stay within sensible limits.
        public void Normalize()
        {
            rows = (rows ?? new List<List<BoardCell>>()).Where(r => r != null).ToList();
            widths = widths ?? new List<double>();
            int columns = Math.Max(widths.Count, rows.Count == 0 ? 0 : rows.Max(r => r.Count));
            columns = Math.Max(1, Math.Min(MaxColumns, columns));
            while (widths.Count < columns)
                widths.Add(DefaultWidth);
            if (widths.Count > columns)
                widths.RemoveRange(columns, widths.Count - columns);
            for (int i = 0; i < widths.Count; i++)
                widths[i] = double.IsNaN(widths[i]) || double.IsInfinity(widths[i]) ? DefaultWidth : Math.Max(10, Math.Min(1000, widths[i]));
            if (rows.Count == 0)
                rows.Add(new List<BoardCell>());
            if (rows.Count > MaxRows)
                rows.RemoveRange(MaxRows, rows.Count - MaxRows);
            foreach (var row in rows)
            {
                for (int i = 0; i < row.Count; i++)
                    row[i] = row[i] ?? new BoardCell();
                while (row.Count < columns)
                    row.Add(new BoardCell());
                if (row.Count > columns)
                    row.RemoveRange(columns, row.Count - columns);
                foreach (var cell in row)
                    cell.Normalize();
            }
        }
    }

    public sealed class BoardCell
    {
        public string text { get; set; }
        public List<BoardRun> runs { get; set; }

        public BoardCell()
        {
            text = "";
            runs = new List<BoardRun>();
        }

        public void Normalize()
        {
            text = text ?? "";
            runs = BoardRich.Clean(runs);
        }
    }

    // A node of a mind map block. The node with parent "" is the centre; x/y is the node's centre
    // in the map's own coordinates (the block scales the whole map to fit).
    public sealed class BoardNode
    {
        public string id { get; set; }
        public string parent { get; set; }
        public string text { get; set; }
        public double x { get; set; }
        public double y { get; set; }
        public string color { get; set; }  // one of MapColors, "" = default
        public string card { get; set; }   // linked vocabulary card, "" = none

        public BoardNode()
        {
            id = Guid.NewGuid().ToString("N");
            parent = "";
            text = "";
            color = "";
            card = "";
        }
    }

    public static class BoardMap
    {
        public static List<BoardNode> Create(string centre)
        {
            return new List<BoardNode> { new BoardNode { text = centre, x = 0, y = 0 } };
        }

        public static BoardNode Root(List<BoardNode> nodes)
        {
            return nodes.FirstOrDefault(n => n.parent == "");
        }

        // One centre; every other node hangs from an existing node without loops; unique ids.
        public static List<BoardNode> Normalize(List<BoardNode> nodes)
        {
            var list = (nodes ?? new List<BoardNode>()).Where(n => n != null).ToList();
            var seen = new HashSet<string>();
            foreach (var node in list)
            {
                if (string.IsNullOrWhiteSpace(node.id) || !seen.Add(node.id))
                {
                    node.id = Guid.NewGuid().ToString("N");
                    seen.Add(node.id);
                }
                node.text = node.text ?? "";
                node.color = node.color ?? "";
                node.card = node.card ?? "";
                node.parent = node.parent ?? "";
                node.x = Finite(node.x);
                node.y = Finite(node.y);
            }
            if (list.Count == 0)
                return Create("Topic");

            var root = list.FirstOrDefault(n => n.parent == "") ?? list[0];
            foreach (var node in list)
            {
                if (node != root && (node.parent == "" || !seen.Contains(node.parent) || node.parent == node.id))
                    node.parent = root.id;
            }
            root.parent = "";
            var byId = list.ToDictionary(n => n.id);
            foreach (var node in list)
            {
                // A loop (a -> b -> a) never reaches the centre: such a node is attached to the centre.
                var path = new HashSet<string>();
                for (var current = node; current != null && current.parent != ""; current = byId[current.parent])
                {
                    if (!path.Add(current.id))
                    {
                        node.parent = root.id;
                        break;
                    }
                }
            }
            return list.Take(300).ToList();
        }

        // A new branch next to its parent, pointing away from the centre, at the first angle not too close to a sibling.
        public static BoardNode AddChild(List<BoardNode> nodes, string parentId, string text)
        {
            var parent = nodes.FirstOrDefault(n => n.id == parentId) ?? Root(nodes);
            var grand = nodes.FirstOrDefault(n => n.id == parent.parent);
            double baseAngle = grand == null ? 0 : Math.Atan2(parent.y - grand.y, parent.x - grand.x);
            double distance = grand == null ? 170 : 140;
            var taken = nodes.Where(n => n.parent == parent.id).Select(n => Math.Atan2(n.y - parent.y, n.x - parent.x)).ToList();
            if (grand != null)
                taken.Add(Math.Atan2(grand.y - parent.y, grand.x - parent.x));
            double best = baseAngle;
            for (int step = 0; step < 24; step++)
            {
                // 0, +15°, -15°, +30°, ... around the outward direction (the centre's children go all round).
                double offset = (step + 1) / 2 * (Math.PI / 12) * (step % 2 == 0 ? 1 : -1);
                double angle = baseAngle + offset;
                if (taken.All(t => AngleBetween(t, angle) > Math.PI / 7))
                {
                    best = angle;
                    break;
                }
            }
            var node = new BoardNode
            {
                parent = parent.id,
                text = text ?? "",
                x = Math.Round(parent.x + Math.Cos(best) * distance),
                y = Math.Round(parent.y + Math.Sin(best) * distance * 0.75)
            };
            nodes.Add(node);
            return node;
        }

        private static double AngleBetween(double a, double b)
        {
            double d = Math.Abs(a - b) % (2 * Math.PI);
            return d > Math.PI ? 2 * Math.PI - d : d;
        }

        // Removes a branch with everything hanging from it. The centre cannot be removed.
        public static bool Remove(List<BoardNode> nodes, string id)
        {
            var node = nodes.FirstOrDefault(n => n.id == id);
            if (node == null || node.parent == "")
                return false;
            var gone = new HashSet<string>(Subtree(nodes, id).Select(n => n.id));
            nodes.RemoveAll(n => gone.Contains(n.id));
            return true;
        }

        // Moves a node; its branches move with it.
        public static void Move(List<BoardNode> nodes, string id, double dx, double dy)
        {
            foreach (var node in Subtree(nodes, id))
            {
                node.x = Math.Max(-5000, Math.Min(5000, node.x + dx));
                node.y = Math.Max(-5000, Math.Min(5000, node.y + dy));
            }
        }

        // Hangs a branch from another node. Not allowed into its own branches.
        public static bool Reparent(List<BoardNode> nodes, string id, string parentId)
        {
            var node = nodes.FirstOrDefault(n => n.id == id);
            if (node == null || node.parent == "" || node.id == parentId || !nodes.Any(n => n.id == parentId))
                return false;
            if (Subtree(nodes, id).Any(n => n.id == parentId))
                return false;
            node.parent = parentId;
            return true;
        }

        public static IEnumerable<BoardNode> Subtree(List<BoardNode> nodes, string id)
        {
            var result = new List<BoardNode>();
            var queue = new Queue<string>();
            queue.Enqueue(id);
            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                var node = nodes.FirstOrDefault(n => n.id == current);
                if (node == null)
                    continue;
                result.Add(node);
                foreach (var child in nodes.Where(n => n.parent == current))
                    queue.Enqueue(child.id);
            }
            return result;
        }

        private static double Finite(double value)
        {
            return double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Max(-5000, Math.Min(5000, value));
        }
    }
}
