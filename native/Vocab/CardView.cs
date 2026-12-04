using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Vocab
{
    // Building blocks for showing a card: tags, examples, the full detail view and its PNG export.
    public static class CardView
    {
        private static readonly Brush LearningBrush = Retro.Solid(128, 96, 0);

        public static Brush StatusColor(string status)
        {
            switch (status)
            {
                case "known": return Brushes.DarkGreen;
                case "learning": return LearningBrush;
                default: return Brushes.Maroon;
            }
        }

        // Compact coloured labels shown on a card tile: level, status, register, sections and topics.
        public static WrapPanel Tags(Card card)
        {
            var row = new WrapPanel();
            Action<string, Brush> add = (label, background) =>
            {
                if (!string.IsNullOrWhiteSpace(label))
                    row.Children.Add(Badge(label, background, new Thickness(0, 0, 3, 2), new Thickness(3, 1, 3, 1)));
            };

            add(card.level, Retro.Navy);
            add(Defaults.Status(card.status), StatusColor(card.status));
            add(card.register, Brushes.Gray);
            foreach (string name in card.sections)
                add(name, Brushes.DimGray);
            foreach (string name in card.topics)
                add(name, Brushes.DimGray);
            return row;
        }

        public static StackPanel Examples(Card card)
        {
            var blocks = new List<UIElement>();

            if (!string.IsNullOrWhiteSpace(card.example))
            {
                var sentences = Regex.Split(card.example, "\\r\\n|\\r|\\n")
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .ToArray();
                for (int i = 0; i < sentences.Length; i++)
                {
                    var block = new StackPanel();
                    block.Children.Add(new TextBlock
                    {
                        Text = sentences[i],
                        TextWrapping = TextWrapping.Wrap,
                        FontStyle = FontStyles.Italic,
                        LineHeight = 18
                    });
                    // The stored translation belongs to the first example.
                    if (i == 0 && !string.IsNullOrEmpty(card.exampleTr))
                    {
                        block.Children.Add(new TextBlock
                        {
                            Text = card.exampleTr,
                            TextWrapping = TextWrapping.Wrap,
                            Foreground = Brushes.Black,
                            FontSize = 12,
                            Margin = new Thickness(0, 4, 0, 0)
                        });
                    }
                    blocks.Add(block);
                }
            }

            for (int i = 0; i < card.dialogs.Count; i++)
            {
                var block = new StackPanel();
                if (card.dialogs.Count > 1)
                {
                    block.Children.Add(new TextBlock
                    {
                        Text = "Dialogue " + (i + 1),
                        Foreground = Brushes.DimGray,
                        FontWeight = FontWeights.Bold,
                        FontSize = 10,
                        Margin = new Thickness(0, 0, 0, 3)
                    });
                }
                foreach (var line in card.dialogs[i].lines)
                    block.Children.Add(DialogueLine(line));
                blocks.Add(block);
            }

            var panel = new StackPanel { Margin = new Thickness(8) };
            for (int i = 0; i < blocks.Count; i++)
            {
                if (i > 0)
                    panel.Children.Add(new DottedDivider());
                panel.Children.Add(blocks[i]);
            }
            return panel;
        }

        private static UIElement DialogueLine(Line line)
        {
            var speaker = Retro.Text(line.speaker + ":", bold: true, color: line.speaker == "B" ? Brushes.Maroon : Retro.Navy);
            speaker.Width = 25;
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
            row.Children.Add(speaker);
            row.Children.Add(new TextBlock
            {
                Text = line.text ?? "",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.Black,
                LineHeight = 18
            });
            return row;
        }

        // Full card. With export the title bar is added and images are not clickable.
        public static FrameworkElement Content(Store store, Card card, bool export = false)
        {
            var page = new StackPanel { Background = Retro.Silver };
            if (export)
            {
                var title = Retro.Row(Retro.Icon("book"), Retro.Text("Card Details", bold: true, color: Brushes.White));
                title.Margin = new Thickness(4, 0, 0, 0);
                page.Children.Add(new Border { Height = 22, Background = Retro.Navy, Margin = new Thickness(2), Child = title });
            }

            var body = new StackPanel { Margin = new Thickness(18, export ? 10 : 14, 18, 18) };
            body.Children.Add(Retro.Text(card.english, bold: true, size: 20));
            if (!string.IsNullOrEmpty(card.russian))
            {
                body.Children.Add(new TextBlock
                {
                    Text = card.russian,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Brushes.Black,
                    FontSize = 14,
                    Margin = new Thickness(0, 7, 0, 7)
                });
            }

            var meta = new WrapPanel();
            Action<string, Brush> addMeta = (label, background) =>
            {
                if (!string.IsNullOrEmpty(label))
                    meta.Children.Add(Badge(label, background, new Thickness(0, 0, 4, 2), new Thickness(4, 2, 4, 2)));
            };
            addMeta(card.level, Retro.Navy);
            addMeta(Defaults.Status(card.status), StatusColor(card.status));
            addMeta(card.register, Brushes.DimGray);
            if (card.favorite)
                addMeta("Favorite", LearningBrush);
            body.Children.Add(meta);

            if (!string.IsNullOrWhiteSpace(card.explanation))
            {
                body.Children.Add(Retro.Heading("Explanation", "document"));
                body.Children.Add(Retro.White(card.explanation));
            }
            if (!string.IsNullOrWhiteSpace(card.grammar))
            {
                body.Children.Add(Retro.Heading("Grammar note", "grammar"));
                body.Children.Add(Retro.White(card.grammar, italic: true));
            }
            if (!string.IsNullOrWhiteSpace(card.example) || card.dialogs.Count > 0)
            {
                body.Children.Add(Retro.Heading("Examples", "book"));
                body.Children.Add(Retro.Frame(Examples(card), inset: true, background: Brushes.White));
            }
            if (!string.IsNullOrEmpty(card.synonyms) || !string.IsNullOrEmpty(card.antonyms))
                body.Children.Add(SynonymsAndAntonyms(card));

            if (card.sections.Count > 0 || card.topics.Count > 0)
            {
                body.Children.Add(Retro.Heading("Tags", "tag"));
                var tags = new WrapPanel { Name = "CardTags" };
                foreach (string name in card.sections.Concat(card.topics).Distinct())
                    tags.Children.Add(Badge(name, Brushes.DimGray, new Thickness(0, 0, 4, 3), new Thickness(4, 2, 4, 2)));
                body.Children.Add(tags);
            }

            // Not in the saved PNG: big pictures made the image several screens long.
            if (card.attachments.Count > 0 && !export)
            {
                body.Children.Add(Retro.Heading("Attached images", "attach"));
                foreach (var attachment in card.attachments)
                    body.Children.Add(Image(store, attachment, 520, interactive: !export));
            }

            page.Children.Add(body);
            return Retro.Frame(page);
        }

        private static UIElement SynonymsAndAntonyms(Card card)
        {
            var grid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());

            AddColumn(grid, 0, "Synonyms / Similar", card.synonyms);
            AddColumn(grid, 1, "Antonyms / Opposite", card.antonyms);
            return grid;
        }

        private static void AddColumn(Grid grid, int column, string heading, string text)
        {
            // A 5px gap between the two columns.
            double left = column == 0 ? 0 : 5;
            double right = column == 0 ? 5 : 0;

            var label = Retro.Text(heading, bold: true, size: 11);
            label.Margin = new Thickness(left, 0, right, 5);
            Grid.SetColumn(label, column);
            grid.Children.Add(label);

            var value = Retro.White(text ?? "");
            value.Margin = new Thickness(left, 0, right, 0);
            Grid.SetColumn(value, column);
            Grid.SetRow(value, 1);
            grid.Children.Add(value);
        }

        private static Border Badge(string text, Brush background, Thickness margin, Thickness padding)
        {
            return new Border
            {
                Background = background,
                Margin = margin,
                Child = new TextBlock { Text = text, FontSize = 10, Foreground = Brushes.White, Padding = padding }
            };
        }

        public static FrameworkElement Image(Store store, Attachment attachment, int maxWidth, bool interactive = true)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
            panel.Children.Add(Retro.Text(attachment.name, size: 11));

            string path = store.ImagePath(attachment.id);
            if (!File.Exists(path))
            {
                // The card keeps the entry; only the file is gone.
                panel.Children.Add(BoardView.MissingPicture("Image file is missing (images\\" + attachment.id + ")."));
                return panel;
            }

            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(path);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();

                var image = new Image
                {
                    Source = bitmap,
                    MaxWidth = maxWidth,
                    MaxHeight = 320,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                if (!interactive)
                {
                    panel.Children.Add(image);
                    return panel;
                }

                var open = new Button
                {
                    Name = "OpenAttachedImage",
                    Content = image,
                    ToolTip = "Open full-size image",
                    Cursor = Cursors.Hand,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(0),
                    Template = (ControlTemplate)Application.Current.Resources["FlatButton"]
                };
                open.Click += (s, e) =>
                {
                    e.Handled = true;
                    new ImageViewerWindow(attachment.name, bitmap) { Owner = Window.GetWindow(open) }.ShowDialog();
                };
                panel.Children.Add(open);
            }
            catch (Exception)
            {
                // Broken or unsupported file: show a note instead of the picture.
                panel.Children.Add(Retro.Text("Unable to display this image.", size: 11, color: Brushes.Gray));
            }
            return panel;
        }

        public static void Export(Store store, Card card)
        {
            var dialog = new SaveFileDialog
            {
                Filter = "PNG image (*.png)|*.png",
                FileName = SafeFileName(card.english ?? "card") + ".png"
            };
            if (dialog.ShowDialog() == true)
                Retro.SavePng(Content(store, card, export: true), dialog.FileName, 600, 2);
        }

        public static string SafeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return new string(name.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        }
    }
}
