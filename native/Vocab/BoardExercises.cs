using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Vocab
{
    // Rules for the exercise blocks. A blank is written as [[answer]] or [[answer|other accepted answer]].
    public static class BoardExercises
    {
        public static readonly Regex Blanks = new Regex("\\[\\[([^\\[\\]\\r\\n]+)\\]\\]", RegexOptions.Compiled);
        public const string HiddenBlank = "________";

        // Choose the right form: "I look forward to {{seeing|see}} you." The first variant is the right one.
        public static readonly Regex Forms = new Regex("\\{\\{([^{}\\r\\n]+)\\}\\}", RegexOptions.Compiled);

        public static string[] FormOptions(string inner)
        {
            return inner.Split('|').Select(o => o.Trim()).ToArray();
        }

        // Without answers: "(see / seeing)", in alphabetical order so the position gives nothing away.
        public static string FormsVisible(string text, bool answers)
        {
            return Forms.Replace(text ?? "", m =>
            {
                var options = FormOptions(m.Groups[1].Value);
                return answers ? options[0] : "(" + string.Join(" / ", Shown(options)) + ")";
            });
        }

        public static IEnumerable<string> Shown(string[] options)
        {
            return options.OrderBy(o => o, StringComparer.OrdinalIgnoreCase);
        }

        // Older files kept a single question in text/options/answer instead of the questions list.
        public static IEnumerable<BoardQuestion> Questions(BoardBlock block)
        {
            if (block.questions != null && block.questions.Count > 0)
                return block.questions;
            return new List<BoardQuestion> { new BoardQuestion { text = block.text, options = block.options, answer = block.answer } };
        }

        public static IEnumerable<string> Sentences(string text)
        {
            return Regex.Split(text ?? "", "\\r\\n|\\r|\\n").Where(l => !string.IsNullOrWhiteSpace(l));
        }

        // Case, surrounding spaces and repeated spaces do not matter.
        public static string Normalize(string text)
        {
            return Regex.Replace((text ?? "").Trim(), "\\s+", " ").ToLowerInvariant();
        }

        public static bool Correct(string entered, string expected)
        {
            return expected.Split('|').Any(a => Normalize(a) == Normalize(entered));
        }

        // The answer shown in an answer key: the first of the accepted variants.
        public static string MainAnswer(string expected)
        {
            return expected.Split('|')[0];
        }

        public static string Visible(string text, bool answers)
        {
            return Blanks.Replace(text ?? "", m => answers ? MainAnswer(m.Groups[1].Value) : HiddenBlank);
        }

        public static void Validate(BoardBlock block)
        {
            switch (block.kind)
            {
                case "cloze":
                    ValidateCloze(block.text);
                    break;
                case "forms":
                    ValidateForms(block.text);
                    break;
                case "choice":
                    bool invalid = Questions(block).Any(q =>
                        string.IsNullOrWhiteSpace(q.text)
                        || q.options.Count < 2 || q.options.Count > 26
                        || q.options.Any(string.IsNullOrWhiteSpace)
                        || q.options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != q.options.Count
                        || !q.options.Contains(q.answer));
                    if (invalid)
                        throw new InvalidDataException("Enter a question, at least two different options and choose the correct answer.");
                    break;
                case "dialogue":
                    if (block.lines.Count == 0)
                        throw new InvalidDataException("Add at least one line starting with A: or B:.");
                    break;
                case "words":
                    if (block.words.Count == 0)
                        throw new InvalidDataException("Choose at least one word from your collection.");
                    break;
                case "note":
                    if (string.IsNullOrWhiteSpace(block.text))
                        throw new InvalidDataException("Write something in the note.");
                    break;
                case "image":
                    if (string.IsNullOrWhiteSpace(block.image))
                        throw new InvalidDataException("Choose a picture.");
                    break;
            }
        }

        private static void ValidateForms(string text)
        {
            var sentences = Sentences(text).ToArray();
            if (sentences.Length == 0 || sentences.Any(l => !Forms.IsMatch(l)))
                throw new InvalidDataException("Each sentence needs a right form and at least one other form.");
            foreach (Match gap in Forms.Matches(text))
            {
                var options = FormOptions(gap.Groups[1].Value);
                if (options.Length < 2 || options.Any(o => o.Length == 0)
                    || options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != options.Length)
                    throw new InvalidDataException("Give each gap a right form and at least one different wrong form.");
            }
            if (sentences.Any(l => Forms.Replace(l, "").Contains("{{") || Forms.Replace(l, "").Contains("}}")))
                throw new InvalidDataException("Check the brackets around the forms.");
        }

        private static void ValidateCloze(string text)
        {
            var sentences = Sentences(text).ToArray();
            bool emptyAnswer = Blanks.Matches(text).Cast<Match>()
                .Any(m => m.Groups[1].Value.Split('|').Any(string.IsNullOrWhiteSpace));
            if (emptyAnswer)
                throw new InvalidDataException("Each blank needs a non-empty answer.");
            if (sentences.Length == 0 || sentences.Any(l => !Blanks.IsMatch(l)))
                throw new InvalidDataException("Put each hidden answer inside [[double brackets]], with one sentence per line.");
            if (sentences.Any(l => Blanks.Replace(l, "").Contains("[[") || Blanks.Replace(l, "").Contains("]]")))
                throw new InvalidDataException("Check that every [[answer]] has matching brackets.");
        }
    }
}
