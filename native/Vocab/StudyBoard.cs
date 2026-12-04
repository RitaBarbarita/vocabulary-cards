using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vocab
{
    // A board: a free canvas of blocks (words, text, dialogues, exercises). Stored in boards.json.
    public sealed class StudyBoard
    {
        public string id { get; set; }
        public string title { get; set; }
        public string description { get; set; }
        public long updatedAt { get; set; }
        public string folder { get; set; }          // BoardFolder.id, "" = top level
        public List<BoardBlock> blocks { get; set; }
        public List<BoardLink> links { get; set; }  // arrows between blocks
        public string icon { get; set; }            // pixel icon before the title, "" = none
        public string iconColor { get; set; }

        public StudyBoard()
        {
            id = Guid.NewGuid().ToString("N");
            title = "Untitled board";
            description = "";
            folder = "";
            blocks = new List<BoardBlock>();
            links = new List<BoardLink>();
            icon = "";
            iconColor = "";
        }

        public StudyBoard Copy()
        {
            return Json.Read<StudyBoard>(Json.Write(this));
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new InvalidDataException("A board has no ID. Your board file has been kept.");
            title = title ?? "Untitled board";
            description = description ?? "";
            folder = folder ?? "";
            icon = PixelIcons.Exists(icon) ? icon : "";
            iconColor = PixelIcons.ValidColor(iconColor) ? iconColor : "";
            blocks = blocks ?? new List<BoardBlock>();
            if (blocks.Any(b => b == null))
                throw new InvalidDataException("Invalid board block. Your board file has been kept.");
            foreach (var block in blocks)
                block.Normalize();

            // Arrows to blocks that no longer exist are dropped; one arrow per pair and direction.
            var ids = new HashSet<string>(blocks.Select(b => b.id));
            links = (links ?? new List<BoardLink>())
                .Where(l => l != null && ids.Contains(l.from) && ids.Contains(l.to) && l.from != l.to)
                .GroupBy(l => l.from + ">" + l.to)
                .Select(g => g.First())
                .ToList();
            foreach (var link in links)
            {
                if (string.IsNullOrWhiteSpace(link.id))
                    link.id = Guid.NewGuid().ToString("N");
                link.Normalize();
            }
        }

        public override string ToString()
        {
            return title;
        }
    }

    // An arrow from one block to another. Style, thickness and colour are optional:
    // arrows from older versions have none of them and keep the original look (solid, 2 px, dark grey).
    public sealed class BoardLink
    {
        public static readonly string[] Styles = { "solid", "dash", "dot" };
        public static readonly double[] Thicknesses = { 1, 2, 3, 4 };
        public const double DefaultThickness = 2;

        public string id { get; set; }
        public string from { get; set; }
        public string to { get; set; }
        public string style { get; set; }      // null = solid
        public double thickness { get; set; }  // 0 = 2 px
        public string color { get; set; }      // null = dark grey

        public BoardLink()
        {
            id = Guid.NewGuid().ToString("N");
        }

        // Methods, not properties: the serializer would write a property "Style" next to "style", and .NET's
        // JavaScriptSerializer matches names ignoring case, so reading such a file back would fail.
        public string LineStyle()
        {
            return Styles.Contains(style) ? style : "solid";
        }

        public double LineWidth()
        {
            return thickness > 0 ? thickness : DefaultThickness;
        }

        public void Normalize()
        {
            if (style != null && !Styles.Contains(style))
                style = null;
            if (double.IsNaN(thickness) || double.IsInfinity(thickness) || thickness < 0)
                thickness = 0;
            thickness = Math.Min(thickness, 8);
            if (color != null && !PixelIcons.ValidColor(color))
                color = null;
        }
    }
}
