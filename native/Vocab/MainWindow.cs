using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Vocab
{
    public sealed class MainWindow : RetroWindow
    {
        private const int PageSize = 48;
        private const string NoCardsText = "No cards yet. Add your first word or phrase.";
        private const string NoMatchesText = "No cards match the current filter.";

        private static readonly Brush DividerBrush = Retro.Solid(210, 210, 210);
        private static readonly Brush ExampleBackground = Retro.Solid(244, 244, 255);
        private static readonly Brush AddCardBackground = Retro.Solid(215, 223, 232);

        public readonly Store Store;
        public readonly LanguageChoice ExplanationLanguage;

        // Pages of the vocabulary workspace ("cards", "table", "flash"), each kept alive while it is valid.
        private readonly Grid view = new Grid();
        private readonly Grid workspaces = new Grid();
        private readonly Dictionary<string, Grid> pages = new Dictionary<string, Grid>();
        private readonly Dictionary<string, FrameworkElement> modeViews = new Dictionary<string, FrameworkElement>();
        private FrameworkElement activeView;
        private FrameworkElement vocabularyWorkspace;
        private string current = "cards";

        private BoardsPanel boardWorkspace;
        private Grid boardPage;
        private Exception boardPreparationError;
        private bool navigationPrepared;

        private EditorWindow cardEditor;
        private bool tableNeedsRefresh;

        private List<Card> filteredCards;
        private int cacheRevision;
        private int visible = PageSize;

        // Where the list was before a search started; restored when the search box is cleared.
        private BrowsePosition beforeSearch;
        private string lastSearch = "";
        private bool ready;

        private readonly StackPanel sidebar = new StackPanel();
        private readonly TextBlock status = Retro.Text("");

        private ScrollViewer cardScroll;
        private CenteredCardsPanel cardItems;
        private Button moreCards;
        private Button backToTop;
        private TextBlock emptyCards;

        private readonly TextBox search = new TextBox { Width = 160, Tag = "Search…", Margin = new Thickness(0, 0, 6, 0) };
        private readonly ComboBox level = new ComboBox { Width = 95, Margin = new Thickness(0, 0, 5, 0) };
        private readonly ComboBox state = new ComboBox { Width = 100, Margin = new Thickness(0, 0, 5, 0) };
        private readonly CheckBox favorite = new CheckBox();
        private string section = "";
        private string topic = "";

        public MainWindow(Store store, LanguageChoice language)
            : base(AppInfo.Name, 1220, 820, resize: true)
        {
            Store = store;
            ExplanationLanguage = language;
            MinWidth = 620;
            MinHeight = 400;

            var root = new DockPanel();
            root.Children.Add(BuildToolbar());
            root.Children.Add(BuildStatusBar());

            var navigation = new Grid { Name = "NavigationPage", Margin = new Thickness(4) };
            navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(194) });

            var listArea = new DockPanel { Margin = new Thickness(0, 0, 5, 0) };
            listArea.Children.Add(BuildFilters());
            view.Margin = new Thickness(0, 4, 0, 0);
            listArea.Children.Add(view);
            navigation.Children.Add(listArea);

            var sidebarFrame = Retro.Frame(new ScrollViewer
            {
                Content = sidebar,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            });
            Grid.SetColumn(sidebarFrame, 1);
            navigation.Children.Add(sidebarFrame);

            vocabularyWorkspace = navigation;
            workspaces.Children.Add(navigation);
            root.Children.Add(workspaces);
            Body = root;

            Loaded += delegate { PrepareNavigation(); };
            search.TextChanged += delegate { OnSearchChanged(); };
            level.SelectionChanged += delegate { Refresh(); };
            state.SelectionChanged += delegate { Refresh(); };
            favorite.Checked += delegate { Refresh(); };
            favorite.Unchecked += delegate { Refresh(); };
            Closing += OnClosing;
            PreviewKeyDown += OnPreviewKeyDown;

            ready = true;
            Refresh();
        }

        public List<Card> Filtered
        {
            get
            {
                if (filteredCards == null)
                {
                    string levelFilter = level.SelectedIndex > 0 ? Convert.ToString(level.SelectedItem) : "";
                    string statusFilter = state.SelectedIndex > 0 ? Defaults.Statuses[state.SelectedIndex - 1] : "";
                    filteredCards = Store.Filter(search.Text, levelFilter, statusFilter, favorite.IsChecked == true, section, topic);
                }
                return filteredCards;
            }
        }

        public string BoardPreparationError
        {
            get { return boardPreparationError == null ? "" : boardPreparationError.Message; }
        }

        private UIElement BuildToolbar()
        {
            var modes = new WrapPanel();
            modes.Children.Add(Retro.Button("Cards", "cards", () => Switch("cards")));
            modes.Children.Add(Retro.Button("Table", "table", () => Switch("table")));
            modes.Children.Add(Retro.Button("Flashcards", "flash", () => Switch("flash")));
            modes.Children.Add(Retro.Button("Boards", "boards", () => Switch("boards")));

            var add = Retro.Button("Add Card", "add", () => Edit(null));
            add.Background = AddCardBackground;
            add.Padding = new Thickness(10, 3, 10, 3);
            Button database = null;
            database = Retro.Button("Database", "save", () => OpenDatabaseMenu(database));
            database.Name = "DatabaseMenu";
            database.ToolTip = "Export or import the whole database (cards, boards, pictures)";
            var actions = Retro.Row(
                Retro.Button("Import Cards", "import", Import),
                Retro.Button("Export to Excel", "export", Export),
                database,
                add);
            DockPanel.SetDock(actions, Dock.Right);

            var toolbar = new DockPanel { Margin = new Thickness(4, 3, 4, 3) };
            toolbar.Children.Add(actions);
            toolbar.Children.Add(modes);
            DockPanel.SetDock(toolbar, Dock.Top);
            return toolbar;
        }

        private UIElement BuildFilters()
        {
            level.Items.Add("All Levels");
            foreach (string name in Defaults.Levels.Skip(1))
                level.Items.Add(name);
            level.SelectedIndex = 0;

            state.Items.Add("All Statuses");
            foreach (string name in Defaults.Statuses)
                state.Items.Add(Defaults.Status(name));
            state.SelectedIndex = 0;

            favorite.Content = Retro.Row(Retro.Icon("favorite"), Retro.Text("Favorites"));

            var filters = new WrapPanel { Margin = new Thickness(7, 6, 7, 6) };
            filters.Children.Add(Retro.Icon("search"));
            filters.Children.Add(search);
            filters.Children.Add(level);
            filters.Children.Add(state);
            filters.Children.Add(favorite);
            filters.Children.Add(Retro.Button("Reset", "reset", Reset));

            var frame = Retro.Frame(filters, inset: true);
            DockPanel.SetDock(frame, Dock.Top);
            return frame;
        }

        private UIElement BuildStatusBar()
        {
            var credit = new TextBlock
            {
                Name = "AppCredit",
                Text = "Version " + AppInfo.Version + "  ·  " + AppInfo.Contact,
                FontSize = 10,
                Foreground = Brushes.DimGray,
                Margin = new Thickness(8, 4, 8, 3),
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(credit, Dock.Right);

            status.TextTrimming = TextTrimming.CharacterEllipsis;
            status.Margin = new Thickness(5, 3, 5, 3);

            var bar = new DockPanel();
            bar.Children.Add(credit);
            bar.Children.Add(status);
            var frame = Retro.Frame(bar, inset: true);
            DockPanel.SetDock(frame, Dock.Bottom);
            return frame;
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            if (reloading)
                return;
            if (boardWorkspace != null && !boardWorkspace.ConfirmLeave())
                e.Cancel = true;
            else if (cardEditor != null)
                cardEditor.CloseForExit();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control)
                return;

            if (e.Key == Key.F && current != "boards")
            {
                search.Focus();
                search.SelectAll();
                e.Handled = true;
            }
            else if (e.Key == Key.N)
            {
                if (current == "boards")
                    boardWorkspace.NewBoard();
                else
                    Edit(null);
                e.Handled = true;
            }
        }

        public void Reset()
        {
            ready = false;
            search.Text = "";
            level.SelectedIndex = 0;
            state.SelectedIndex = 0;
            favorite.IsChecked = false;
            section = "";
            topic = "";
            beforeSearch = null;
            ready = true;
            Refresh();
        }

        public void Switch(string which)
        {
            bool leavingBoards = current == "boards" && which != "boards";
            if (leavingBoards && boardWorkspace != null && !boardWorkspace.ConfirmLeave())
                return;

            if (cacheRevision != Store.Revision)
            {
                // The data was saved from somewhere else (flashcards, boards, the editor's tag box).
                filteredCards = null;
                modeViews.Remove("cards");
                modeViews.Remove("table");
                cacheRevision = Store.Revision;
                BuildSidebar();
            }
            else if (current == which)
            {
                return;
            }

            if (which == "boards")
                EnsureBoards();
            current = which;
            Render();
        }

        // Rebuilds the current page from scratch. Used when the filter changes;
        // single-card changes go through ApplyCardChanges instead.
        public void Refresh()
        {
            Refresh(null);
        }

        // With a saved position, the same number of cards is opened again and the scroll position restored.
        private void Refresh(BrowsePosition restore)
        {
            if (!ready)
                return;
            filteredCards = null;
            modeViews.Clear();
            pages.Clear();
            view.Children.Clear();
            cacheRevision = Store.Revision;
            visible = restore == null ? PageSize : Math.Max(PageSize, restore.Visible);
            Render();
            BuildSidebar();
            if (restore == null)
                return;

            if (current == "cards" && cardScroll != null)
            {
                cardScroll.UpdateLayout();
                cardScroll.ScrollToVerticalOffset(restore.CardOffset);
            }
            else if (current == "table" && restore.Table != null && activeView is DataGrid)
            {
                restore.Table.Restore((DataGrid)activeView, Filtered);
            }
        }

        private void OnSearchChanged()
        {
            string text = search.Text.Trim();
            bool started = lastSearch.Length == 0 && text.Length > 0;
            bool cleared = lastSearch.Length > 0 && text.Length == 0;
            lastSearch = text;

            if (started && ready)
            {
                FrameworkElement table;
                modeViews.TryGetValue("table", out table);
                beforeSearch = new BrowsePosition
                {
                    Visible = visible,
                    CardOffset = cardScroll == null ? 0 : cardScroll.VerticalOffset,
                    Table = TableState.Capture(table as DataGrid),
                    Filters = FilterKey()
                };
            }
            if (cleared)
            {
                // Only if nothing else in the filter changed meanwhile; otherwise it is a different list.
                var back = beforeSearch != null && beforeSearch.Filters == FilterKey() ? beforeSearch : null;
                beforeSearch = null;
                Refresh(back);
                return;
            }
            Refresh();
        }

        private string FilterKey()
        {
            return level.SelectedIndex + "|" + state.SelectedIndex + "|" + favorite.IsChecked + "|" + section + "|" + topic;
        }

        private sealed class BrowsePosition
        {
            public int Visible;
            public double CardOffset;
            public TableState Table;
            public string Filters;
        }

        private void Render()
        {
            bool boards = current == "boards";
            vocabularyWorkspace.Visibility = boards ? Visibility.Hidden : Visibility.Visible;
            if (boardPage != null)
                boardPage.Visibility = boards ? Visibility.Visible : Visibility.Hidden;

            if (boards)
            {
                EnsureBoards();
                boardPage.Visibility = Visibility.Visible;
                activeView = boardWorkspace;
                status.Text = "Boards - your personal study materials";
                return;
            }

            FrameworkElement page;
            if (!modeViews.TryGetValue(current, out page))
            {
                if (current == "cards")
                    page = RenderCards();
                else if (current == "table")
                    page = RenderTable();
                else
                    page = new FlashPanel(Store);
                modeViews[current] = page;
            }
            activeView = page;

            if (current == "table" && tableNeedsRefresh)
            {
                UpdateTableSource((DataGrid)activeView, Filtered);
                tableNeedsRefresh = false;
            }
            MountPage(current, activeView);
            UpdateStatusLine();
        }

        private void UpdateStatusLine()
        {
            var cards = Store.Data.cards;
            status.Text = "Total: " + cards.Count
                + "    Shown: " + Filtered.Count
                + "    Favorites: " + cards.Count(c => c.favorite)
                + (section.Length > 0 ? "    Section: " + section : "")
                + (topic.Length > 0 ? "    Topic: " + topic : "");
        }

        private void MountPage(string key, FrameworkElement element)
        {
            Grid page;
            if (!pages.TryGetValue(key, out page) || !ReferenceEquals(page.Children[0], element))
            {
                if (page != null)
                    view.Children.Remove(page);
                page = new Grid { Name = "NavigationPage" };
                page.Children.Add(element);
                pages[key] = page;
                view.Children.Add(page);
            }
            foreach (var entry in pages)
                entry.Value.Visibility = entry.Key == current ? Visibility.Visible : Visibility.Hidden;
        }

        private void DropPage(string key)
        {
            modeViews.Remove(key);
            Grid page;
            if (pages.TryGetValue(key, out page))
            {
                view.Children.Remove(page);
                pages.Remove(key);
            }
        }

        private void EnsureBoards()
        {
            if (boardWorkspace != null)
                return;
            boardWorkspace = new BoardsPanel(Store);
            boardPage = new Grid { Name = "NavigationPage", Visibility = Visibility.Hidden, Margin = new Thickness(4) };
            boardPage.Children.Add(boardWorkspace);
            workspaces.Children.Add(boardPage);
            boardPreparationError = null;
        }

        // Builds the other pages once the window is up, so the first switch is instant.
        private void PrepareNavigation()
        {
            if (navigationPrepared)
                return;
            navigationPrepared = true;

            var shown = activeView;
            if (!modeViews.ContainsKey("table"))
            {
                modeViews["table"] = RenderTable();
                MountPage("table", modeViews["table"]);
            }
            if (!modeViews.ContainsKey("flash"))
            {
                modeViews["flash"] = new FlashPanel(Store);
                MountPage("flash", modeViews["flash"]);
            }
            try
            {
                EnsureBoards();
            }
            catch (Exception ex)
            {
                boardPreparationError = ex;
            }
            EnsureCardEditor();
            activeView = shown;
        }

        private void EnsureCardEditor()
        {
            if (cardEditor != null)
                return;
            cardEditor = new EditorWindow(Store, ExplanationLanguage, null)
            {
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            cardEditor.PrepareForReuse();
        }

        public void Edit(Card card)
        {
            EnsureCardEditor();
            int revisionBefore = Store.Revision;
            var sectionsBefore = card == null ? new List<string>() : card.sections.ToList();
            var topicsBefore = card == null ? new List<string>() : card.topics.ToList();

            cardEditor.LoadCard(card);
            cardEditor.ShowDialog();

            if (cardEditor.Saved)
            {
                var saved = cardEditor.Draft;
                bool tagsChanged = card == null
                    || !sectionsBefore.SequenceEqual(saved.sections)
                    || !topicsBefore.SequenceEqual(saved.topics);
                ApplyCardChanges(new[] { saved.id }, tagsChanged);
            }
            else if (revisionBefore != Store.Revision)
            {
                // A new section or topic was added in the editor and then cancelled.
                BuildSidebar();
            }
        }

        public void Detail(Card card)
        {
            var window = new DetailWindow(Store, card) { Owner = this };
            window.EditRequested += delegate
            {
                window.Close();
                Edit(card);
            };
            window.ShowDialog();
        }

        private void Delete(Card card)
        {
            if (!Retro.Confirm("Delete \"" + card.english + "\"?"))
                return;
            Store.Data.cards.Remove(card);
            Store.Save();
            ApplyCardChanges(new[] { card.id }, tagsChanged: card.sections.Count > 0 || card.topics.Count > 0);
        }

        private void ToggleFavorite(Card card)
        {
            card.favorite = !card.favorite;
            Store.Save();
            ApplyCardChanges(new[] { card.id }, tagsChanged: false);
        }

        // Updates every page after a few cards were added, edited, deleted or (un)favorited.
        // Only the tiles of those cards are rebuilt; the rest of a long list stays as it is.
        private void ApplyCardChanges(ICollection<string> changedIds, bool tagsChanged)
        {
            double offset = cardScroll == null ? 0 : cardScroll.VerticalOffset;
            filteredCards = null;
            var filtered = Filtered;
            cacheRevision = Store.Revision;

            if (cardItems != null)
            {
                SyncCardTiles(filtered, new HashSet<string>(changedIds));
                UpdateCardFooter(filtered);
                cardScroll.UpdateLayout();
                cardScroll.ScrollToVerticalOffset(offset);
            }

            FrameworkElement table;
            if (modeViews.TryGetValue("table", out table))
            {
                if (current == "table")
                    UpdateTableSource((DataGrid)table, filtered);
                else
                    tableNeedsRefresh = true;
            }

            // The flashcard deck keeps its own copy of the list, so it is rebuilt.
            DropPage("flash");
            if (current == "flash")
                Render();

            if (tagsChanged)
                BuildSidebar();
            UpdateStatusLine();
        }

        private void SyncCardTiles(List<Card> filtered, HashSet<string> changedIds)
        {
            var wanted = filtered.Take(visible).ToList();
            var wantedIds = new HashSet<string>(wanted.Select(c => c.id));
            var children = cardItems.Children;

            var kept = new Dictionary<string, UIElement>();
            for (int i = children.Count - 1; i >= 0; i--)
            {
                string id = ((FrameworkElement)children[i]).Tag as string;
                if (id != null && wantedIds.Contains(id) && !changedIds.Contains(id) && !kept.ContainsKey(id))
                    kept[id] = children[i];
                else
                    children.RemoveAt(i);
            }

            for (int i = 0; i < wanted.Count; i++)
            {
                UIElement tile;
                if (kept.TryGetValue(wanted[i].id, out tile))
                {
                    if (i < children.Count && ReferenceEquals(children[i], tile))
                        continue;
                    children.Remove(tile);
                }
                else
                {
                    tile = CardTile(wanted[i]);
                }
                children.Insert(i, tile);
            }

            while (children.Count > wanted.Count)
                children.RemoveAt(children.Count - 1);
        }

        private void UpdateCardFooter(List<Card> filtered)
        {
            moreCards.Visibility = filtered.Count > visible ? Visibility.Visible : Visibility.Collapsed;
            emptyCards.Text = Store.Data.cards.Count == 0 ? NoCardsText : NoMatchesText;
            emptyCards.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private FrameworkElement RenderCards()
        {
            cardItems = new CenteredCardsPanel { Margin = new Thickness(4), Name = "CardItems" };
            foreach (var card in Filtered.Take(visible))
                cardItems.Children.Add(CardTile(card));

            moreCards = Retro.Button("Show more", null, ShowMoreCards);
            moreCards.Name = "MoreCards";
            moreCards.Focusable = false;
            moreCards.HorizontalAlignment = HorizontalAlignment.Center;
            moreCards.Margin = new Thickness(10);

            emptyCards = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(20) };
            UpdateCardFooter(Filtered);

            var list = new StackPanel();
            list.Children.Add(cardItems);
            list.Children.Add(moreCards);
            list.Children.Add(emptyCards);

            cardScroll = new ScrollViewer
            {
                Name = "CardScroll",
                Content = list,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            var scroll = cardScroll;
            backToTop = Retro.Button("Back to top", "up", () => scroll.ScrollToTop());
            backToTop.Name = "BackToTop";
            backToTop.HorizontalAlignment = HorizontalAlignment.Right;
            backToTop.VerticalAlignment = VerticalAlignment.Bottom;
            backToTop.Margin = new Thickness(12, 12, 25, 12);
            backToTop.Visibility = Visibility.Collapsed;
            var topButton = backToTop;
            scroll.ScrollChanged += delegate
            {
                topButton.Visibility = scroll.VerticalOffset > 300 ? Visibility.Visible : Visibility.Collapsed;
            };

            var grid = new Grid();
            grid.Children.Add(cardScroll);
            grid.Children.Add(backToTop);
            return Retro.Frame(grid, inset: true);
        }

        public void ShowMoreCards()
        {
            if (cardItems == null || current != "cards")
                return;

            double offset = cardScroll.VerticalOffset;
            var filtered = Filtered;
            foreach (var card in filtered.Skip(cardItems.Children.Count).Take(PageSize))
                cardItems.Children.Add(CardTile(card));
            visible = cardItems.Children.Count;
            moreCards.Visibility = filtered.Count > visible ? Visibility.Visible : Visibility.Collapsed;
            cardScroll.UpdateLayout();
            cardScroll.ScrollToVerticalOffset(offset);
        }

        private Border CardTile(Card card)
        {
            var body = new StackPanel { Margin = new Thickness(7) };

            var star = Retro.Tiny("favorite", card.favorite ? "Remove favorite" : "Favorite", () => ToggleFavorite(card));
            star.Template = (ControlTemplate)Application.Current.Resources["FlatButton"];
            star.Opacity = card.favorite ? 1.0 : 0.5;
            DockPanel.SetDock(star, Dock.Right);
            var header = new DockPanel();
            header.Children.Add(star);
            header.Children.Add(Retro.Text(card.english, bold: true));
            body.Children.Add(header);

            body.Children.Add(new Border
            {
                BorderBrush = DividerBrush,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Margin = new Thickness(0, 4, 0, 4)
            });
            body.Children.Add(Retro.Text(card.russian));

            if (!string.IsNullOrEmpty(card.example))
            {
                string example = card.example.Split('\n')[0].Trim();
                if (example.Length > 90)
                    example = example.Substring(0, 87) + "…";
                body.Children.Add(new Border
                {
                    Background = ExampleBackground,
                    BorderBrush = Retro.Navy,
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Margin = new Thickness(0, 4, 0, 4),
                    Child = new TextBlock
                    {
                        Text = example,
                        FontSize = 11,
                        FontStyle = FontStyles.Italic,
                        Foreground = Retro.Navy,
                        Margin = new Thickness(5, 1, 0, 1),
                        TextWrapping = TextWrapping.Wrap
                    }
                });
            }

            body.Children.Add(CardView.Tags(card));

            var actions = Retro.Row(
                Retro.Tiny("book", "Open", () => Detail(card)),
                Retro.Tiny("edit", "Edit", () => Edit(card)),
                Retro.Tiny("image", "Save card as PNG", () => CardView.Export(Store, card)),
                Retro.Tiny("delete", "Delete", () => Delete(card)));
            actions.Margin = new Thickness(0, 7, 0, 0);
            body.Children.Add(actions);

            if (card.attachments.Count > 0)
                AddImageToggle(body, card);

            var tile = Retro.Frame(body, inset: false, background: Brushes.White);
            tile.Tag = card.id;
            tile.Width = 335;
            tile.Margin = new Thickness(3.5, 0, 3.5, 7);
            tile.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 2)
                    Detail(card);
            };
            return tile;
        }

        // Images are loaded only when the user expands them: decoding pictures for
        // hundreds of tiles up front would make the list slow to open.
        private void AddImageToggle(Panel body, Card card)
        {
            var images = new StackPanel { Visibility = Visibility.Collapsed };
            var toggle = Retro.Button("Images (" + card.attachments.Count + ")", "attach", () =>
            {
                if (images.Children.Count == 0)
                {
                    foreach (var attachment in card.attachments)
                        images.Children.Add(CardView.Image(Store, attachment, 280));
                }
                images.Visibility = images.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            });
            toggle.HorizontalAlignment = HorizontalAlignment.Left;
            toggle.Margin = new Thickness(0, 4, 0, 0);
            body.Children.Add(toggle);
            body.Children.Add(images);
        }

        private DataGrid RenderTable()
        {
            var table = new DataGrid
            {
                ItemsSource = Filtered,
                SelectionMode = DataGridSelectionMode.Single,
                EnableRowVirtualization = true,
                EnableColumnVirtualization = true
            };
            VirtualizingPanel.SetVirtualizationMode(table, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(table, true);

            var columns = new[]
            {
                new { Field = "english", Header = "Word or Phrase" },
                new { Field = "russian", Header = "Translation" },
                new { Field = "synonyms", Header = "Synonyms" },
                new { Field = "antonyms", Header = "Antonyms" },
                new { Field = "example", Header = "Example" },
                new { Field = "explanation", Header = "Explanation" },
                new { Field = "sections", Header = "Sections" },
                new { Field = "topics", Header = "Topics" },
                new { Field = "level", Header = "Level" },
                new { Field = "status", Header = "Status" }
            };
            foreach (var column in columns)
            {
                double width = column.Field == "level" ? 55 : column.Field == "status" ? 80 : 155;
                table.Columns.Add(new DataGridTextColumn
                {
                    Header = column.Header,
                    Binding = new Binding(column.Field) { Converter = new TableText() },
                    Width = width
                });
            }

            table.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Favorite",
                CellTemplate = FavoriteCellTemplate(),
                Width = 60
            });
            table.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Actions",
                CellTemplate = ActionsCellTemplate(),
                Width = 120
            });

            table.MouseDoubleClick += delegate
            {
                var card = table.SelectedItem as Card;
                if (card != null)
                    Detail(card);
            };
            return table;
        }

        private DataTemplate FavoriteCellTemplate()
        {
            var button = new FrameworkElementFactory(typeof(Button));
            button.SetValue(FrameworkElement.ToolTipProperty, "Toggle favorite");
            button.SetValue(Control.TemplateProperty, Application.Current.Resources["FlatButton"]);
            button.AppendChild(IconFactory("favorite", new Binding("favorite") { Converter = new FavoriteOpacity() }));
            button.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
                ToggleFavorite((Card)((FrameworkElement)s).DataContext)));
            return new DataTemplate { VisualTree = button };
        }

        private DataTemplate ActionsCellTemplate()
        {
            var row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            AddActionButton(row, "book", "Open", Detail);
            AddActionButton(row, "edit", "Edit", Edit);
            AddActionButton(row, "image", "Save PNG", card => CardView.Export(Store, card));
            AddActionButton(row, "delete", "Delete", Delete);
            return new DataTemplate { VisualTree = row };
        }

        private static void AddActionButton(FrameworkElementFactory row, string icon, string tip, Action<Card> action)
        {
            var button = new FrameworkElementFactory(typeof(Button));
            button.SetValue(FrameworkElement.ToolTipProperty, tip);
            button.SetValue(Control.PaddingProperty, new Thickness(3, 1, 0, 1));
            var image = IconFactory(icon, null);
            image.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 3, 0));
            button.AppendChild(image);
            button.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
                action((Card)((FrameworkElement)s).DataContext)));
            row.AppendChild(button);
        }

        private static FrameworkElementFactory IconFactory(string icon, Binding opacity)
        {
            var image = new FrameworkElementFactory(typeof(Image));
            image.SetValue(Image.SourceProperty, Retro.Bitmap(icon));
            image.SetValue(FrameworkElement.WidthProperty, 16.0);
            image.SetValue(FrameworkElement.HeightProperty, 16.0);
            if (opacity != null)
                image.SetBinding(UIElement.OpacityProperty, opacity);
            return image;
        }

        private static void UpdateTableSource(DataGrid table, List<Card> cards)
        {
            var tableState = TableState.Capture(table);
            table.ItemsSource = cards;
            tableState.Restore(table, cards);
        }

        private void BuildSidebar()
        {
            sidebar.Children.Clear();
            var title = Retro.Row(Retro.Icon("folder"), Retro.Text("Filter by Section / Topic", bold: true, size: 11, color: Brushes.White));
            title.Background = Retro.Navy;
            title.Margin = new Thickness(2);
            sidebar.Children.Add(title);

            AddTagGroup("section", "Sections", Store.Sections(), Defaults.Sections, 250);
            AddTagGroup("topic", "Topics", Store.Topics(), Defaults.Topics, 240);
        }

        private void AddTagGroup(string kind, string heading, string[] names, string[] builtIn, double height)
        {
            bool isSection = kind == "section";
            string selected = isSection ? section : topic;

            var header = new DockPanel { Margin = new Thickness(5, 4, 4, 2) };
            var clear = Retro.Tiny("close", "Clear filter", () => SetTagFilter(kind, ""));
            DockPanel.SetDock(clear, Dock.Right);
            header.Children.Add(clear);
            header.Children.Add(Retro.Text(heading, bold: true, size: 11));
            sidebar.Children.Add(header);

            var counts = new Dictionary<string, int>();
            foreach (var card in Store.Data.cards)
            {
                foreach (string name in (isSection ? card.sections : card.topics).Distinct())
                {
                    int count;
                    counts.TryGetValue(name, out count);
                    counts[name] = count + 1;
                }
            }

            var list = new StackPanel();
            foreach (string name in names)
            {
                bool active = selected == name;
                var row = new DockPanel
                {
                    Margin = new Thickness(5, 0, 4, 0),
                    Background = active ? Retro.Navy : Brushes.Transparent
                };

                int used;
                counts.TryGetValue(name, out used);
                var count = Retro.Text(used.ToString(), size: 10, color: Brushes.Gray);
                count.Margin = new Thickness(3, 0, 1, 0);
                DockPanel.SetDock(count, Dock.Right);
                row.Children.Add(count);

                if (!builtIn.Contains(name))
                {
                    string tag = name;
                    var delete = Retro.Tiny("delete", "Delete", () => DeleteTag(kind, tag));
                    delete.MinHeight = 16;
                    delete.Height = 18;
                    delete.Padding = new Thickness(1);
                    DockPanel.SetDock(delete, Dock.Right);
                    row.Children.Add(delete);
                }

                var label = Retro.Text(name, size: 11, color: active ? Brushes.White : Brushes.Black);
                label.Margin = new Thickness(0, 3, 0, 3);
                string value = name;
                label.MouseLeftButtonUp += delegate { SetTagFilter(kind, selected == value ? "" : value); };
                row.Children.Add(label);
                list.Children.Add(row);
            }
            sidebar.Children.Add(new ScrollViewer
            {
                Content = list,
                Height = height,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            });

            var input = new TextBox { Width = 140, MinHeight = 22, Tag = isSection ? "New section…" : "New topic…" };
            var add = Retro.Tiny("add", "Add", () => AddCustomTag(kind, input.Text));
            var addRow = Retro.Row(input, add);
            addRow.Margin = new Thickness(4);
            sidebar.Children.Add(addRow);
        }

        private void SetTagFilter(string kind, string value)
        {
            if (kind == "section")
                section = value;
            else
                topic = value;
            Refresh();
        }

        private void AddCustomTag(string kind, string text)
        {
            string name = text.Trim();
            if (name.Length == 0)
                return;
            var existing = kind == "section" ? Store.Sections() : Store.Topics();
            if (!existing.Contains(name))
                (kind == "section" ? Store.Data.settings.customSections : Store.Data.settings.customTopics).Add(name);
            Store.Save();
            Refresh();
        }

        private void DeleteTag(string kind, string name)
        {
            bool isSection = kind == "section";
            var tagged = Store.Data.cards.Where(c => (isSection ? c.sections : c.topics).Contains(name)).ToList();
            if (tagged.Count > 0 && !Retro.Confirm("Delete \"" + name + "\" and remove it from " + tagged.Count + " card(s)?"))
                return;

            foreach (var card in tagged)
                (isSection ? card.sections : card.topics).Remove(name);
            (isSection ? Store.Data.settings.customSections : Store.Data.settings.customTopics).Remove(name);
            if (isSection && section == name)
                section = "";
            if (!isSection && topic == name)
                topic = "";
            Store.Save();
            Refresh();
        }

        private void Import()
        {
            new ImportWindow(Store) { Owner = this }.ShowDialog();
            Refresh();
        }

        // ---- whole database ----

        private bool reloading;

        private void OpenDatabaseMenu(Button button)
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            var export = new MenuItem { Header = "Export database (.zip)...", Icon = Retro.Icon("export") };
            export.Click += delegate { Guard(ExportDatabase); };
            var import = new MenuItem { Header = "Import database (.zip)...", Icon = Retro.Icon("import") };
            import.Click += delegate { Guard(ImportDatabase); };
            menu.Items.Add(export);
            menu.Items.Add(import);
            menu.IsOpen = true;
        }

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Retro.Message(ex.Message);
            }
        }

        private void ExportDatabase()
        {
            if (boardWorkspace != null && boardWorkspace.IsDirty)
                Retro.Message("The open board has unsaved changes; the export contains the board as it was last saved.");
            var dialog = new SaveFileDialog
            {
                Filter = "Database archive (*.zip)|*.zip",
                FileName = "Vocabulary database " + DateTime.Now.ToString("yyyy-MM-dd") + ".zip"
            };
            if (dialog.ShowDialog(this) != true)
                return;
            int files = DatabaseArchive.Export(Store.Root, dialog.FileName);
            Retro.Message("Exported " + Store.Data.cards.Count + " cards with boards and pictures (" + files + " files).");
        }

        private void ImportDatabase()
        {
            if (!Retro.Confirm("Replace your cards, boards and mistakes with the ones in an archive?\n\n"
                + "Your current data is backed up first (NativeData\\Backups). Pictures are added, none are deleted."))
                return;
            if (boardWorkspace != null && !boardWorkspace.ConfirmLeave())
                return;
            var dialog = new OpenFileDialog { Filter = "Database archive (*.zip)|*.zip" };
            if (dialog.ShowDialog(this) != true)
                return;
            string backup = DatabaseArchive.Import(dialog.FileName, Store.Root);
            Retro.Message("Database imported." + (backup == null ? "" : "\n\nYour previous data is in " + backup));
            Reload();
        }

        // Opens the data again from disk in a new main window (after an import).
        public void Reload()
        {
            var fresh = new MainWindow(new Store(Store.Root), ExplanationLanguage);
            Application.Current.MainWindow = fresh;
            fresh.Show();
            reloading = true;
            if (cardEditor != null)
                cardEditor.CloseForExit();
            Close();
        }

        private void Export()
        {
            var dialog = new SaveFileDialog { Filter = "Excel workbook (*.xlsx)|*.xlsx", FileName = "Vocabulary.xlsx" };
            if (dialog.ShowDialog(this) != true)
                return;
            Tables.WriteXlsx(dialog.FileName, Tables.Export(Store.Data.cards));
            Retro.Message("Exported " + Store.Data.cards.Count + " cards.");
        }


        // Selection, sort order and scroll position of the table, carried over when its rows are replaced.
        private sealed class TableState
        {
            private SortDescription[] sorts = new SortDescription[0];
            private string selectedId;
            private double vertical;
            private double horizontal;

            public static TableState Capture(DataGrid table)
            {
                var result = new TableState();
                if (table == null)
                    return result;
                var scroll = FindScrollViewer(table);
                if (scroll != null)
                {
                    result.vertical = scroll.VerticalOffset;
                    result.horizontal = scroll.HorizontalOffset;
                }
                var card = table.SelectedItem as Card;
                result.selectedId = card == null ? null : card.id;
                result.sorts = table.Items.SortDescriptions.ToArray();
                return result;
            }

            public void Restore(DataGrid table, List<Card> cards)
            {
                foreach (var sort in sorts)
                {
                    if (!table.Items.SortDescriptions.Contains(sort))
                        table.Items.SortDescriptions.Add(sort);
                }
                if (selectedId != null)
                    table.SelectedItem = cards.FirstOrDefault(c => c.id == selectedId);

                table.UpdateLayout();
                var scroll = FindScrollViewer(table);
                if (scroll != null)
                {
                    scroll.ScrollToVerticalOffset(vertical);
                    scroll.ScrollToHorizontalOffset(horizontal);
                }
            }

            private static ScrollViewer FindScrollViewer(DependencyObject parent)
            {
                var scroll = parent as ScrollViewer;
                if (scroll != null)
                    return scroll;
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                {
                    scroll = FindScrollViewer(VisualTreeHelper.GetChild(parent, i));
                    if (scroll != null)
                        return scroll;
                }
                return null;
            }
        }
    }
}
