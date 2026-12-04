using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vocab
{
    // Flashcards: pick a set of cards, then go through them and grade each one.
    public sealed class FlashPanel : ContentControl
    {
        private static readonly Brush StartBackground = Retro.Solid(215, 223, 232);

        private readonly Store store;
        private readonly ComboBox topic = new ComboBox { Width = 280 };
        private readonly ComboBox section = new ComboBox { Width = 280 };
        private readonly ComboBox level = new ComboBox { Width = 280 };
        private readonly TextBlock count = Retro.Text("");
        private string selectedStatus = "";

        private List<Card> queue;
        private int index;
        private bool flipped;

        public FlashPanel(Store data)
        {
            store = data;
            FillFilters();
            Setup();
        }

        public List<Card> Pool()
        {
            return store.Filter("",
                level.SelectedIndex > 0 ? Convert.ToString(level.SelectedItem) : "",
                selectedStatus,
                favorite: false,
                section: section.SelectedIndex > 0 ? Convert.ToString(section.SelectedItem) : "",
                topic: topic.SelectedIndex > 0 ? Convert.ToString(topic.SelectedItem) : "");
        }

        private void FillFilters()
        {
            topic.Items.Add("All topics");
            foreach (string name in store.Topics())
                topic.Items.Add(name);
            section.Items.Add("All sections");
            foreach (string name in store.Sections())
                section.Items.Add(name);
            level.Items.Add("All levels");
            foreach (string name in Defaults.Levels.Skip(1))
                level.Items.Add(name);

            foreach (var box in new[] { topic, section, level })
            {
                box.SelectedIndex = 0;
                box.SelectionChanged += delegate { UpdateCount(); };
            }
        }

        private void UpdateCount()
        {
            count.Text = Pool().Count + " cards";
        }

        // The setup screen. The filter controls are reused, so they are detached from the previous screen first.
        private void Setup()
        {
            foreach (FrameworkElement control in new FrameworkElement[] { topic, section, level, count })
            {
                var parent = control.Parent as Panel;
                if (parent != null)
                    parent.Children.Remove(control);
            }

            var layout = new StackPanel { Margin = new Thickness(14) };
            layout.Children.Add(Retro.Heading("Flashcard Session Setup", "flash"));

            var statuses = new WrapPanel();
            statuses.Children.Add(new TextBlock { Text = "By status:", Width = 85, VerticalAlignment = VerticalAlignment.Center });
            string[] labels = { "All", "Don't know", "Learning", "Know it" };
            string[] icons = { "cards", "no", "learning", "yes" };
            for (int i = 0; i < labels.Length; i++)
            {
                string value = i == 0 ? "" : Defaults.Statuses[i - 1];
                var option = new RadioButton
                {
                    Content = Retro.Row(Retro.Icon(icons[i]), Retro.Text(labels[i], size: 11)),
                    GroupName = "pool",
                    IsChecked = selectedStatus == value,
                    Margin = new Thickness(0, 3, 9, 3),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                option.Checked += delegate
                {
                    selectedStatus = value;
                    UpdateCount();
                };
                statuses.Children.Add(option);
            }
            layout.Children.Add(statuses);

            AddFilterRow(layout, "By level:", level);
            AddFilterRow(layout, "By topic:", topic);
            AddFilterRow(layout, "By section:", section);

            UpdateCount();
            count.Margin = new Thickness(8, 0, 0, 0);
            var start = Retro.Button("Start", "play", () => Start(shuffle: false));
            start.Background = StartBackground;
            var buttons = Retro.Row(start, Retro.Button("Shuffle & Start", "shuffle", () => Start(shuffle: true)), count);
            buttons.Margin = new Thickness(0, 12, 0, 0);
            layout.Children.Add(buttons);

            Content = new Border
            {
                Child = Retro.Frame(layout, inset: true),
                MaxWidth = 530,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(14, 26, 14, 0)
            };
        }

        private static void AddFilterRow(Panel layout, string label, ComboBox box)
        {
            var caption = Retro.Text(label);
            caption.Width = 85;
            var row = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
            row.Children.Add(caption);
            row.Children.Add(box);
            layout.Children.Add(row);
        }

        public void Start(bool shuffle)
        {
            queue = Pool();
            if (queue.Count == 0)
            {
                Retro.Message("No cards match this selection.");
                return;
            }
            if (shuffle)
            {
                // Fisher–Yates
                var random = new Random();
                for (int i = queue.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    var swap = queue[i];
                    queue[i] = queue[j];
                    queue[j] = swap;
                }
            }
            index = 0;
            flipped = false;
            Show();
        }

        public void Flip()
        {
            flipped = !flipped;
            Show();
        }

        public void Answer(string status)
        {
            if (queue == null || index >= queue.Count)
                return;
            string id = queue[index].id;
            var card = store.Data.cards.FirstOrDefault(c => c.id == id);
            if (card != null)
            {
                card.status = status;
                store.Save();
            }
            index++;
            flipped = false;
            Show();
        }

        private void Show()
        {
            var layout = new StackPanel
            {
                Margin = new Thickness(25),
                MaxWidth = 620,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var back = Retro.Button("Back", "back", Setup);
            back.HorizontalAlignment = HorizontalAlignment.Left;
            layout.Children.Add(back);

            if (index >= queue.Count)
            {
                layout.Children.Add(Retro.Heading("Session complete", "yes"));
                layout.Children.Add(Retro.Text("You reviewed " + queue.Count + " cards."));
                layout.Children.Add(Retro.Button("Practise again", "reset", Setup));
                Content = layout;
                return;
            }

            var card = queue[index];
            layout.Children.Add(new TextBlock
            {
                Text = (index + 1) + " / " + queue.Count,
                Margin = new Thickness(0, 12, 0, 8),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            var face = new StackPanel { Margin = new Thickness(25), MinWidth = 370, MinHeight = 190 };
            face.Children.Add(new TextBlock
            {
                Text = flipped ? card.russian : card.english,
                FontWeight = FontWeights.Bold,
                FontSize = 24,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Foreground = flipped ? Retro.Navy : Brushes.Black
            });
            if (flipped)
            {
                face.Children.Add(new TextBlock
                {
                    Text = card.explanation,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 15, 0, 0),
                    TextAlignment = TextAlignment.Center
                });
            }
            else
            {
                face.Children.Add(new TextBlock
                {
                    Text = "Click to reveal",
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(0, 22, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            var cardFrame = Retro.Frame(face, inset: true, background: Brushes.White);
            cardFrame.MouseLeftButtonUp += delegate { Flip(); };
            layout.Children.Add(cardFrame);

            if (flipped)
            {
                var grades = Retro.Row(
                    Retro.Button("Don't know", "no", () => Answer("new")),
                    Retro.Button("Almost", "learning", () => Answer("learning")),
                    Retro.Button("Know it", "yes", () => Answer("known")));
                grades.Margin = new Thickness(0, 12, 0, 0);
                grades.HorizontalAlignment = HorizontalAlignment.Center;
                layout.Children.Add(grades);
            }
            Content = layout;
        }
    }
}
