using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Vocab
{
    // The vocabulary file (vocabulary.json) and the folder with attached images.
    public sealed class Store
    {
        public readonly string Root;
        public readonly string FileName;
        public Database Data;

        // Increases on every save, so views can tell that their cached lists are stale.
        public int Revision { get; private set; }

        public Store(string folder)
        {
            Root = Path.GetFullPath(folder);
            FileName = Path.Combine(Root, "vocabulary.json");
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Path.Combine(Root, "images"));

            Data = File.Exists(FileName) ? Json.Read<Database>(File.ReadAllText(FileName)) : new Database();
            if (Data == null || Data.cards == null)
                throw new InvalidDataException("The vocabulary file could not be read. Your data has been kept.");

            Data.settings = Data.settings ?? new UserSettings();
            Data.settings.customSections = Data.settings.customSections ?? new List<string>();
            Data.settings.customTopics = Data.settings.customTopics ?? new List<string>();
            foreach (var card in Data.cards)
                card.Normalize();
        }

        // Writes to a temporary file first and swaps it in, keeping the previous version as a backup.
        public void Save()
        {
            string temp = FileName + ".tmp";
            File.WriteAllText(temp, Json.Write(Data), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            if (File.Exists(FileName))
                File.Replace(temp, FileName, FileName + ".previous", ignoreMetadataErrors: true);
            else
                File.Move(temp, FileName);
            Revision++;
        }

        public string ImagePath(string id)
        {
            bool unsafeName = string.IsNullOrWhiteSpace(id)
                || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || id.Contains("..") || id.Contains('/') || id.Contains('\\');
            if (unsafeName)
                throw new InvalidDataException("Invalid image ID.");
            return Path.Combine(Root, "images", id);
        }

        public string[] Sections()
        {
            return Defaults.Sections.Concat(Data.settings.customSections).Distinct().ToArray();
        }

        public string[] Topics()
        {
            return Defaults.Topics.Concat(Data.settings.customTopics).Distinct().ToArray();
        }

        // Remembers sections and topics that a card uses but the lists do not know yet (e.g. after import).
        public void RegisterTags(Card card)
        {
            var knownSections = new HashSet<string>(Sections());
            foreach (string name in card.sections)
            {
                if (knownSections.Add(name))
                    Data.settings.customSections.Add(name);
            }
            var knownTopics = new HashSet<string>(Topics());
            foreach (string name in card.topics)
            {
                if (knownTopics.Add(name))
                    Data.settings.customTopics.Add(name);
            }
        }

        public List<Card> Filter(string query, string level, string status, bool favorite, string section, string topic)
        {
            query = (query ?? "").Trim();
            return Data.cards.Where(c =>
                (!favorite || c.favorite)
                && (string.IsNullOrEmpty(level) || c.level == level)
                && (string.IsNullOrEmpty(status) || c.status == status)
                && (string.IsNullOrEmpty(section) || c.sections.Contains(section))
                && (string.IsNullOrEmpty(topic) || c.topics.Contains(topic))
                && (query.Length == 0 || SearchText(c).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();
        }

        private static string SearchText(Card c)
        {
            return string.Join(" ", c.english, c.russian, c.explanation, c.example, c.synonyms, c.antonyms,
                string.Join(" ", c.sections), string.Join(" ", c.topics));
        }
    }
}
