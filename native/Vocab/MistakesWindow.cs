using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vocab
{
    // The list of wrong answers collected in board practice. Ticked items (or all, if none are ticked)
    // can be turned into a new board; items can also be removed once they are learned.
    public sealed class MistakesWindow : RetroWindow
    {
        private readonly MistakeRepository repository;
        private readonly StackPanel list = new StackPanel { Margin = new Thickness(6) };
        private readonly List<Tuple<CheckBox, Mistake>> boxes = new List<Tuple<CheckBox, Mistake>>();
        private readonly TextBlock count = Retro.Text("");

        public MistakesWindow(MistakeRepository mistakes)
            : base("Mistakes", 600, Math.Min(620, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            repository = mistakes;
            ForBoard = new List<Mistake>();

            var hint = Retro.Text("Wrong answers you added during board practice. Tick some to practise only those.", size: 11, color: Brushes.DimGray);
            hint.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(hint, Dock.Top);

            var make = Retro.Button("Make board", "boards", MakeBoard);
            make.Name = "MistakesMakeBoard";
            var remove = Retro.Button("Remove ticked", "delete", RemoveTicked);
            remove.Name = "MistakesRemove";
            var buttons = Retro.Row(make, remove, Retro.Button("Close", null, Close));
            DockPanel.SetDock(buttons, Dock.Right);
            var footer = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            footer.Children.Add(buttons);
            footer.Children.Add(count);
            DockPanel.SetDock(footer, Dock.Bottom);

            var layout = new DockPanel { Margin = new Thickness(10) };
            layout.Children.Add(hint);
            layout.Children.Add(footer);
            layout.Children.Add(Retro.Frame(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, inset: true, background: Brushes.White));
            Body = layout;
            Render();
        }

        // Filled when the window closes with "Make board".
        public List<Mistake> ForBoard { get; private set; }

        private void Render()
        {
            list.Children.Clear();
            boxes.Clear();
            var items = repository.Book.items.OrderByDescending(m => m.addedAt).ToList();
            if (items.Count == 0)
                list.Children.Add(Retro.Text("No mistakes yet. After checking an exercise in practice you can add the wrong answers here.", size: 11, color: Brushes.Gray));

            foreach (var item in items)
            {
                var label = new StackPanel();
                label.Children.Add(Retro.Text(Describe(item)));
                string when = DateTimeOffset.FromUnixTimeMilliseconds(item.addedAt).LocalDateTime.ToString("d MMM yyyy");
                label.Children.Add(Retro.Text((item.board.Length > 0 ? item.board + "  ·  " : "") + when, size: 10, color: Brushes.Gray));
                var box = new CheckBox { Content = label, Margin = new Thickness(0, 3, 0, 5), VerticalContentAlignment = VerticalAlignment.Top };
                box.Checked += delegate { UpdateCount(); };
                box.Unchecked += delegate { UpdateCount(); };
                boxes.Add(Tuple.Create(box, item));
                list.Children.Add(box);
            }
            UpdateCount();
        }

        // "Can I have the [bill], please?" / "I look forward to [seeing] you." / "You pay it at the end:  →  bill"
        private static string Describe(Mistake item)
        {
            if (item.kind == "cloze")
                return BoardExercises.Blanks.Replace(item.text, m => "[" + BoardExercises.MainAnswer(m.Groups[1].Value) + "]");
            if (item.kind == "forms")
                return BoardExercises.Forms.Replace(item.text, m => "[" + BoardExercises.FormOptions(m.Groups[1].Value)[0] + "]");
            return item.text + "  →  " + item.answer;
        }

        private void UpdateCount()
        {
            int ticked = boxes.Count(b => b.Item1.IsChecked == true);
            count.Text = boxes.Count + " in total" + (ticked > 0 ? ", " + ticked + " ticked" : "");
        }

        private List<Mistake> Ticked()
        {
            return boxes.Where(b => b.Item1.IsChecked == true).Select(b => b.Item2).ToList();
        }

        private void MakeBoard()
        {
            var chosen = Ticked();
            if (chosen.Count == 0)
                chosen = boxes.Select(b => b.Item2).ToList();
            if (chosen.Count == 0)
                return;
            ForBoard = chosen;
            DialogResult = true;
        }

        private void RemoveTicked()
        {
            var chosen = Ticked();
            if (chosen.Count == 0 || !Retro.Confirm("Remove " + chosen.Count + " item(s) from Mistakes?"))
                return;
            repository.Remove(chosen.Select(m => m.id));
            Render();
        }
    }
}
