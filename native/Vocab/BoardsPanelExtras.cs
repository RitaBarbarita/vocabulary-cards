using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Vocab
{
    // Boards, part 2 (1.4): words linked to cards, highlights, icons, arrow styles, own pictures.
    public sealed partial class BoardsPanel
    {
        private Dictionary<string, Card> cardIndex;
        private int cardIndexRevision = -1;
        private int cardIndexCount = -1;

        private void InitTextFeatures()
        {
            BoardRich.FindCard = FindCard;
            BoardRich.OpenCard = card =>
            {
                var main = OwnerWindow as MainWindow;
                if (main != null)
                    main.Detail(card);
                else
                    new DetailWindow(vocabulary, card) { Owner = OwnerWindow }.ShowDialog();
                // The card may have been edited or deleted meanwhile.
                if (Draft != null)
                    RenderDraft();
            };
            AllowDrop = true;
            PreviewDragOver += OnPictureDragOver;
            Drop += OnPictureDrop;
        }

        public Card FindCard(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (cardIndex == null || cardIndexRevision != vocabulary.Revision || cardIndexCount != vocabulary.Data.cards.Count)
            {
                cardIndex = vocabulary.Data.cards.GroupBy(c => c.id).ToDictionary(g => g.Key, g => g.First());
                cardIndexRevision = vocabulary.Revision;
                cardIndexCount = vocabulary.Data.cards.Count;
            }
            Card card;
            return cardIndex.TryGetValue(id, out card) ? card : null;
        }

        // ---- card links in text and notes ----

        public RichActions TextActions(BoardBlock block)
        {
            return new RichActions { Unlink = run => UnlinkRun(block.id, run) };
        }

        // Asked right after a Text or Note has been edited: which of the words that look like cards
        // should be linked. Nothing is linked unless ticked; unticked ones are not offered again
        // for this block. "Skip" changes nothing (they are offered after the next edit).
        public BoardBlock OfferLinks(BoardBlock block)
        {
            if (block == null || (block.kind != "text" && block.kind != "note"))
                return block;
            var runs = BoardRich.Effective(block.runs, block.text);
            var found = CardLinks.Suggest(BoardRich.Plain(runs), runs, vocabulary.Data.cards, vocabulary.Revision, block.ignored);
            if (found.Count == 0)
                return block;
            var window = new LinkSuggestionsWindow(found, FindCard) { Owner = OwnerWindow };
            if (window.ShowDialog() != true)
                return block;
            return ApplySuggestions(block, window.Accepted, window.Declined);
        }

        public static BoardBlock ApplySuggestions(BoardBlock block, IEnumerable<CardSuggestion> accepted, IEnumerable<CardSuggestion> declined)
        {
            var changed = block.Copy();
            var runs = BoardRich.Effective(changed.runs, changed.text);
            string plain = BoardRich.Plain(runs);
            foreach (var s in accepted)
                runs = CardLinks.Link(runs, plain, s.Start, s.Length, s.CardId);
            changed.runs = runs;
            changed.text = BoardRich.Plain(runs);
            foreach (var s in declined)
            {
                if (!changed.ignored.Contains(s.IgnoreKey))
                    changed.ignored.Add(s.IgnoreKey);
            }
            return changed;
        }

        private void UnlinkRun(string blockId, BoardRun run)
        {
            var block = Draft == null || practice ? null : Draft.blocks.FirstOrDefault(b => b.id == blockId);
            if (block == null)
                return;
            int at = CardLinks.OffsetOf(block.runs, run);
            if (at < 0)
                return;
            Record();
            block.runs = CardLinks.Unlink(block.runs, block.text, at, (run.text ?? "").Length);
            block.text = BoardRich.Plain(block.runs);
            RenderDraft();
        }

        public void LinkWords(string blockId)
        {
            var block = Draft == null || practice ? null : Draft.blocks.FirstOrDefault(b => b.id == blockId);
            if (block == null)
                return;
            var window = new LinkWordsWindow(vocabulary, block) { Owner = OwnerWindow };
            if (window.ShowDialog() == true)
                ReplaceBlock(blockId, window.Result);
        }

        // ---- list width ----

        public ColumnDefinition ListColumn { get; private set; }

        // Kept with the other settings in vocabulary.json; a failed save only loses the width.
        public void RememberListWidth()
        {
            double width = Math.Round(ListColumn.ActualWidth);
            if (width < MinListWidth || width > MaxListWidth || width == vocabulary.Data.settings.boardListWidth)
                return;
            vocabulary.Data.settings.boardListWidth = width;
            try
            {
                vocabulary.Save();
            }
            catch (Exception ex)
            {
                status.Text = "The list width could not be remembered: " + ex.Message;
            }
        }

        // ---- icons ----

        public void ChooseBlockIcon(string id)
        {
            var block = Draft == null || practice ? null : Draft.blocks.FirstOrDefault(b => b.id == id);
            if (block == null)
                return;
            var picker = new IconPickerWindow(block.icon, block.iconColor, block.iconSize, sizes: true) { Owner = OwnerWindow };
            if (picker.ShowDialog() != true)
                return;
            var changed = block.Copy();
            changed.icon = picker.IconName;
            changed.iconColor = picker.IconColor;
            changed.iconSize = picker.IconSize;
            ReplaceBlock(id, changed);
        }

        public void ChooseBoardIcon()
        {
            if (Draft == null || practice)
                return;
            var picker = new IconPickerWindow(Draft.icon, Draft.iconColor, 16, sizes: false) { Owner = OwnerWindow };
            if (picker.ShowDialog() != true)
                return;
            Record();
            Draft.icon = picker.IconName;
            Draft.iconColor = picker.IconColor;
            RefreshList();
            RenderDraft();
        }

        // ---- arrow styles ----

        // The soft tones of the interface (the same as the pixel icons).
        private static readonly string[] ArrowColorNames = { "Dark grey (default)", "Slate", "Steel blue", "Sage", "Sand", "Dusty rose", "Lilac" };
        public static readonly string[] ArrowColors = { null, "#56616B", "#6F8496", "#6F8A74", "#A08C6A", "#A1716E", "#9A82AE" };

        // Line / Thickness / Colour submenus; each choice shows what it looks like, the current one is ticked.
        public void AddArrowStyleItems(ContextMenu menu, string id)
        {
            var link = Draft == null ? null : Draft.links.FirstOrDefault(l => l.id == id);
            if (link == null)
                return;
            var current = PixelIcons.Parse(link.color, Color.FromRgb(64, 64, 64));

            var style = new MenuItem { Header = "Line", Name = "ArrowLine" };
            foreach (var option in new[] { Tuple.Create("solid", "Solid"), Tuple.Create("dash", "Dashed"), Tuple.Create("dot", "Dotted") })
            {
                string value = option.Item1;
                style.Items.Add(Check(Sample(option.Item2, value, link.LineWidth(), current), link.LineStyle() == value,
                    () => SetArrow(id, l => l.style = value == "solid" ? null : value)));
            }
            menu.Items.Add(style);

            var thickness = new MenuItem { Header = "Thickness", Name = "ArrowThickness" };
            foreach (double width in BoardLink.Thicknesses)
            {
                double value = width;
                thickness.Items.Add(Check(Sample(width + " px", link.LineStyle(), width, current), link.LineWidth() == value,
                    () => SetArrow(id, l => l.thickness = value == BoardLink.DefaultThickness ? 0 : value)));
            }
            menu.Items.Add(thickness);

            var color = new MenuItem { Header = "Colour", Name = "ArrowColour" };
            for (int i = 0; i < ArrowColors.Length; i++)
            {
                string value = ArrowColors[i];
                var swatch = new Border
                {
                    Width = 14,
                    Height = 14,
                    Margin = new Thickness(0, 0, 8, 0),
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1),
                    Background = new SolidColorBrush(PixelIcons.Parse(value, Color.FromRgb(64, 64, 64)))
                };
                var header = new StackPanel { Orientation = Orientation.Horizontal };
                header.Children.Add(swatch);
                header.Children.Add(new TextBlock { Text = ArrowColorNames[i], VerticalAlignment = VerticalAlignment.Center });
                color.Items.Add(Check(header, link.color == value, () => SetArrow(id, l => l.color = value)));
            }
            menu.Items.Add(color);
        }

        // A short piece of line drawn the way the arrow would be, with its name.
        private static UIElement Sample(string name, string style, double width, Color color)
        {
            var line = new System.Windows.Shapes.Line
            {
                X1 = 0,
                X2 = 44,
                Y1 = 7,
                Y2 = 7,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = width,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
            // The same dashes as the arrows on the board (BoardArrows).
            if (style == "dash")
                line.StrokeDashArray = new DoubleCollection { 3, 2 };
            else if (style == "dot")
            {
                line.StrokeDashArray = new DoubleCollection { 0, 2 };
                line.StrokeDashCap = PenLineCap.Round;
            }
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(new Border { Width = 46, Height = 14, Child = line, Margin = new Thickness(0, 0, 8, 0) });
            header.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
            return header;
        }

        private static MenuItem Check(object header, bool isChecked, Action action)
        {
            var item = new MenuItem { Header = header, IsCheckable = false, IsChecked = isChecked };
            item.Click += delegate { action(); };
            return item;
        }

        public void SetArrow(string id, Action<BoardLink> change)
        {
            var link = Draft == null || practice ? null : Draft.links.FirstOrDefault(l => l.id == id);
            if (link == null)
                return;
            Record();
            change(link);
            link.Normalize();
            SelectedLink = id;
            RenderDraft();
        }

        // ---- own pictures ----

        // A picture file dropped on the board: onto a Picture block it replaces that picture,
        // anywhere else it becomes a new Picture block.
        private void OnPictureDragOver(object sender, DragEventArgs e)
        {
            if (Draft != null && !practice && ImageIntake.HasPicture(e.Data))
            {
                e.Effects = DragDropEffects.Copy;
                e.Handled = true;
            }
        }

        private void OnPictureDrop(object sender, DragEventArgs e)
        {
            if (Draft == null || practice || !ImageIntake.HasPicture(e.Data))
                return;
            e.Handled = true;
            try
            {
                string name = ImageIntake.SaveToBoard(e.Data);
                if (name == null)
                    return;
                var target = TileUnder(e.OriginalSource as DependencyObject);
                if (target != null && target.kind == "image")
                {
                    var changed = target.Copy();
                    changed.image = name;
                    ReplaceBlock(target.id, changed);
                }
                else
                {
                    AddPictureBlock(name, Canvas == null ? (Point?)null : e.GetPosition(Canvas));
                }
            }
            catch (Exception ex)
            {
                Retro.Message(ex.Message);
            }
        }

        // Ctrl+V on the board with a picture in the clipboard: a new Picture block (or the selected one gets it).
        public bool PastePicture()
        {
            if (Draft == null || practice || !ImageIntake.ClipboardHasPicture())
                return false;
            string name = ImageIntake.SaveToBoard(Clipboard.GetDataObject());
            if (name == null)
                return false;
            var selected = SelectedBlock == null ? null : Draft.blocks.FirstOrDefault(b => b.id == SelectedBlock);
            if (selected != null && selected.kind == "image")
            {
                var changed = selected.Copy();
                changed.image = name;
                ReplaceBlock(selected.id, changed);
            }
            else
            {
                AddPictureBlock(name, null);
            }
            return true;
        }

        public void ReplacePicture(string id, bool fromClipboard)
        {
            var block = Draft == null || practice ? null : Draft.blocks.FirstOrDefault(b => b.id == id);
            if (block == null)
                return;
            string name;
            if (fromClipboard)
            {
                name = ImageIntake.ClipboardHasPicture() ? ImageIntake.SaveToBoard(Clipboard.GetDataObject()) : null;
            }
            else
            {
                var dialog = new OpenFileDialog { Filter = ImageIntake.FileFilter };
                name = dialog.ShowDialog(OwnerWindow) == true ? ImageIntake.SaveFileToBoard(dialog.FileName) : null;
            }
            if (name == null)
                return;
            var changed = block.Copy();
            changed.image = name;
            ReplaceBlock(id, changed);
        }

        // Add → Picture...: straight to the file dialog, the block appears with the chosen picture.
        public void AddPictureFromFile()
        {
            if (Draft == null || practice)
                return;
            var dialog = new OpenFileDialog { Filter = ImageIntake.FileFilter };
            if (dialog.ShowDialog(OwnerWindow) != true)
                return;
            string name;
            try
            {
                name = ImageIntake.SaveFileToBoard(dialog.FileName);
            }
            catch (Exception ex)
            {
                Retro.Message("The picture could not be added: " + ex.Message);
                return;
            }
            if (name != null)
                AddPictureBlock(name, null);
        }

        // Add → Picture from a card...: one of the pictures of the cards on this board.
        public void AddCardPicture()
        {
            if (Draft == null || practice)
                return;
            var window = new CardPictureWindow(CardPicture.OnBoard(vocabulary, Draft)) { Owner = OwnerWindow };
            if (window.ShowDialog() != true || window.Chosen == null)
                return;
            AddPictureBlock(BoardImages.Import(window.Chosen.Path), null, window.Chosen.Card.english);
        }

        public void AddPictureBlock(string imageName, Point? at, string title = null)
        {
            var block = new BoardBlock { kind = "image", title = string.IsNullOrWhiteSpace(title) ? BoardView.KindName("image") : title, image = imageName };
            AppendBlock(block);
            if (at.HasValue)
            {
                var placed = Draft.blocks.First(b => b.id == block.id);
                placed.x = Math.Max(0, Math.Round(at.Value.X));
                placed.y = Math.Max(0, Math.Round(at.Value.Y));
                RenderDraft();
            }
        }

        private BoardBlock TileUnder(DependencyObject element)
        {
            while (element != null && !(element is BoardTile))
                element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            var tile = element as BoardTile;
            return tile == null || Draft == null ? null : Draft.blocks.FirstOrDefault(b => b.id == tile.Block.id);
        }
    }
}
