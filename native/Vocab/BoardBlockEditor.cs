using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vocab
{
    // Edit dialog for text, note, dialogue, fill-in-the-blanks and multiple-choice blocks.
    // (Word blocks use BoardWordPicker, pictures BoardPictureEditor.) Result holds the edited copy after OK.
    public sealed class BoardBlockEditor : RetroWindow
    {
        private readonly BoardBlock original;
        private readonly StackPanel linesPanel = new StackPanel();
        private readonly StackPanel gapPanel = new StackPanel();
        private readonly StackPanel questionPanel = new StackPanel();
        private readonly List<RichTextBox> turns = new List<RichTextBox>();
        private RichTextBox active; // the editor the format buttons apply to

        private readonly TextBlock error = new TextBlock
        {
            Foreground = Brushes.Maroon,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 7, 0, 0)
        };

        public readonly List<BoardChoiceRow> QuestionRows = new List<BoardChoiceRow>();
        public readonly List<BoardGapRow> GapRows = new List<BoardGapRow>();
        public readonly List<BoardFormRow> FormRows = new List<BoardFormRow>();
        private readonly StackPanel formsPanel = new StackPanel();
        public readonly TextBox TitleField = new TextBox { Name = "BlockTitle" };
        public readonly RichTextBox RichField;

        public BoardBlockEditor(BoardBlock block)
            : base(BoardView.KindName(block.kind), 640, Math.Min(720, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            original = block.Copy();
            RichField = BoardRich.Editor(block.runs, block.text);
            RichField.Name = "RichBlockText";
            RichField.MinHeight = 310;
            RichField.GotKeyboardFocus += delegate { active = RichField; };

            var okCancel = Retro.Row(Retro.Button("OK", "yes", () => Apply()), Retro.Button("Cancel", null, Close));
            okCancel.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(okCancel, Dock.Right);
            var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            footer.Children.Add(okCancel);
            footer.Children.Add(error);
            DockPanel.SetDock(footer, Dock.Bottom);

            var form = new StackPanel();
            form.Children.Add(Retro.Text("Title"));
            TitleField.Text = block.title;
            TitleField.Margin = new Thickness(0, 3, 0, 10);
            form.Children.Add(TitleField);

            bool isText = block.kind == "text" || block.kind == "note";
            if (isText || block.kind == "dialogue")
            {
                form.Children.Add(BoardRich.FormatBar(() => active ?? (isText ? RichField : turns.FirstOrDefault())));
            }

            switch (block.kind)
            {
                case "text":
                case "note":
                    if (block.kind == "note")
                    {
                        RichField.MinHeight = 150;
                        RichField.Document.Background = BoardView.NoteBackground;
                    }
                    form.Children.Add(RichField);
                    active = RichField;
                    break;
                case "dialogue":
                    BuildDialogue(form, block);
                    break;
                case "forms":
                    BuildForms(form, block);
                    break;
                case "cloze":
                    BuildCloze(form, block);
                    break;
                case "choice":
                    BuildChoice(footer, block);
                    form.Children.Add(questionPanel);
                    break;
            }

            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(footer);
            layout.Children.Add(new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Body = layout;
        }

        public IList<RichTextBox> Turns
        {
            get { return turns.AsReadOnly(); }
        }

        public BoardBlock Result { get; private set; }

        private void BuildDialogue(Panel form, BoardBlock block)
        {
            form.Children.Add(linesPanel);
            for (int i = 0; i < block.lines.Count; i++)
                AddTurn(block.lines[i].text, i < block.lineRuns.Count ? block.lineRuns[i] : null);
            if (turns.Count == 0)
            {
                AddTurn();
                AddTurn();
            }
            var add = Retro.Button("Add line", "add", () =>
            {
                AddTurn();
                turns.Last().Focus();
            });
            add.Name = "AddBoardDialogueLine";
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, 8, 0, 0);
            form.Children.Add(add);
        }

        private void BuildForms(Panel form, BoardBlock block)
        {
            form.Children.Add(Retro.Text("Write each sentence correctly, then the right form and the wrong ones to offer. "
                + "Several gaps in one sentence: separate them with ;", size: 11, color: Brushes.DimGray));
            form.Children.Add(formsPanel);
            foreach (string sentence in BoardExercises.Sentences(block.text))
                AddFormSentence(sentence);
            if (FormRows.Count == 0)
                AddFormSentence("");
            var add = Retro.Button("Add sentence", "add", () => AddFormSentence(""));
            add.Name = "AddBoardFormSentence";
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, 8, 0, 0);
            form.Children.Add(add);
        }

        public void AddFormSentence(string template)
        {
            var gaps = BoardExercises.Forms.Matches(template).Cast<Match>()
                .Select(m => BoardExercises.FormOptions(m.Groups[1].Value)).ToList();
            var row = new BoardFormRow
            {
                Original = template,
                OriginalRight = string.Join("; ", gaps.Select(o => o[0])),
                OriginalWrong = string.Join("; ", gaps.Select(o => string.Join(" / ", o.Skip(1))))
            };
            row.Sentence.Text = BoardExercises.FormsVisible(template, answers: true);
            row.Right.Text = row.OriginalRight;
            row.Wrong.Text = row.OriginalWrong;
            FormRows.Add(row);

            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var remove = Retro.Tiny("close", "Remove sentence", null);
            DockPanel.SetDock(remove, Dock.Right);
            var header = new DockPanel();
            header.Children.Add(remove);
            header.Children.Add(Retro.Text("Sentence"));
            panel.Children.Add(header);
            panel.Children.Add(row.Sentence);
            panel.Children.Add(LabeledField("Right form", row.Right));
            panel.Children.Add(LabeledField("Wrong forms", row.Wrong));

            var frame = Retro.Frame(panel, inset: false, background: Brushes.White);
            remove.Click += delegate
            {
                FormRows.Remove(row);
                formsPanel.Children.Remove(frame);
            };
            formsPanel.Children.Add(frame);
        }

        private static UIElement LabeledField(string label, TextBox box)
        {
            var grid = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.Children.Add(Retro.Text(label));
            var parent = box.Parent as Panel;
            if (parent != null)
                parent.Children.Remove(box);
            Grid.SetColumn(box, 1);
            grid.Children.Add(box);
            return grid;
        }

        // "I look forward to seeing you." + "seeing" + "see / to see" -> "I look forward to {{seeing|see|to see}} you."
        // With several gaps the right and wrong fields are split by ';' in the same order.
        private static string FormsTemplate(BoardFormRow row)
        {
            string sentence = row.Sentence.Text;
            bool untouched = sentence == BoardExercises.FormsVisible(row.Original, answers: true)
                && row.Right.Text == row.OriginalRight
                && row.Wrong.Text == row.OriginalWrong
                && BoardExercises.Forms.IsMatch(row.Original);
            if (untouched)
                return row.Original;

            var rights = row.Right.Text.Split(';').Select(a => a.Trim()).Where(a => a.Length > 0).ToArray();
            if (rights.Length == 0)
                throw new InvalidDataException("Write the right form for each sentence.");
            var wrongs = row.Wrong.Text.Split(';').Select(w => w.Split('/').Select(o => o.Trim()).Where(o => o.Length > 0).ToArray()).ToArray();
            if (wrongs.Length < rights.Length || wrongs.Take(rights.Length).Any(w => w.Length == 0))
                throw new InvalidDataException("Add at least one wrong form for each right form (separate gaps with ;).");

            int searchFrom = 0;
            for (int i = 0; i < rights.Length; i++)
            {
                var match = Regex.Match(sentence.Substring(searchFrom),
                    "(?<![\\p{L}\\p{N}])" + Regex.Escape(rights[i]) + "(?![\\p{L}\\p{N}])", RegexOptions.IgnoreCase);
                if (!match.Success)
                    throw new InvalidDataException("The right form must appear in its sentence: " + rights[i]);
                int at = searchFrom + match.Index;
                // Keep the spelling used in the sentence (e.g. a capital letter at the start).
                string inSentence = sentence.Substring(at, match.Length);
                string gap = "{{" + inSentence + "|" + string.Join("|", wrongs[i]) + "}}";
                sentence = sentence.Substring(0, at) + gap + sentence.Substring(at + match.Length);
                searchFrom = at + gap.Length;
            }
            return sentence;
        }

        private void BuildCloze(Panel form, BoardBlock block)
        {
            form.Children.Add(gapPanel);
            foreach (string sentence in BoardExercises.Sentences(block.text))
                AddSentence(sentence);
            if (GapRows.Count == 0)
                AddSentence("");
            var add = Retro.Button("Add sentence", "add", () => AddSentence(""));
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, 8, 0, 0);
            form.Children.Add(add);
        }

        private void BuildChoice(DockPanel footer, BoardBlock block)
        {
            foreach (var question in BoardExercises.Questions(block))
                AddQuestion(question);
            // "Add question" sits in the footer, next to OK, so it stays visible below a long list.
            var add = Retro.Button("Add question", "add", () =>
            {
                AddQuestion(new BoardQuestion());
                QuestionRows.Last().Question.Focus();
            });
            add.Name = "AddBoardQuestion";
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(add, Dock.Left);
            footer.Children.Insert(0, add);
        }

        public void AddTurn(string text = "", List<BoardRun> runs = null)
        {
            var box = BoardRich.Editor(runs, text);
            box.Name = "BoardDialogueText";
            box.MinHeight = 74;
            box.MaxHeight = 190;
            box.GotKeyboardFocus += delegate { active = box; };
            turns.Add(box);
            RebuildTurns();
        }

        // Speakers alternate A, B, A… by position, so removing a line relabels the ones after it.
        private void RebuildTurns()
        {
            linesPanel.Children.Clear();
            for (int i = 0; i < turns.Count; i++)
            {
                var box = turns[i];
                string speaker = i % 2 == 0 ? "A" : "B";

                var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(25) });

                row.Children.Add(new Border
                {
                    Background = speaker == "B" ? Brushes.Maroon : Retro.Navy,
                    Margin = new Thickness(0, 0, 5, 0),
                    Child = new TextBlock
                    {
                        Text = speaker,
                        Foreground = Brushes.White,
                        FontWeight = FontWeights.Bold,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center
                    }
                });

                var parent = box.Parent as Panel;
                if (parent != null)
                    parent.Children.Remove(box);
                Grid.SetColumn(box, 1);
                row.Children.Add(box);

                var remove = Retro.Tiny("close", "Remove line", () =>
                {
                    turns.Remove(box);
                    RebuildTurns();
                });
                remove.VerticalAlignment = VerticalAlignment.Top;
                Grid.SetColumn(remove, 2);
                row.Children.Add(remove);
                linesPanel.Children.Add(row);
            }
        }

        // A sentence is edited as plain text plus "Missing word"; the [[ ]] syntax stays hidden.
        public void AddSentence(string template)
        {
            var row = new BoardGapRow
            {
                Original = template,
                OriginalAnswers = string.Join("; ", BoardExercises.Blanks.Matches(template).Cast<Match>().Select(m => m.Groups[1].Value))
            };
            row.Sentence.Text = BoardExercises.Visible(template, answers: true);
            row.Missing.Text = row.OriginalAnswers;
            GapRows.Add(row);

            var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var remove = Retro.Tiny("close", "Remove sentence", null);
            DockPanel.SetDock(remove, Dock.Right);
            var header = new DockPanel();
            header.Children.Add(remove);
            header.Children.Add(Retro.Text("Sentence"));
            panel.Children.Add(header);
            panel.Children.Add(row.Sentence);

            var missing = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            missing.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            missing.ColumnDefinitions.Add(new ColumnDefinition());
            missing.Children.Add(Retro.Text("Missing word"));
            Grid.SetColumn(row.Missing, 1);
            missing.Children.Add(row.Missing);
            panel.Children.Add(missing);

            var frame = Retro.Frame(panel, inset: false, background: Brushes.White);
            remove.Click += delegate
            {
                GapRows.Remove(row);
                gapPanel.Children.Remove(frame);
            };
            gapPanel.Children.Add(frame);
        }

        // Turns "I paid the bill." + "bill|check" back into "I paid the [[bill|check]].".
        // Several missing words (separated by ';') are found left to right as whole words.
        private static string GapTemplate(BoardGapRow row)
        {
            string sentence = row.Sentence.Text;
            bool untouched = sentence == BoardExercises.Visible(row.Original, answers: true)
                && row.Missing.Text == row.OriginalAnswers
                && BoardExercises.Blanks.IsMatch(row.Original);
            if (untouched)
                return row.Original;

            var answers = row.Missing.Text.Split(';').Select(a => a.Trim()).Where(a => a.Length > 0).ToArray();
            if (answers.Length == 0)
                throw new InvalidDataException("Choose the missing word.");

            int searchFrom = 0;
            foreach (string answer in answers)
            {
                string shown = BoardExercises.MainAnswer(answer).Trim();
                var match = Regex.Match(sentence.Substring(searchFrom),
                    "(?<![\\p{L}\\p{N}])" + Regex.Escape(shown) + "(?![\\p{L}\\p{N}])", RegexOptions.IgnoreCase);
                if (!match.Success)
                    throw new InvalidDataException("The missing word must appear in its sentence.");
                int at = searchFrom + match.Index;
                sentence = sentence.Substring(0, at) + "[[" + answer + "]]" + sentence.Substring(at + match.Length);
                searchFrom = at + answer.Length + 4;
            }
            return sentence;
        }

        public void AddQuestion(BoardQuestion question)
        {
            BoardChoiceRow row = null;
            row = new BoardChoiceRow(question, () =>
            {
                QuestionRows.Remove(row);
                RebuildQuestions();
            });
            QuestionRows.Add(row);
            RebuildQuestions();
        }

        private void RebuildQuestions()
        {
            questionPanel.Children.Clear();
            for (int i = 0; i < QuestionRows.Count; i++)
            {
                var row = QuestionRows[i];
                var oldFrame = row.Panel.Parent as Border;
                if (oldFrame != null)
                    oldFrame.Child = null;
                row.Label.Text = "Question " + (i + 1);
                var frame = Retro.Frame(row.Panel, inset: true, background: Brushes.White);
                frame.Margin = new Thickness(0, 0, 0, 8);
                questionPanel.Children.Add(frame);
            }
        }

        public bool Apply()
        {
            try
            {
                var block = original.Copy();
                block.title = string.IsNullOrWhiteSpace(TitleField.Text) ? BoardView.KindName(block.kind) : TitleField.Text.Trim();
                switch (block.kind)
                {
                    case "text":
                    case "note":
                        block.runs = BoardRich.Capture(RichField);
                        block.text = BoardRich.Plain(block.runs);
                        break;
                    case "dialogue":
                        block.lines.Clear();
                        block.lineRuns.Clear();
                        foreach (var turn in turns)
                        {
                            var runs = BoardRich.Capture(turn);
                            string text = BoardRich.Plain(runs);
                            if (string.IsNullOrWhiteSpace(text))
                                continue;
                            block.lineRuns.Add(runs);
                            block.lines.Add(new Line { speaker = block.lines.Count % 2 == 0 ? "A" : "B", text = text });
                        }
                        break;
                    case "cloze":
                        block.text = string.Join("\n", GapRows.Select(GapTemplate));
                        break;
                    case "forms":
                        block.text = string.Join("\n", FormRows.Select(FormsTemplate));
                        break;
                    case "choice":
                        block.questions = QuestionRows.Select(q => q.Capture()).ToList();
                        if (block.questions.Count == 0)
                            throw new InvalidDataException("Add at least one question.");
                        // Also kept in the old single-question fields for older versions of the app.
                        block.text = block.questions[0].text;
                        block.options = block.questions[0].options.ToList();
                        block.answer = block.questions[0].answer;
                        break;
                }
                BoardExercises.Validate(block);
                Result = block;
                DialogResult = true;
                return true;
            }
            catch (InvalidDataException ex)
            {
                error.Text = ex.Message;
                return false;
            }
        }
    }
}
