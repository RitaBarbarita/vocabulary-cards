using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Vocab
{
    // Interactive blocks for practice mode: fill the blanks, pick answers, reveal word translations.
    public static class BoardPractice
    {
        private static readonly Brush RightBackground = Retro.Solid(214, 240, 214);
        private static readonly Brush WrongBackground = Retro.Solid(248, 214, 214);

        public static FrameworkElement Build(BoardBlock block)
        {
            return Build(block, false, null);
        }

        // revealed: word translations start open (used to measure the space a block needs).
        // addMistakes: receives wrong answers when the user agrees to keep them; null = no offer.
        public static FrameworkElement Build(BoardBlock block, bool revealed, Action<List<Mistake>> addMistakes)
        {
            switch (block.kind)
            {
                case "cloze":
                case "forms":
                case "choice":
                    return Exercise(block, addMistakes);
                case "words":
                    return block.display == "words" ? BoardView.Body(block) : Words(block, revealed);
                default:
                    return BoardView.Body(block);
            }
        }

        // Everything a single blank or question needs for Check / Show answers / Try again.
        private sealed class Answer
        {
            public string Expected;
            public Func<string> Entered;
            public Action<bool?> Mark;   // true = right, false = wrong, null = clear
            public Action Reveal;
            public Action Clear;
            public Mistake Source;  // multiple choice: what goes to the list of mistakes if this answer is wrong
            public string Sentence; // fill-in / forms: the sentence template this gap belongs to
            public int Line = -1;   // fill-in / forms: index of that sentence in the block
            public string Kind;     // "cloze" or "forms" for sentence gaps
        }

        private static FrameworkElement Exercise(BoardBlock block, Action<List<Mistake>> addMistakes)
        {
            var panel = new StackPanel { Margin = new Thickness(10) };
            var answers = new List<Answer>();
            if (block.kind == "cloze")
                AddBlanks(panel, block, answers);
            else if (block.kind == "forms")
                AddForms(panel, block, answers);
            else
                AddChoices(panel, block, answers);

            var result = Retro.Text("");
            result.Name = "BoardExerciseResult";
            result.Margin = new Thickness(6, 0, 0, 0);

            var offer = MistakesOffer(addMistakes);
            var check = Retro.Button("Check answers", "yes", () =>
            {
                var results = answers.Select(a => BoardExercises.Correct(a.Entered(), a.Expected)).ToList();
                for (int i = 0; i < answers.Count; i++)
                    answers[i].Mark(results[i]);
                int right = results.Count(r => r);
                result.Text = right + " / " + answers.Count + " correct";
                result.Foreground = right == answers.Count ? Brushes.DarkGreen : Brushes.Maroon;
                offer.Show(WrongItems(answers, results), answers.Count - right);
            });
            check.Name = "CheckBoardAnswers";

            var show = Retro.Button("Show answers", null, () =>
            {
                foreach (var answer in answers)
                {
                    answer.Reveal();
                    answer.Mark(null);
                }
                result.Text = "Answers shown";
                result.Foreground = Brushes.DimGray;
                offer.Hide();
            });
            show.Name = "ShowBoardAnswers";

            var again = Retro.Button("Try again", "reset", () =>
            {
                foreach (var answer in answers)
                {
                    answer.Clear();
                    answer.Mark(null);
                }
                result.Text = "";
                offer.Hide();
            });
            again.Name = "ResetBoardAnswers";

            var buttons = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(check);
            buttons.Children.Add(show);
            buttons.Children.Add(again);
            buttons.Children.Add(result);
            panel.Children.Add(buttons);
            if (offer.Row != null)
                panel.Children.Add(offer.Row);
            return panel;
        }

        // One list entry per wrong question, and one per sentence with wrong blanks. In such a sentence
        // only the wrong blanks stay blanks; the ones answered correctly are written in.
        private static List<Mistake> WrongItems(List<Answer> answers, List<bool> results)
        {
            var wrong = new List<Mistake>();
            for (int i = 0; i < answers.Count; i++)
            {
                if (!results[i] && answers[i].Source != null)
                    wrong.Add(answers[i].Source);
            }

            var sentences = Enumerable.Range(0, answers.Count)
                .Where(i => answers[i].Line >= 0)
                .GroupBy(i => answers[i].Line);
            foreach (var sentence in sentences)
            {
                var blanks = sentence.ToList(); // in the order the blanks appear
                if (blanks.All(i => results[i]))
                    continue;
                string kind = answers[blanks[0]].Kind;
                bool forms = kind == "forms";
                int next = 0;
                var gaps = forms ? BoardExercises.Forms : BoardExercises.Blanks;
                string template = gaps.Replace(answers[blanks[0]].Sentence, m =>
                {
                    bool wasRight = next < blanks.Count && results[blanks[next]];
                    next++;
                    if (!wasRight)
                        return m.Value;
                    return forms ? BoardExercises.FormOptions(m.Groups[1].Value)[0] : BoardExercises.MainAnswer(m.Groups[1].Value);
                });
                wrong.Add(new Mistake { kind = kind, text = template });
            }

            // The same question twice in one block counts once.
            return wrong.GroupBy(m => m.Key()).Select(g => g.First()).ToList();
        }

        // A quiet line under the buttons: "2 wrong answers. Add to Mistakes". Nothing is saved unless clicked.
        // The line keeps its space while hidden, so the block does not jump when it appears.
        private sealed class Offer
        {
            public FrameworkElement Row;
            public Action<List<Mistake>, int> Show = delegate { };
            public Action Hide = delegate { };
        }

        private static Offer MistakesOffer(Action<List<Mistake>> addMistakes)
        {
            var offer = new Offer();
            if (addMistakes == null)
                return offer;

            var text = Retro.Text("", size: 11, color: Brushes.DimGray);
            var add = Retro.Button("Add to Mistakes", null, null);
            add.Name = "AddToMistakes";
            add.Margin = new Thickness(6, 0, 0, 0);
            add.MinHeight = 20;
            add.Padding = new Thickness(4, 1, 4, 1);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Hidden };
            row.Children.Add(text);
            row.Children.Add(add);

            List<Mistake> pending = null;
            add.Click += delegate
            {
                if (pending == null || pending.Count == 0)
                    return;
                try
                {
                    addMistakes(pending);
                    text.Text = "Added to Mistakes.";
                    add.Visibility = Visibility.Collapsed;
                    pending = null;
                }
                catch (Exception ex)
                {
                    Retro.Message(ex.Message);
                }
            };
            offer.Row = row;
            offer.Show = (wrong, wrongAnswers) =>
            {
                pending = wrong;
                if (wrong.Count == 0)
                {
                    row.Visibility = Visibility.Hidden;
                    return;
                }
                text.Text = wrongAnswers == 1 ? "1 wrong answer." : wrongAnswers + " wrong answers.";
                add.Visibility = Visibility.Visible;
                row.Visibility = Visibility.Visible;
            };
            offer.Hide = () =>
            {
                pending = null;
                row.Visibility = Visibility.Hidden;
            };
            return offer;
        }

        // One line per sentence, with a text box in place of each [[blank]].
        private static void AddBlanks(Panel panel, BoardBlock block, List<Answer> answers)
        {
            int lineIndex = -1;
            foreach (string sentence in BoardExercises.Sentences(block.text))
            {
                lineIndex++;
                int sentenceLine = lineIndex;
                var line = new TextBlock
                {
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 3),
                    LineHeight = 28
                };
                int position = 0;
                foreach (Match blank in BoardExercises.Blanks.Matches(sentence))
                {
                    line.Inlines.Add(new Run(sentence.Substring(position, blank.Index - position)));
                    string expected = blank.Groups[1].Value;
                    var input = new TextBox
                    {
                        Name = "BoardBlankAnswer",
                        MinWidth = 75,
                        // Roughly as wide as the answer, so the box does not give it away.
                        Width = Math.Min(210, Math.Max(85, BoardExercises.MainAnswer(expected).Length * 7))
                    };
                    var normalBackground = input.Background;
                    answers.Add(new Answer
                    {
                        Sentence = sentence,
                        Line = sentenceLine,
                        Kind = "cloze",
                        Expected = expected,
                        Entered = () => input.Text,
                        Mark = right => input.Background = right == null ? normalBackground : right.Value ? RightBackground : WrongBackground,
                        Reveal = () => input.Text = BoardExercises.MainAnswer(expected),
                        Clear = () => input.Text = ""
                    });
                    line.Inlines.Add(new InlineUIContainer(input) { BaselineAlignment = BaselineAlignment.Center });
                    position = blank.Index + blank.Length;
                }
                line.Inlines.Add(new Run(sentence.Substring(position)));
                panel.Children.Add(line);
            }
        }

        private static readonly Brush ChosenBackground = Retro.Navy;

        // One line per sentence; each {{...}} becomes a row of small buttons, one per form.
        private static void AddForms(Panel panel, BoardBlock block, List<Answer> answers)
        {
            int lineIndex = -1;
            foreach (string sentence in BoardExercises.Sentences(block.text))
            {
                lineIndex++;
                int sentenceLine = lineIndex;
                var line = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 3), LineHeight = 28 };
                int position = 0;
                foreach (Match gap in BoardExercises.Forms.Matches(sentence))
                {
                    line.Inlines.Add(new Run(sentence.Substring(position, gap.Index - position)));
                    var options = BoardExercises.FormOptions(gap.Groups[1].Value);
                    string right = options[0];

                    string chosen = null;
                    bool? marked = null;
                    var buttons = new List<Button>();
                    Action paint = () =>
                    {
                        foreach (var button in buttons)
                        {
                            bool selected = (string)button.Tag == chosen;
                            Brush background = Retro.Silver, foreground = Brushes.Black;
                            if (selected && marked == null)
                            {
                                background = ChosenBackground;
                                foreground = Brushes.White;
                            }
                            else if (selected)
                            {
                                background = marked.Value ? RightBackground : WrongBackground;
                            }
                            button.Background = background;
                            foreach (var text in ((StackPanel)button.Content).Children.OfType<TextBlock>())
                                text.Foreground = foreground;
                        }
                    };

                    var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 2, 0) };
                    foreach (string option in BoardExercises.Shown(options))
                    {
                        string value = option;
                        var button = Retro.Button(option, null, null);
                        button.Name = "BoardFormOption";
                        button.Tag = option;
                        button.MinHeight = 20;
                        button.Padding = new Thickness(5, 0, 5, 0);
                        button.Margin = new Thickness(0, 0, 2, 0);
                        button.Click += delegate
                        {
                            chosen = value;
                            marked = null;
                            paint();
                        };
                        buttons.Add(button);
                        row.Children.Add(button);
                    }

                    answers.Add(new Answer
                    {
                        Sentence = sentence,
                        Line = sentenceLine,
                        Kind = "forms",
                        Expected = right,
                        Entered = () => chosen ?? "",
                        Mark = result =>
                        {
                            marked = result;
                            paint();
                        },
                        Reveal = () =>
                        {
                            chosen = right;
                            paint();
                        },
                        Clear = () =>
                        {
                            chosen = null;
                            paint();
                        }
                    });
                    line.Inlines.Add(new InlineUIContainer(row) { BaselineAlignment = BaselineAlignment.Center });
                    position = gap.Index + gap.Length;
                }
                line.Inlines.Add(new Run(sentence.Substring(position)));
                panel.Children.Add(line);
            }
        }

        private static void AddChoices(Panel panel, BoardBlock block, List<Answer> answers)
        {
            int number = 0;
            foreach (var question in BoardExercises.Questions(block))
            {
                var text = Retro.Text(question.text);
                text.Margin = new Thickness(0, number == 0 ? 0 : 16, 0, 0);
                panel.Children.Add(text);

                var choices = new List<RadioButton>();
                foreach (string option in question.options)
                {
                    var choice = new RadioButton
                    {
                        Content = option,
                        GroupName = "BoardChoice" + block.id + number,
                        Margin = new Thickness(0, 6, 0, 0),
                        Foreground = Brushes.Black
                    };
                    choices.Add(choice);
                    panel.Children.Add(choice);
                }

                string expected = question.answer;
                Func<RadioButton> chosen = () => choices.FirstOrDefault(r => r.IsChecked == true);
                answers.Add(new Answer
                {
                    Source = new Mistake { kind = "choice", text = question.text, options = question.options.ToList(), answer = question.answer },
                    Expected = expected,
                    Entered = () =>
                    {
                        var picked = chosen();
                        return picked == null ? "" : Convert.ToString(picked.Content);
                    },
                    Mark = right =>
                    {
                        foreach (var choice in choices)
                        {
                            choice.Foreground = Brushes.Black;
                            choice.FontWeight = FontWeights.Normal;
                        }
                        var picked = chosen();
                        if (right == null || picked == null)
                            return;
                        picked.Foreground = right.Value ? Brushes.DarkGreen : Brushes.Maroon;
                        picked.FontWeight = FontWeights.Bold;
                    },
                    Reveal = () =>
                    {
                        var correct = choices.FirstOrDefault(r => Convert.ToString(r.Content) == expected);
                        if (correct != null)
                            correct.IsChecked = true;
                    },
                    Clear = () =>
                    {
                        foreach (var choice in choices)
                            choice.IsChecked = false;
                    }
                });
                number++;
            }
        }

        // Words with their translations hidden; clicking a word shows or hides its translation.
        private static FrameworkElement Words(BoardBlock block, bool revealed)
        {
            var panel = new StackPanel { Margin = new Thickness(10) };
            var hint = Retro.Text("Click a word to check its translation.", size: 11, color: Brushes.DimGray);
            hint.Margin = new Thickness(0, 0, 0, 8);
            panel.Children.Add(hint);

            var hidden = new List<UIElement>();
            foreach (var word in block.words)
            {
                var details = new StackPanel { Visibility = revealed ? Visibility.Visible : Visibility.Collapsed };
                if (!string.IsNullOrEmpty(word.translation))
                    details.Children.Add(BoardRich.View(null, word.translation));

                var title = BoardRich.View(new List<BoardRun> { new BoardRun { text = word.word, bold = true } }, word.word);
                var item = new StackPanel { Name = "BoardWordReveal", Background = Brushes.Transparent, Cursor = Cursors.Hand };
                item.Children.Add(title);
                item.Children.Add(details);
                item.Children.Add(new Border { Height = 6 });
                item.MouseLeftButtonUp += (s, e) =>
                {
                    details.Visibility = details.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                    e.Handled = true;
                };
                hidden.Add(details);
                panel.Children.Add(item);
            }

            var all = Retro.Button("Show / hide all", null, null);
            all.Click += delegate
            {
                bool show = hidden.Any(d => d.Visibility != Visibility.Visible);
                foreach (var details in hidden)
                    details.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            };
            all.HorizontalAlignment = HorizontalAlignment.Left;
            all.Margin = new Thickness(0, 4, 0, 0);
            panel.Children.Add(all);
            return panel;
        }
    }
}
