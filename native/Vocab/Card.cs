using System;
using System.Collections.Generic;

namespace Vocab
{
    // Property names are lower-case on purpose: they are the field names in vocabulary.json.
    public class Card
    {
        public string id { get; set; }
        public string english { get; set; }
        public string russian { get; set; }
        public string explanation { get; set; }
        public string example { get; set; }
        public string exampleTr { get; set; }
        public string synonyms { get; set; }
        public string antonyms { get; set; }
        public string grammar { get; set; }
        public string register { get; set; }
        public string level { get; set; }
        public string status { get; set; }
        public bool favorite { get; set; }
        public long createdAt { get; set; }
        public List<string> sections { get; set; }
        public List<string> topics { get; set; }
        public List<Dialogue> dialogs { get; set; }
        public List<Attachment> attachments { get; set; }

        public Card()
        {
            id = Guid.NewGuid().ToString("N");
            english = "";
            russian = "";
            explanation = "";
            example = "";
            exampleTr = "";
            synonyms = "";
            antonyms = "";
            grammar = "";
            register = "";
            level = "";
            status = "new";
            createdAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            sections = new List<string>();
            topics = new List<string>();
            dialogs = new List<Dialogue>();
            attachments = new List<Attachment>();
        }

        public Card Copy()
        {
            return Json.Read<Card>(Json.Write(this));
        }

        // Fills in lists missing from older files and converts the old two-line dialogue format (a/b).
        public void Normalize()
        {
            sections = sections ?? new List<string>();
            topics = topics ?? new List<string>();
            attachments = attachments ?? new List<Attachment>();
            dialogs = dialogs ?? new List<Dialogue>();

            foreach (var dialog in dialogs)
            {
                if (dialog.lines == null || dialog.lines.Count == 0)
                {
                    dialog.lines = new List<Line>();
                    if (!string.IsNullOrEmpty(dialog.a))
                        dialog.lines.Add(new Line { speaker = "A", text = dialog.a });
                    if (!string.IsNullOrEmpty(dialog.b))
                        dialog.lines.Add(new Line { speaker = "B", text = dialog.b });
                }
                foreach (var line in dialog.lines)
                {
                    line.speaker = line.speaker == "B" ? "B" : "A";
                    line.text = line.text ?? "";
                }
            }
        }
    }
}
