using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vocab
{
    // A picture of one of the cards whose words are on a board (Words blocks).
    public sealed class CardPicture
    {
        private BitmapImage thumbnail;
        private bool loaded;

        public CardPicture(Card card, Attachment attachment, string path)
        {
            Card = card;
            Path = path;
            Label = card.english + "  ·  " + attachment.name;
        }

        public Card Card { get; private set; }
        public string Path { get; private set; }
        public string Label { get; private set; }

        public BitmapImage Thumbnail
        {
            get
            {
                if (!loaded)
                {
                    thumbnail = BoardImages.Thumbnail(Path, 144);
                    loaded = true;
                }
                return thumbnail;
            }
        }

        public static List<CardPicture> OnBoard(Store store, StudyBoard board)
        {
            var wordIds = new HashSet<string>(board.blocks
                .Where(b => b.kind == "words")
                .SelectMany(b => b.words)
                .Where(w => w.sourceId != null)
                .Select(w => w.sourceId));
            return store.Data.cards
                .Where(card => wordIds.Contains(card.id))
                .SelectMany(card => card.attachments.Select(a => new CardPicture(card, a, SafePath(store, a.id))))
                .Where(p => p.Path != null && File.Exists(p.Path))
                .ToList();
        }

        private static string SafePath(Store store, string id)
        {
            try
            {
                return store.ImagePath(id);
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }
    }

    // Edit dialog of a Picture block: the picture, "Change picture...", title and caption. That's all.
    // A new picture (file, Ctrl+V or dropped here) is reduced to 512 px; it is copied into the
    // board images folder only when OK is pressed. The original file is never changed.
    public sealed class BoardPictureEditor : RetroWindow
    {
        private readonly BoardBlock original;
        private readonly List<CardPicture> cardPictures;
        private readonly Image preview = new Image { Name = "PicturePreview", Stretch = Stretch.Uniform, MaxHeight = 260 };
        private readonly TextBlock empty = Retro.Text("No picture yet.\nPress Add picture, paste one with Ctrl+V or drop a file here.", size: 12, color: Brushes.Gray);
        private readonly Button choose;
        public readonly TextBox TitleField = new TextBox { Name = "BoardPictureTitle", Margin = new Thickness(0, 3, 0, 8) };
        public readonly TextBox Caption = new TextBox { Name = "BoardPictureCaption", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 44, Margin = new Thickness(0, 3, 0, 0) };
        private readonly TextBlock error = new TextBlock { Foreground = Brushes.Maroon, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        private string cardPath;

        public BoardPictureEditor(Store store, BoardBlock block, StudyBoard board)
            : base("Picture", 520, Math.Min(600, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            original = block;
            cardPictures = board == null ? new List<CardPicture>() : CardPicture.OnBoard(store, board);
            TitleField.Text = block.title;
            Caption.Text = block.text;

            empty.TextAlignment = TextAlignment.Center;
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.VerticalAlignment = VerticalAlignment.Center;
            var stage = new Grid { MinHeight = 180 };
            stage.Children.Add(empty);
            stage.Children.Add(preview);

            choose = Retro.Button("Add picture...", "image", ChooseFile);
            choose.Name = "ChoosePictureFile";
            var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 10) };
            actions.Children.Add(Spaced(choose));
            if (cardPictures.Count > 0)
            {
                var fromCard = Retro.Button("From a card...", "cards", ChooseCardPicture);
                fromCard.Name = "PictureFromCard";
                actions.Children.Add(Spaced(fromCard));
            }

            var form = new StackPanel();
            form.Children.Add(Retro.Text("Title"));
            form.Children.Add(TitleField);
            form.Children.Add(Retro.Frame(stage, inset: true, background: Brushes.White));
            form.Children.Add(actions);
            form.Children.Add(Retro.Text("Caption (optional)"));
            form.Children.Add(Caption);

            var ok = Retro.Button("OK", "yes", () => Apply());
            ok.Name = "UseBoardPicture";
            var buttons = Retro.Row(ok, Retro.Button("Cancel", null, Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(buttons, Dock.Right);
            var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
            footer.Children.Add(buttons);
            footer.Children.Add(error);
            DockPanel.SetDock(footer, Dock.Bottom);

            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(footer);
            layout.Children.Add(new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Body = layout;

            AllowDrop = true;
            PreviewDragOver += (s, e) =>
            {
                e.Effects = ImageIntake.HasPicture(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Drop += (s, e) =>
            {
                e.Handled = true;
                TryUse(() => ImageIntake.Read(e.Data));
            };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control
                    && !(e.OriginalSource is TextBox) && ImageIntake.ClipboardHasPicture())
                {
                    e.Handled = true;
                    TryUse(() => ImageIntake.Read(Clipboard.GetDataObject()));
                }
            };
            ShowPicture(BoardImages.Load(block.image));
        }

        public BoardBlock Result { get; private set; }

        // A new picture of the user's, already reduced (what the preview shows is what gets stored).
        public BitmapSource OwnPicture { get; private set; }

        private static UIElement Spaced(FrameworkElement element)
        {
            element.Margin = new Thickness(0, 0, 6, 4);
            return element;
        }

        private void ShowPicture(BitmapSource picture)
        {
            preview.Source = picture;
            empty.Visibility = picture == null ? Visibility.Visible : Visibility.Collapsed;
            string text = picture == null ? "Add picture..." : "Change picture...";
            var label = ((Panel)choose.Content).Children.OfType<TextBlock>().FirstOrDefault();
            if (label != null)
                label.Text = text;
            choose.ToolTip = text;
        }

        private void ChooseFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Filter = ImageIntake.FileFilter };
            if (dialog.ShowDialog(this) == true)
                TryUse(() => ImageIntake.ReadFile(dialog.FileName));
        }

        private void ChooseCardPicture()
        {
            var window = new CardPictureWindow(cardPictures) { Owner = this };
            if (window.ShowDialog() == true && window.Chosen != null)
                UseCardPicture(window.Chosen);
        }

        public void UseCardPicture(CardPicture picture)
        {
            OwnPicture = null;
            cardPath = picture.Path;
            error.Text = "";
            ShowPicture(BoardImages.Thumbnail(picture.Path, 512));
            if (TitleField.Text == BoardView.KindName("image") || TitleField.Text.Length == 0)
                TitleField.Text = picture.Card.english;
        }

        private void TryUse(Func<BitmapSource> read)
        {
            try
            {
                var picture = read();
                if (picture == null)
                {
                    error.Text = "That is not a picture this app can read.";
                    return;
                }
                UseOwnPicture(picture);
            }
            catch (Exception ex)
            {
                error.Text = "The picture could not be read: " + ex.Message;
            }
        }

        public void UseOwnPicture(BitmapSource picture)
        {
            OwnPicture = ImageIntake.Shrink(picture);
            cardPath = null;
            error.Text = "";
            ShowPicture(OwnPicture);
        }

        public bool Apply()
        {
            if (OwnPicture == null && cardPath == null && string.IsNullOrEmpty(original.image))
            {
                error.Text = "Add a picture first.";
                return false;
            }
            try
            {
                var block = original.Copy();
                block.title = string.IsNullOrWhiteSpace(TitleField.Text) ? BoardView.KindName("image") : TitleField.Text.Trim();
                block.text = Caption.Text.Trim();
                if (OwnPicture != null)
                    block.image = ImageIntake.SaveToBoard(OwnPicture);
                else if (cardPath != null)
                    block.image = BoardImages.Import(cardPath);
                Result = block;
                DialogResult = true;
                return true;
            }
            catch (Exception ex)
            {
                error.Text = "The picture could not be copied: " + ex.Message;
                return false;
            }
        }
    }

    // The pictures of the board's cards, with thumbnails. Double-click or OK picks one.
    public sealed class CardPictureWindow : RetroWindow
    {
        private readonly List<CardPicture> pictures;
        private readonly ListBox list = new ListBox { Name = "BoardPictureChoices", Background = Brushes.White };
        private readonly TextBox search = new TextBox { Margin = new Thickness(0, 0, 0, 6) };

        public CardPictureWindow(List<CardPicture> source)
            : base("Picture from a card", 520, Math.Min(560, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            pictures = source;
            var searchRow = new DockPanel();
            var icon = Retro.Icon("search");
            icon.Margin = new Thickness(0, 0, 6, 6);
            searchRow.Children.Add(icon);
            searchRow.Children.Add(search);
            DockPanel.SetDock(searchRow, Dock.Top);

            VirtualizingPanel.SetIsVirtualizing(list, true);
            VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(list, true);
            var row = new FrameworkElementFactory(typeof(DockPanel));
            row.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
            var image = new FrameworkElementFactory(typeof(Image));
            image.SetBinding(Image.SourceProperty, new Binding("Thumbnail"));
            image.SetValue(FrameworkElement.WidthProperty, 72.0);
            image.SetValue(FrameworkElement.HeightProperty, 50.0);
            image.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            image.SetValue(Image.StretchProperty, Stretch.Uniform);
            row.AppendChild(image);
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding("Label"));
            text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(text);
            list.ItemTemplate = new DataTemplate { VisualTree = row };
            list.MouseDoubleClick += delegate { Pick(); };

            var ok = Retro.Button("OK", "yes", Pick);
            var buttons = Retro.Row(ok, Retro.Button("Cancel", null, Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(buttons, Dock.Bottom);

            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(searchRow);
            layout.Children.Add(buttons);
            layout.Children.Add(Retro.Frame(list, inset: true, background: Brushes.White));
            Body = layout;
            search.TextChanged += delegate { Filter(); };
            Filter();
        }

        public CardPicture Chosen { get; private set; }

        private void Filter()
        {
            string query = search.Text.Trim();
            list.ItemsSource = pictures.Where(p => query.Length == 0 || p.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        }

        private void Pick()
        {
            Chosen = list.SelectedItem as CardPicture;
            if (Chosen != null)
                DialogResult = true;
        }
    }
}
