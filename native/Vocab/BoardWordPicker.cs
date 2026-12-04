using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Vocab
{
    // Picks cards for a Words block. Result keeps the block's existing words in their order
    // and appends newly ticked ones.
    public sealed class BoardWordPicker : RetroWindow
    {
        private static readonly string[] DisplayCodes = { "translation", "words" };

        private readonly List<BoardPickRow> rows;
        private readonly BoardBlock original;

        private readonly ListBox list = new ListBox { Name = "BoardWordChoices", Background = Brushes.White };
        private readonly TextBox search = new TextBox
        {
            Name = "BoardWordSearch",
            Tag = "Search words or translations",
            Margin = new Thickness(0, 0, 0, 6)
        };
        private readonly ComboBox section = new ComboBox { Width = 160, Margin = new Thickness(0, 0, 5, 0) };
        private readonly ComboBox topic = new ComboBox { Width = 170 };
        private readonly ComboBox display = new ComboBox { Name = "BoardWordDisplay", Width = 240 };
        private readonly TextBox title = new TextBox { Name = "BoardWordTitle" };
        private readonly TextBlock count = Retro.Text("");

        public BoardWordPicker(Store store, BoardBlock block)
            : base("Choose words for the board", 650, Math.Min(700, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            original = block;
            var selected = new HashSet<string>(block.words.Select(w => w.sourceId));
            rows = store.Data.cards.Select(c => new BoardPickRow { Card = c, Selected = selected.Contains(c.id) }).ToList();

            // Words whose card has since been deleted stay selectable, from the copy on the board.
            var known = new HashSet<string>(rows.Select(r => r.Card.id));
            foreach (var word in block.words.Where(w => !known.Contains(w.sourceId)))
            {
                rows.Add(new BoardPickRow
                {
                    Card = new Card { id = word.sourceId, english = word.word, russian = word.translation, explanation = word.explanation },
                    Selected = true
                });
            }

            var layout = new DockPanel { Margin = new Thickness(10) };
            layout.Children.Add(BuildTop(store, block));
            layout.Children.Add(BuildFooter());
            list.ContextMenu = ListMenu();
            ConfigureList();
            layout.Children.Add(Retro.Frame(list, inset: true, background: Brushes.White));
            Body = layout;

            search.TextChanged += delegate { Filter(); };
            section.SelectionChanged += delegate { Filter(); };
            topic.SelectionChanged += delegate { Filter(); };
            Filter();
        }

        public BoardBlock Result { get; private set; }

        private UIElement BuildTop(Store store, BoardBlock block)
        {
            var top = new StackPanel();
            var searchIcon = Retro.Icon("search");
            searchIcon.Margin = new Thickness(0, 0, 6, 6);
            var searchRow = new DockPanel();
            searchRow.Children.Add(searchIcon);
            searchRow.Children.Add(search);
            top.Children.Add(searchRow);

            section.Items.Add("All sections");
            foreach (string name in store.Sections())
                section.Items.Add(name);
            topic.Items.Add("All topics");
            foreach (string name in store.Topics())
                topic.Items.Add(name);
            section.SelectedIndex = 0;
            topic.SelectedIndex = 0;

            title.Text = block.title;
            display.ItemsSource = new[] { "Words and translations", "Words only" };
            display.SelectedIndex = Math.Max(0, Array.IndexOf(DisplayCodes, block.display));

            var settings = new StackPanel { Margin = new Thickness(5, 6, 5, 8) };
            settings.Children.Add(Retro.Row(section, topic));
            var titleLabel = Retro.Text("Title");
            titleLabel.Width = 72;
            var titleRow = new DockPanel { Margin = new Thickness(0, 8, 0, 6) };
            titleRow.Children.Add(titleLabel);
            titleRow.Children.Add(title);
            settings.Children.Add(titleRow);
            var showLabel = Retro.Text("Show");
            showLabel.Width = 72;
            settings.Children.Add(Retro.Row(showLabel, display));

            top.Children.Add(new Expander
            {
                Name = "BoardWordSettings",
                Header = "Filters and display",
                IsExpanded = false,
                Content = settings,
                Margin = new Thickness(0, 0, 0, 7)
            });
            DockPanel.SetDock(top, Dock.Top);
            return top;
        }

        private UIElement BuildFooter()
        {
            var use = Retro.Button("Add words", "yes", UseSelection);
            use.Name = "UseBoardWords";
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(use);
            buttons.Children.Add(Retro.Button("Cancel", null, Close));
            DockPanel.SetDock(buttons, Dock.Right);

            var footer = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            footer.Children.Add(buttons);
            footer.Children.Add(count);
            DockPanel.SetDock(footer, Dock.Bottom);
            return footer;
        }

        private ContextMenu ListMenu()
        {
            var menu = new ContextMenu();
            var selectShown = new MenuItem { Header = "Select shown" };
            selectShown.Click += delegate { SetShown(true); };
            var clearShown = new MenuItem { Header = "Clear shown" };
            clearShown.Click += delegate { SetShown(false); };
            menu.Items.Add(selectShown);
            menu.Items.Add(clearShown);
            return menu;
        }

        // A virtualized list of check boxes bound to BoardPickRow.Selected, so thousands of cards stay fast.
        private void ConfigureList()
        {
            VirtualizingPanel.SetIsVirtualizing(list, true);
            VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(list, true);

            var check = new FrameworkElementFactory(typeof(CheckBox));
            check.SetBinding(ContentControl.ContentProperty, new Binding("Label"));
            check.SetBinding(ToggleButton.IsCheckedProperty, new Binding("Selected")
            {
                Mode = BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            check.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((s, e) => UpdateCount()));
            check.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler((s, e) => UpdateCount()));
            list.ItemTemplate = new DataTemplate { VisualTree = check };
        }

        private void UseSelection()
        {
            var picked = rows.Where(r => r.Selected).ToArray();
            if (picked.Length == 0)
            {
                count.Text = "Choose at least one word.";
                return;
            }

            Result = original.Copy();
            Result.title = string.IsNullOrWhiteSpace(title.Text) ? "Words" : title.Text.Trim();
            Result.display = DisplayCodes[Math.Max(0, display.SelectedIndex)];
            Result.words = new List<BoardWord>();
            foreach (var word in original.words)
            {
                var row = picked.FirstOrDefault(r => r.Card.id == word.sourceId);
                if (row != null)
                    Result.words.Add(BoardWord.From(row.Card));
            }
            foreach (var row in picked)
            {
                if (!Result.words.Any(w => w.sourceId == row.Card.id))
                    Result.words.Add(BoardWord.From(row.Card));
            }
            DialogResult = true;
        }

        private void Filter()
        {
            string query = search.Text.Trim();
            string sectionName = section.SelectedIndex > 0 ? Convert.ToString(section.SelectedItem) : null;
            string topicName = topic.SelectedIndex > 0 ? Convert.ToString(topic.SelectedItem) : null;
            list.ItemsSource = rows.Where(r =>
                (query.Length == 0 || r.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                && (sectionName == null || r.Card.sections.Contains(sectionName))
                && (topicName == null || r.Card.topics.Contains(topicName))).ToArray();
            UpdateCount();
        }

        private void SetShown(bool value)
        {
            foreach (BoardPickRow row in list.ItemsSource)
                row.Selected = value;
            list.Items.Refresh();
            UpdateCount();
        }

        private void UpdateCount()
        {
            count.Text = rows.Count(r => r.Selected) + " selected";
        }
    }
}
