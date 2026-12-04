using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    // Editor for one multiple-choice question: the question, its answers and which one is correct.
    public sealed class BoardChoiceRow
    {
        private const int MaxOptions = 26; // labelled A–Z

        public readonly TextBox Question = new TextBox
        {
            Name = "BoardQuestionText",
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            MinHeight = 46,
            Margin = new Thickness(0, 4, 0, 8)
        };
        public readonly List<BoardOptionRow> Options = new List<BoardOptionRow>();
        public readonly StackPanel Panel = new StackPanel { Margin = new Thickness(8) };
        public readonly TextBlock Label = Retro.Text("Question", bold: true);

        private readonly StackPanel optionPanel = new StackPanel();
        private readonly string group = Guid.NewGuid().ToString("N");

        public BoardChoiceRow(BoardQuestion question, Action remove)
        {
            var removeButton = Retro.Tiny("close", "Remove question", remove);
            DockPanel.SetDock(removeButton, Dock.Right);
            var header = new DockPanel();
            header.Children.Add(removeButton);
            header.Children.Add(Label);
            Panel.Children.Add(header);

            Question.Text = question.text;
            Panel.Children.Add(Question);
            Panel.Children.Add(Retro.Text("Answers", bold: true));
            Panel.Children.Add(optionPanel);

            // At least three answer fields, so a new question is ready to fill in.
            for (int i = 0; i < Math.Max(3, question.options.Count); i++)
            {
                bool exists = i < question.options.Count;
                AddOption(exists ? question.options[i] : "", exists && question.options[i] == question.answer);
            }

            var add = Retro.Button("Add answer", "add", () =>
            {
                AddOption("", false);
                Options.Last().Text.Focus();
            });
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(20, 3, 0, 0);
            Panel.Children.Add(add);
        }

        public void AddOption(string text, bool correct)
        {
            if (Options.Count >= MaxOptions)
                return;
            var option = new BoardOptionRow();
            option.Text.Text = text;
            option.Correct.GroupName = group;
            option.Correct.IsChecked = correct;
            Options.Add(option);
            Rebuild();
        }

        // The option controls are kept (with what the user typed) and only re-parented.
        private void Rebuild()
        {
            optionPanel.Children.Clear();
            foreach (var option in Options.ToArray())
            {
                var item = option;
                Detach(item.Text);
                Detach(item.Correct);

                var remove = Retro.Tiny("close", "Remove answer", () =>
                {
                    Options.Remove(item);
                    Rebuild();
                });
                DockPanel.SetDock(remove, Dock.Right);

                var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                row.Children.Add(remove);
                row.Children.Add(item.Correct);
                row.Children.Add(item.Text);
                optionPanel.Children.Add(row);
            }
        }

        private static void Detach(FrameworkElement element)
        {
            var parent = element.Parent as Panel;
            if (parent != null)
                parent.Children.Remove(element);
        }

        public BoardQuestion Capture()
        {
            return new BoardQuestion
            {
                text = Question.Text.Trim(),
                options = Options.Select(o => o.Text.Text.Trim()).Where(t => t.Length > 0).ToList(),
                answer = Options.Where(o => o.Correct.IsChecked == true).Select(o => o.Text.Text.Trim()).FirstOrDefault() ?? ""
            };
        }
    }
}
