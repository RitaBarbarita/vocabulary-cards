using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Vocab
{
    // An exercise item answered wrongly in board practice: a fill-in sentence (text = "[[...]]" template)
    // or a multiple-choice question.
    public sealed class Mistake
    {
        public string id { get; set; }
        public string kind { get; set; }
        public string text { get; set; }
        public List<string> options { get; set; }
        public string answer { get; set; }
        public string board { get; set; }
        public long addedAt { get; set; }

        public Mistake()
        {
            id = Guid.NewGuid().ToString("N");
            kind = "cloze";
            text = "";
            options = new List<string>();
            answer = "";
            board = "";
        }

        // Same sentence or question = same mistake. A method, so it is not written to the file.
        public string Key()
        {
            return kind + "\n" + BoardExercises.Normalize(text) + "\n" + BoardExercises.Normalize(answer);
        }
    }

    public sealed class MistakeBook
    {
        public int version { get; set; }
        public List<Mistake> items { get; set; }

        public MistakeBook()
        {
            version = 1;
            items = new List<Mistake>();
        }
    }

    // mistakes.json next to boards.json. Separate from vocabulary.json and boards.json,
    // so older versions of the app are not affected by it.
    public sealed class MistakeRepository
    {
        public readonly string FileName;

        public MistakeRepository(string vocabularyRoot)
        {
            FileName = Path.Combine(Path.GetFullPath(vocabularyRoot), "mistakes.json");
            Book = File.Exists(FileName) ? Json.Read<MistakeBook>(File.ReadAllText(FileName)) : new MistakeBook();
            if (Book == null || Book.items == null || Book.items.Any(m => m == null || m.text == null || m.kind == null))
                throw new InvalidDataException("Unable to read the list of mistakes. The file has been kept.");
            foreach (var item in Book.items)
            {
                item.options = item.options ?? new List<string>();
                item.answer = item.answer ?? "";
                item.board = item.board ?? "";
            }
        }

        public MistakeBook Book { get; private set; }

        // Adds new items; an item already on the list only gets a fresh date. Returns how many were new.
        public int Add(IEnumerable<Mistake> items)
        {
            var next = Json.Read<MistakeBook>(Json.Write(Book));
            var byKey = next.items.GroupBy(m => m.Key()).ToDictionary(g => g.Key, g => g.First());
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            int added = 0;
            foreach (var item in items)
            {
                Mistake existing;
                if (byKey.TryGetValue(item.Key(), out existing))
                {
                    existing.addedAt = now;
                    continue;
                }
                item.addedAt = now;
                next.items.Add(item);
                byKey[item.Key()] = item;
                added++;
            }
            Write(next);
            return added;
        }

        public void Remove(IEnumerable<string> ids)
        {
            var remove = new HashSet<string>(ids);
            var next = Json.Read<MistakeBook>(Json.Write(Book));
            next.items.RemoveAll(m => remove.Contains(m.id));
            Write(next);
        }

        private void Write(MistakeBook next)
        {
            string temp = FileName + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp, Json.Write(next), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                if (File.Exists(FileName))
                    File.Replace(temp, FileName, FileName + ".previous", ignoreMetadataErrors: true);
                else
                    File.Move(temp, FileName);
                Book = next;
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
