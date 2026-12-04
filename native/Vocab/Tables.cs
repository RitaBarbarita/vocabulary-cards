using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Vocab
{
    // Import and export of card tables: pasted text, CSV/TSV, .xlsx and old .xls (see Biff).
    public static class Tables
    {
        public static readonly string[] Fields =
        {
            "english", "russian", "synonyms", "antonyms", "example", "explanation", "grammar", "sections", "topics",
            "level", "status", "register", "favorite", "dialogA", "dialogB"
        };

        public static readonly string[] Labels =
        {
            "Word or Phrase", "Translation", "Synonyms / Similar", "Antonyms / Opposite", "Example", "Explanation",
            "Grammar", "Sections", "Topics", "Level", "Status", "Register", "Favorite", "Dialogue — A", "Dialogue — B"
        };

        // Column headers recognised for each field (after Header() normalisation), in the order of Fields.
        private static readonly string[][] aliases =
        {
            new[] { "english", "word", "phrase", "wordorphrase", "английский", "слово", "фраза" },
            new[] { "translation", "russian", "перевод", "русский" },
            new[] { "synonyms", "synonymssimilar", "similar", "синонимы" },
            new[] { "antonyms", "antonymsopposite", "opposite", "антонимы" },
            new[] { "example", "examples", "пример", "примеры" },
            new[] { "explanation", "note", "definition", "объяснение", "пояснение", "значение" },
            new[] { "grammar", "grammarnote", "грамматика" },
            new[] { "section", "sections", "раздел", "разделы" },
            new[] { "topic", "topics", "тема", "темы" },
            new[] { "level", "уровень" },
            new[] { "status", "статус" },
            new[] { "register", "регистр", "стиль" },
            new[] { "favorite", "favourite", "избранное" },
            new[] { "dialoga", "dialoguea", "диалога", "репликаа" },
            new[] { "dialogb", "dialogueb", "диалогб", "репликаб" }
        };

        private static readonly string[] KnownStatuses = { "known", "know it", "знаю", "изучено" };
        private static readonly string[] LearningStatuses = { "learning", "almost", "учу", "изучаю" };
        private static readonly string[] FavoriteMarks = { "true", "yes", "1", "да", "избранное", "★" };

        private static readonly XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace relationshipsNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        // "Word or Phrase" -> "wordorphrase", "Объяснение" -> "объяснение".
        public static string Header(string s)
        {
            return Regex.Replace((s ?? "").ToLowerInvariant().Trim().Replace('ё', 'е'), "[^a-zа-я0-9]", "");
        }

        // For each field, the index of the matching column or -1.
        public static int[] Map(IList<string> headers)
        {
            var normalized = headers.Select(Header).ToList();
            return aliases.Select(names => normalized.FindIndex(names.Contains)).ToArray();
        }

        // Parses pasted cells or a CSV/TSV file. The separator is a tab if there is one,
        // otherwise ';' or ',' depending on which occurs more often in the first line.
        public static List<List<string>> Parse(string text)
        {
            char separator = DetectSeparator(text);
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '"')
                {
                    if (quoted && i + 1 < text.Length && text[i + 1] == '"')
                    {
                        cell.Append('"');
                        i++;
                    }
                    else
                    {
                        quoted = !quoted;
                    }
                }
                else if (!quoted && (ch == separator || ch == '\n' || ch == '\r'))
                {
                    row.Add(cell.ToString());
                    cell.Clear();
                    if (ch == separator)
                        continue;
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                        i++;
                    AddIfNotBlank(rows, row);
                    row = new List<string>();
                }
                else
                {
                    cell.Append(ch);
                }
            }
            row.Add(cell.ToString());
            AddIfNotBlank(rows, row);
            return rows;
        }

        private static char DetectSeparator(string text)
        {
            if (text.Contains('\t'))
                return '\t';
            string firstLine = text.Split('\n').First();
            return firstLine.Count(ch => ch == ';') > firstLine.Count(ch => ch == ',') ? ';' : ',';
        }

        private static void AddIfNotBlank(List<List<string>> rows, List<string> row)
        {
            if (row.Any(v => v.Trim().Length > 0))
                rows.Add(row);
        }

        public static string Tsv(IEnumerable<IEnumerable<string>> rows)
        {
            return string.Join("\n", rows.Select(row => string.Join("\t", row.Select(TsvCell))));
        }

        private static string TsvCell(string value)
        {
            if (value == null)
                return "";
            if (value.IndexOfAny(new[] { '\t', '\n', '"' }) < 0)
                return value;
            return '"' + value.Replace("\"", "\"\"") + '"';
        }

        // "Verbs; Idioms, Slang" -> [Verbs, Idioms, Slang]
        public static List<string> Split(string value)
        {
            return Regex.Split(value ?? "", "[;|,]")
                .Select(v => v.Trim())
                .Where(v => v.Length > 0)
                .Distinct()
                .ToList();
        }

        public static string Status(string value)
        {
            string text = (value ?? "").ToLowerInvariant();
            if (KnownStatuses.Contains(text))
                return "known";
            if (LearningStatuses.Contains(text))
                return "learning";
            return "new";
        }

        // map[i] is the column for Fields[i] (-1 = not imported). New cards go to the top of the list.
        public static List<Card> Import(List<List<string>> rows, int[] map, bool skip, Store store, out int skipped)
        {
            if (rows.Count < 2 || map.Length != Fields.Length || map[0] < 0)
                throw new InvalidDataException("Choose the Word or Phrase column.");

            var existing = new HashSet<string>(store.Data.cards.Select(c => (c.english ?? "").Trim()), StringComparer.OrdinalIgnoreCase);
            var imported = new List<Card>();
            skipped = 0;

            foreach (var row in rows.Skip(1))
            {
                var cells = row;
                Func<int, string> cell = field => map[field] < 0 || map[field] >= cells.Count ? "" : cells[map[field]].Trim();

                string word = cell(0);
                if (word.Length == 0 || (skip && existing.Contains(word)))
                {
                    skipped++;
                    continue;
                }

                var card = new Card
                {
                    english = word,
                    russian = cell(1),
                    synonyms = cell(2),
                    antonyms = cell(3),
                    example = cell(4),
                    explanation = cell(5),
                    grammar = cell(6),
                    sections = Split(cell(7)),
                    topics = Split(cell(8)),
                    level = cell(9),
                    status = Status(cell(10)),
                    register = cell(11),
                    favorite = FavoriteMarks.Contains(cell(12).ToLowerInvariant())
                };

                string lineA = cell(13), lineB = cell(14);
                if (lineA.Length > 0 || lineB.Length > 0)
                {
                    var dialogue = new Dialogue();
                    if (lineA.Length > 0)
                        dialogue.lines.Add(new Line { speaker = "A", text = lineA });
                    if (lineB.Length > 0)
                        dialogue.lines.Add(new Line { speaker = "B", text = lineB });
                    card.dialogs.Add(dialogue);
                }

                imported.Add(card);
                existing.Add(word);
                store.RegisterTags(card);
            }

            store.Data.cards.InsertRange(0, imported);
            store.Save();
            return imported;
        }

        // Header row plus one row per card; the dialogue columns are import-only.
        public static IEnumerable<string[]> Export(IEnumerable<Card> cards)
        {
            yield return Labels.Take(13).ToArray();
            foreach (var c in cards)
            {
                yield return new[]
                {
                    c.english, c.russian, c.synonyms, c.antonyms, c.example, c.explanation, c.grammar,
                    string.Join("; ", c.sections), string.Join("; ", c.topics),
                    c.level, Defaults.Status(c.status), c.register, c.favorite ? "Yes" : "No"
                };
            }
        }

        // 0 -> A, 25 -> Z, 26 -> AA
        public static string Column(int index)
        {
            string name = "";
            for (int n = index + 1; n > 0; n = (n - 1) / 26)
                name = (char)('A' + (n - 1) % 26) + name;
            return name;
        }

        // Minimal .xlsx: one sheet, inline strings, frozen header row.
        public static void WriteXlsx(string file, IEnumerable<IEnumerable<string>> data)
        {
            using (var stream = File.Open(file, FileMode.Create, FileAccess.Write))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                Action<string, string> write = (name, text) =>
                {
                    using (var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
                        writer.Write(text);
                };

                write("[Content_Types].xml",
                    "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                    + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                    + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                    + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
                    + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
                    + "</Types>");
                write("_rels/.rels",
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
                    + "</Relationships>");
                write("xl/workbook.xml",
                    "<workbook xmlns=\"" + ns + "\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
                    + "<sheets><sheet name=\"Vocabulary\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                write("xl/_rels/workbook.xml.rels",
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
                    + "</Relationships>");
                write("xl/worksheets/sheet1.xml", new XDocument(Worksheet(data)).ToString());
            }
        }

        private static XElement Worksheet(IEnumerable<IEnumerable<string>> data)
        {
            var frozenHeader = new XElement(ns + "sheetViews",
                new XElement(ns + "sheetView", new XAttribute("workbookViewId", 0),
                    new XElement(ns + "pane",
                        new XAttribute("ySplit", 1),
                        new XAttribute("topLeftCell", "A2"),
                        new XAttribute("state", "frozen"))));

            var columns = new XElement(ns + "cols", Enumerable.Range(1, 13).Select(i => new XElement(ns + "col",
                new XAttribute("min", i),
                new XAttribute("max", i),
                new XAttribute("width", i < 3 ? 28 : 35),
                new XAttribute("customWidth", 1))));

            var rows = new XElement(ns + "sheetData");
            int rowNumber = 0;
            foreach (var values in data)
            {
                rowNumber++;
                var row = new XElement(ns + "row", new XAttribute("r", rowNumber));
                int column = 0;
                foreach (string value in values)
                {
                    row.Add(new XElement(ns + "c",
                        new XAttribute("r", Column(column++) + rowNumber),
                        new XAttribute("t", "inlineStr"),
                        new XElement(ns + "is",
                            new XElement(ns + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), value ?? ""))));
                }
                rows.Add(row);
            }
            return new XElement(ns + "worksheet", frozenHeader, columns, rows);
        }

        public static List<List<string>> ReadFile(string file)
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".xlsx": return ReadXlsx(file);
                case ".xls": return Biff.Read(file);
                default: return Parse(File.ReadAllText(file));
            }
        }

        // Reads the first worksheet. Cells are placed by their reference, so gaps become empty strings.
        public static List<List<string>> ReadXlsx(string file)
        {
            using (var zip = ZipFile.OpenRead(file))
            {
                Func<string, XDocument> load = name =>
                {
                    var entry = zip.GetEntry(name);
                    if (entry == null)
                        return null;
                    using (var stream = entry.Open())
                        return XDocument.Load(stream);
                };

                var sharedDocument = load("xl/sharedStrings.xml");
                var shared = sharedDocument == null
                    ? new List<string>()
                    : sharedDocument.Descendants(ns + "si").Select(TextOf).ToList();

                var workbook = load("xl/workbook.xml");
                var relationships = load("xl/_rels/workbook.xml.rels");
                var firstSheet = workbook.Descendants(ns + "sheet").First();
                string target = relationships.Root.Elements()
                    .First(e => (string)e.Attribute("Id") == (string)firstSheet.Attribute(relationshipsNs + "id"))
                    .Attribute("Target").Value;
                // Targets are relative to xl/ but may also be absolute ("/xl/worksheets/sheet1.xml").
                string sheetPath = new Uri(new Uri("http://local/xl/"), target).AbsolutePath.TrimStart('/');
                var sheet = load(sheetPath);
                if (sheet == null)
                    throw new InvalidDataException("The first worksheet is missing.");

                var rows = new List<List<string>>();
                foreach (var rowElement in sheet.Descendants(ns + "row"))
                {
                    var row = new List<string>();
                    foreach (var cell in rowElement.Elements(ns + "c"))
                    {
                        int column = ColumnNumber((string)cell.Attribute("r") ?? "A1");
                        if (column > 20000)
                            throw new InvalidDataException("Worksheet is too wide.");
                        while (row.Count < column)
                            row.Add("");

                        string type = (string)cell.Attribute("t");
                        string value = (string)cell.Element(ns + "v") ?? "";
                        int sharedIndex;
                        if (type == "s" && int.TryParse(value, out sharedIndex) && sharedIndex >= 0 && sharedIndex < shared.Count)
                            value = shared[sharedIndex];
                        else if (type == "inlineStr")
                            value = TextOf(cell);

                        if (column > 0)
                            row[column - 1] = value;
                    }
                    if (row.Any(v => v.Length > 0))
                        rows.Add(row);
                }
                return rows;
            }
        }

        private static string TextOf(XElement element)
        {
            return string.Concat(element.Descendants(ns + "t").Select(t => (string)t));
        }

        // "C12" -> 3 (1-based)
        private static int ColumnNumber(string reference)
        {
            int number = 0;
            foreach (char letter in reference.TakeWhile(char.IsLetter))
                number = number * 26 + char.ToUpperInvariant(letter) - 'A' + 1;
            return number;
        }
    }
}
