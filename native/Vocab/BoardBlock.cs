using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Vocab
{
    // One block on a board. Which fields are used depends on kind:
    //   words    - words (copied from cards), display = "words" | "translation"
    //   text     - text + runs (formatting)
    //   dialogue - lines + lineRuns (formatting per line)
    //   cloze    - text, one sentence per line, answers in [[double brackets]]
    //   forms    - text, one sentence per line, choices in {{right|wrong|wrong}}
    //   choice   - questions (text/options/answer kept for files from older versions)
    //   note     - text + runs, shown as a yellow sticky note
    //   image    - image (file name in the board images folder) + text as caption
    //   table    - table (rows of formatted cells)
    //   mindmap  - nodes (centre and branches)
    // Any block can carry a pixel icon in its title bar (icon, iconColor, iconSize).
    public sealed class BoardBlock
    {
        public static readonly string[] Kinds = { "words", "text", "note", "image", "table", "mindmap", "dialogue", "cloze", "forms", "choice" };
        // "details" (translation + notes) existed up to 1.3.5; such blocks are shown with translation.
        private static readonly string[] Displays = { "words", "translation" };

        public string id { get; set; }
        public string kind { get; set; }
        public string title { get; set; }
        public string text { get; set; }
        public string answer { get; set; }
        public string display { get; set; }
        public string image { get; set; }

        // Old layout hint: 1 = half width, 2 = full width. Now derived from width.
        public int span { get; set; }

        // Position and size on the canvas; x/y = -1 means "not placed yet".
        public double x { get; set; }
        public double y { get; set; }
        public double width { get; set; }
        public double height { get; set; }

        public List<BoardRun> runs { get; set; }
        public List<List<BoardRun>> lineRuns { get; set; }
        public List<BoardQuestion> questions { get; set; }
        public List<string> options { get; set; }
        public List<BoardWord> words { get; set; }
        public List<Line> lines { get; set; }
        public BoardTable table { get; set; }
        public List<BoardNode> nodes { get; set; }

        // Word-to-card suggestions the user turned down ("card id|text in lower case"), so they are not offered again.
        public List<string> ignored { get; set; }

        public string icon { get; set; }       // pixel icon name, "" = the default icon of the block type
        public string iconColor { get; set; }  // "#RRGGBB", "" = the icon's own colour
        public int iconSize { get; set; }      // 16, 32 or 48; 0 = 16

        public BoardBlock()
        {
            id = Guid.NewGuid().ToString("N");
            kind = "text";
            title = "Text";
            text = "";
            answer = "";
            display = "translation";
            image = "";
            span = 2;
            x = -1;
            y = -1;
            width = 0;
            height = 0;
            runs = new List<BoardRun>();
            lineRuns = new List<List<BoardRun>>();
            questions = new List<BoardQuestion>();
            options = new List<string>();
            words = new List<BoardWord>();
            lines = new List<Line>();
            table = null;
            nodes = null;
            ignored = new List<string>();
            icon = "";
            iconColor = "";
            iconSize = 0;
        }

        public BoardBlock Copy()
        {
            return Json.Read<BoardBlock>(Json.Write(this));
        }

        // Repairs what can be repaired; refuses files that are clearly damaged rather than guessing.
        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(id))
                id = Guid.NewGuid().ToString("N");
            if (!Kinds.Contains(kind))
                throw new InvalidDataException("Unknown board block type. Your board file has been kept.");

            title = title ?? "";
            text = text ?? "";
            answer = answer ?? "";
            image = image ?? "";
            runs = BoardRich.Clean(runs);
            lineRuns = (lineRuns ?? new List<List<BoardRun>>()).Select(BoardRich.Clean).ToList();
            ignored = (ignored ?? new List<string>()).Where(i => !string.IsNullOrEmpty(i)).Distinct().ToList();
            icon = PixelIcons.Exists(icon) ? icon : "";
            iconColor = PixelIcons.ValidColor(iconColor) ? iconColor : "";
            iconSize = iconSize == 32 || iconSize == 48 ? iconSize : 16;
            if (kind == "table")
            {
                table = table ?? BoardTable.Create(3, 2);
                table.Normalize();
            }
            if (kind == "mindmap")
                nodes = BoardMap.Normalize(nodes);

            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(width) || !IsFinite(height))
                throw new InvalidDataException("Invalid board geometry. Your file has been kept.");
            x = Clamp(x, -1, 30000);
            y = Clamp(y, -1, 30000);
            width = Clamp(width, 0, 2000);
            height = Clamp(height, 0, 10000);
            span = span == 1 ? 1 : 2;
            if (!Displays.Contains(display))
                display = "translation";

            questions = questions ?? new List<BoardQuestion>();
            if (questions.Any(q => q == null || q.text == null || q.options == null || q.options.Any(o => o == null) || q.answer == null))
                throw new InvalidDataException("Invalid question content. Your board file has been kept.");

            options = options ?? new List<string>();
            words = words ?? new List<BoardWord>();
            lines = lines ?? new List<Line>();
            if (words.Any(w => w == null) || lines.Any(l => l == null) || options.Any(o => o == null))
                throw new InvalidDataException("Invalid board content. Your board file has been kept.");
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }
    }
}
