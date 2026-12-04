using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vocab
{
    // A searchable list of cards (word — translation). Used wherever something is linked to a card.
    public sealed class CardPicker : DockPanel
    {
        private readonly List<Card> cards;
        public readonly TextBox Search = new TextBox { Name = "CardSearch", Margin = new Thickness(0, 0, 0, 5) };
        public readonly ListBox List = new ListBox { Name = "CardList", Background = Brushes.White, DisplayMemberPath = "Label" };

        public CardPicker(IEnumerable<Card> source)
        {
            cards = source.OrderBy(c => c.english, StringComparer.CurrentCultureIgnoreCase).ToList();
            var searchRow = new DockPanel();
            var icon = Retro.Icon("search");
            icon.Margin = new Thickness(0, 0, 6, 5);
            searchRow.Children.Add(icon);
            searchRow.Children.Add(Search);
            SetDock(searchRow, Dock.Top);
            Children.Add(searchRow);
            Children.Add(Retro.Frame(List, inset: true, background: Brushes.White));
            Search.TextChanged += delegate { Filter(); };
            List.MouseDoubleClick += (s, e) =>
            {
                if (Selected != null && Chosen != null)
                    Chosen(Selected);
            };
            Filter();
        }

        public event Action<Card> Chosen;

        public Card Selected
        {
            get
            {
                var item = List.SelectedItem as Item;
                return item == null ? null : item.Card;
            }
        }

        public void Select(string cardId)
        {
            List.SelectedItem = List.Items.Cast<Item>().FirstOrDefault(i => i.Card.id == cardId);
        }

        private void Filter()
        {
            string query = Search.Text.Trim();
            List.ItemsSource = cards
                .Where(c => query.Length == 0
                    || (c.english ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                    || (c.russian ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                .Take(300)
                .Select(c => new Item(c))
                .ToList();
        }

        private sealed class Item
        {
            public Item(Card card)
            {
                Card = card;
                Label = string.IsNullOrWhiteSpace(card.russian) ? card.english : card.english + "  —  " + card.russian;
            }

            public Card Card { get; private set; }
            public string Label { get; private set; }
        }
    }

    // Links pieces of a text, note or table to cards: select words in the text, choose a card, "Link".
    // Lists the existing links (with Remove) and the suggested ones (Link / Not this card).
    public sealed class LinkWordsWindow : RetroWindow
    {
        private readonly Store store;
        private readonly BoardBlock working;
        private readonly List<Target> targets = new List<Target>();
        private Target current;

        public readonly ComboBox Part = new ComboBox { Name = "LinkPart", Margin = new Thickness(0, 0, 0, 6) };
        public readonly TextBox Text = new TextBox
        {
            Name = "LinkText",
            IsReadOnly = true,
            IsReadOnlyCaretVisible = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontSize = 14,
            MinHeight = 120
        };
        public readonly CardPicker Cards;
        public readonly StackPanel Links = new StackPanel { Name = "LinkList" };
        public readonly StackPanel Suggestions = new StackPanel { Name = "SuggestionList" };
        private readonly TextBlock hint = Retro.Text("", size: 11, color: Brushes.DimGray);

        // One piece of text that can hold links: the block's text, or one table cell.
        private sealed class Target
        {
            public string Label;
            public Func<List<BoardRun>> Get;
            public Action<List<BoardRun>> Set;

            public override string ToString()
            {
                return Label;
            }
        }

        public LinkWordsWindow(Store data, BoardBlock block)
            : base("Link words to cards", 760, Math.Min(640, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            store = data;
            working = block.Copy();
            Cards = new CardPicker(store.Data.cards);
            Cards.Chosen += card => LinkSelection();

            if (working.kind == "table" && working.table != null)
            {
                for (int r = 0; r < working.table.rows.Count; r++)
                {
                    for (int c = 0; c < working.table.ColumnCount(); c++)
                    {
                        var cell = working.table.rows[r][c];
                        if (string.IsNullOrWhiteSpace(BoardRich.Plain(BoardRich.Effective(cell.runs, cell.text))))
                            continue;
                        targets.Add(new Target
                        {
                            Label = "Row " + (r + 1) + ", column " + (c + 1),
                            Get = () => BoardRich.Effective(cell.runs, cell.text),
                            Set = runs =>
                            {
                                cell.runs = runs;
                                cell.text = BoardRich.Plain(runs);
                            }
                        });
                    }
                }
            }
            else
            {
                targets.Add(new Target
                {
                    Label = "Text",
                    Get = () => BoardRich.Effective(working.runs, working.text),
                    Set = runs =>
                    {
                        working.runs = runs;
                        working.text = BoardRich.Plain(runs);
                    }
                });
            }

            var left = new DockPanel { Margin = new Thickness(0, 0, 10, 0) };
            var top = new StackPanel();
            top.Children.Add(Retro.Text("Select words in the text, choose the card on the right, then press Link. "
                + "The word can be in any form: tends, put it off.", size: 11, color: Brushes.DimGray));
            if (targets.Count > 1)
                top.Children.Add(Part);
            DockPanel.SetDock(top, Dock.Top);
            left.Children.Add(top);

            var lists = new StackPanel();
            lists.Children.Add(Retro.Heading("Linked words", "cards"));
            lists.Children.Add(Links);
            lists.Children.Add(Retro.Heading("Suggestions", "search"));
            lists.Children.Add(Retro.Text("Found by your cards' words. Nothing is linked unless you press Link.", size: 11, color: Brushes.DimGray));
            lists.Children.Add(Suggestions);
            var listScroll = new ScrollViewer { Content = lists, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 220 };
            DockPanel.SetDock(listScroll, Dock.Bottom);
            left.Children.Add(listScroll);
            left.Children.Add(Text);

            var link = Retro.Button("Link", "cards", LinkSelection);
            link.Name = "LinkSelection";
            var right = new DockPanel();
            var linkRow = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            DockPanel.SetDock(link, Dock.Right);
            linkRow.Children.Add(link);
            linkRow.Children.Add(hint);
            DockPanel.SetDock(linkRow, Dock.Bottom);
            right.Children.Add(linkRow);
            right.Children.Add(Cards);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            grid.Children.Add(left);
            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            var ok = Retro.Button("OK", "yes", () =>
            {
                Result = working;
                DialogResult = true;
            });
            ok.Name = "LinkWordsOK";
            var buttons = Retro.Row(ok, Retro.Button("Cancel", null, Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(buttons, Dock.Bottom);

            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(buttons);
            layout.Children.Add(grid);
            Body = layout;

            Part.ItemsSource = targets;
            Part.SelectionChanged += delegate { Show(Part.SelectedItem as Target); };
            if (targets.Count == 0)
            {
                Text.Text = "This table has no text yet.";
                link.IsEnabled = false;
            }
            else
            {
                Part.SelectedIndex = 0;
                Show(targets[0]);
            }
        }

        public BoardBlock Result { get; private set; }

        public BoardBlock Working
        {
            get { return working; }
        }

        private string Plain()
        {
            return BoardRich.Plain(current.Get());
        }

        private void Show(Target target)
        {
            if (target == null)
                return;
            current = target;
            Text.Text = Plain();
            Refresh();
        }

        public void LinkSelection()
        {
            if (current == null)
                return;
            var card = Cards.Selected;
            int start = Text.SelectionStart, length = Text.SelectionLength;
            // Spaces around the selection are not part of the word.
            string plain = Plain();
            while (length > 0 && char.IsWhiteSpace(plain[start]))
            {
                start++;
                length--;
            }
            while (length > 0 && char.IsWhiteSpace(plain[start + length - 1]))
                length--;
            if (length == 0)
            {
                hint.Text = "Select the words to link first.";
                return;
            }
            if (card == null)
            {
                hint.Text = "Choose a card on the right.";
                return;
            }
            current.Set(CardLinks.Link(current.Get(), plain, start, length, card.id));
            hint.Text = "Linked “" + plain.Substring(start, length) + "” to " + card.english + ".";
            Refresh();
        }

        public void LinkRange(int start, int length, string cardId)
        {
            current.Set(CardLinks.Link(current.Get(), Plain(), start, length, cardId));
            Refresh();
        }

        private void Refresh()
        {
            Links.Children.Clear();
            Suggestions.Children.Clear();
            var runs = current.Get();
            string plain = BoardRich.Plain(runs);
            int at = 0;
            foreach (var run in runs.ToList())
            {
                int start = at, length = (run.text ?? "").Length;
                at += length;
                if (string.IsNullOrEmpty(run.card))
                    continue;
                var card = store.Data.cards.FirstOrDefault(c => c.id == run.card);
                var remove = Retro.Tiny("close", "Remove link", () =>
                {
                    current.Set(CardLinks.Unlink(current.Get(), Plain(), start, length));
                    Refresh();
                });
                Links.Children.Add(Row("“" + run.text + "”  ·  card: " + (card == null ? "(deleted card, shown as plain text)" : card.english), remove));
            }
            if (Links.Children.Count == 0)
                Links.Children.Add(Retro.Text("None yet.", size: 11, color: Brushes.Gray));

            foreach (var suggestion in CardLinks.Suggest(plain, runs, store.Data.cards, store.Revision, working.ignored))
            {
                var found = suggestion;
                var accept = Retro.Button("Link", null, () =>
                {
                    current.Set(CardLinks.Link(current.Get(), Plain(), found.Start, found.Length, found.CardId));
                    Refresh();
                });
                accept.Name = "AcceptSuggestion";
                var dismiss = Retro.Button("Not this card", null, () =>
                {
                    working.ignored.Add(found.IgnoreKey);
                    Refresh();
                });
                dismiss.Name = "DismissSuggestion";
                Suggestions.Children.Add(Row("“" + found.Fragment + "”  ·  card: " + found.Word, accept, dismiss));
            }
            if (Suggestions.Children.Count == 0)
                Suggestions.Children.Add(Retro.Text("No suggestions.", size: 11, color: Brushes.Gray));
        }

        private static UIElement Row(string text, params UIElement[] buttons)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var actions = Retro.Row(buttons);
            DockPanel.SetDock(actions, Dock.Right);
            row.Children.Add(actions);
            row.Children.Add(new TextBlock { Text = text, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            return row;
        }
    }

    // Asked right after editing a Text or Note: "Link words to cards?" with one tick box per word
    // that looks like a card. Unticked by default: nothing is linked unless the user ticks it.
    public sealed class LinkSuggestionsWindow : RetroWindow
    {
        private readonly List<Tuple<CheckBox, CardSuggestion>> rows = new List<Tuple<CheckBox, CardSuggestion>>();

        public LinkSuggestionsWindow(IList<CardSuggestion> found, Func<string, Card> findCard)
            : base("Link words to cards?", 460, Math.Min(150 + 30 * found.Count + 90, Math.Min(560, SystemParameters.WorkArea.Height - 30)), resize: true)
        {
            var list = new StackPanel { Name = "SuggestionChoices" };
            foreach (var suggestion in found)
            {
                var card = findCard == null ? null : findCard(suggestion.CardId);
                string meaning = card == null || string.IsNullOrWhiteSpace(card.russian) ? "" : " — " + card.russian;
                var box = new CheckBox
                {
                    Content = new TextBlock { Text = "“" + suggestion.Fragment + "”   (card: " + suggestion.Word + meaning + ")", TextTrimming = TextTrimming.CharacterEllipsis },
                    Margin = new Thickness(0, 3, 0, 3)
                };
                rows.Add(Tuple.Create(box, suggestion));
                list.Children.Add(box);
            }

            var top = new StackPanel();
            top.Children.Add(Retro.Text("These words look like your cards. Tick the ones to link: a click on a linked word opens its card.", size: 12));
            top.Children.Add(Retro.Text("Unticked words will not be offered again for this block.", size: 11, color: Brushes.DimGray));
            if (rows.Count > 2)
            {
                var all = new CheckBox { Content = "All", Margin = new Thickness(0, 8, 0, 2), FontWeight = FontWeights.Bold };
                all.Checked += delegate { foreach (var r in rows) r.Item1.IsChecked = true; };
                all.Unchecked += delegate { foreach (var r in rows) r.Item1.IsChecked = false; };
                top.Children.Add(all);
            }
            top.Margin = new Thickness(0, 0, 0, 6);
            DockPanel.SetDock(top, Dock.Top);

            var link = Retro.Button("Link ticked", "cards", () =>
            {
                Accepted = rows.Where(r => r.Item1.IsChecked == true).Select(r => r.Item2).ToList();
                Declined = rows.Where(r => r.Item1.IsChecked != true).Select(r => r.Item2).ToList();
                DialogResult = true;
            });
            link.Name = "LinkTicked";
            var skip = Retro.Button("Ask later", null, Close);
            skip.Name = "SkipSuggestions";
            var buttons = Retro.Row(link, skip);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(buttons, Dock.Bottom);

            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(top);
            layout.Children.Add(buttons);
            layout.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Body = layout;
        }

        public List<CardSuggestion> Accepted { get; private set; } = new List<CardSuggestion>();
        public List<CardSuggestion> Declined { get; private set; } = new List<CardSuggestion>();

        public void Tick(int index, bool value)
        {
            rows[index].Item1.IsChecked = value;
        }
    }
}
