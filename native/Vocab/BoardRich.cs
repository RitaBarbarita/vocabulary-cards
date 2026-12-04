using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Vocab
{
    // What a text view on the canvas can do besides showing text (editing only): remove a card link.
    // Suggested links are not shown on the canvas; they are offered right after editing the text.
    public sealed class RichActions
    {
        public Action<BoardRun> Unlink;
    }

    // Formatted text for board blocks (bold / italic / underline / highlight / card link):
    // display, editing and conversion back to runs.
    public static class BoardRich
    {
        private const string LinkTag = "card:";
        public static readonly Brush LinkColor = Retro.Navy;

        // Set by the boards panel: looks a card up by id (null if it was deleted) and opens it.
        public static Func<string, Card> FindCard;
        public static Action<Card> OpenCard;

        // Missing lists, null runs and out-of-range values from older or damaged files.
        public static List<BoardRun> Clean(List<BoardRun> runs)
        {
            var result = (runs ?? new List<BoardRun>()).Where(r => r != null).ToList();
            foreach (var run in result)
            {
                run.text = run.text ?? "";
                if (run.highlight < 0 || run.highlight > Highlights.Count)
                    run.highlight = 0;
                if (string.IsNullOrWhiteSpace(run.card))
                    run.card = null;
            }
            return result;
        }

        // Joins neighbours that look the same and drops empty pieces.
        public static List<BoardRun> Merge(List<BoardRun> runs)
        {
            var result = new List<BoardRun>();
            foreach (var run in runs.Where(r => !string.IsNullOrEmpty(r.text)))
            {
                var last = result.LastOrDefault();
                if (last != null && last.SameFormat(run))
                    last.text += run.text;
                else
                    result.Add(run.With(run.text));
            }
            return result;
        }

        // The runs are trusted only if they spell exactly the plain text; otherwise the plain text is shown.
        public static List<BoardRun> Effective(List<BoardRun> runs, string fallback)
        {
            bool matches = runs != null && runs.All(r => r != null)
                && string.Concat(runs.Select(r => r.text)).TrimEnd('\r', '\n') == (fallback ?? "").TrimEnd('\r', '\n');
            return matches ? runs : new List<BoardRun> { new BoardRun { text = fallback ?? "" } };
        }

        private static Card LinkedCard(BoardRun part)
        {
            return string.IsNullOrEmpty(part.card) || FindCard == null ? null : FindCard(part.card);
        }

        public static Run Inline(BoardRun part)
        {
            var run = new Run(part.text ?? "")
            {
                FontWeight = part.bold ? FontWeights.Bold : FontWeights.Normal,
                FontStyle = part.italic ? FontStyles.Italic : FontStyles.Normal
            };
            var decorations = new TextDecorationCollection();
            if (part.underline)
                decorations.Add(TextDecorations.Underline);
            if (part.highlight > 0)
            {
                run.Background = Highlights.Brush(part.highlight);
                if (part.highlight == Highlights.Mistake)
                    decorations.Add(Highlights.MistakeDecorations());
            }
            // A link to a deleted card is just text.
            var card = LinkedCard(part);
            if (card != null)
            {
                run.Foreground = LinkColor;
                if (!part.underline)
                    decorations.Add(new TextDecoration(TextDecorationLocation.Underline, null, 0, TextDecorationUnit.FontRecommended, TextDecorationUnit.FontRecommended));
                run.ToolTip = "Card: " + card.english;
            }
            if (decorations.Count > 0)
                run.TextDecorations = decorations;
            return run;
        }

        public static TextBlock View(List<BoardRun> runs, string fallback, double size = 12, RichActions actions = null)
        {
            var text = new TextBlock
            {
                FontSize = size,
                Foreground = Brushes.Black,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = size * 1.5,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight
            };
            foreach (var part in Effective(runs, fallback))
                AddPart(text, part, part.text ?? "", actions);
            return text;
        }

        private static void AddPart(TextBlock owner, BoardRun part, string value, RichActions actions)
        {
            var run = Inline(part.With(value));
            var card = LinkedCard(part);
            if (card != null && OpenCard != null)
            {
                run.Cursor = Cursors.Hand;
                run.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true;
                    OpenCard(card);
                };
                if (actions != null && actions.Unlink != null)
                {
                    var menu = new ContextMenu();
                    menu.Items.Add(MenuItem("Open card “" + card.english + "”", () => OpenCard(card)));
                    menu.Items.Add(MenuItem("Remove link", () => actions.Unlink(part)));
                    run.ContextMenu = menu;
                }
            }
            owner.Inlines.Add(run);
        }

        private static MenuItem MenuItem(string header, Action action)
        {
            var item = new MenuItem { Header = new TextBlock { Text = header } };
            item.Click += delegate
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Retro.Message(ex.Message);
                }
            };
            return item;
        }

        // ---- editor ----

        // A run as it appears in the rich text editor: highlight as background, a card link as a span
        // carrying the card id (so the link survives editing the words around it).
        private static Inline EditorInline(BoardRun part)
        {
            var run = new Run(part.text ?? "")
            {
                FontWeight = part.bold ? FontWeights.Bold : FontWeights.Normal,
                FontStyle = part.italic ? FontStyles.Italic : FontStyles.Normal
            };
            if (part.underline)
                run.TextDecorations = TextDecorations.Underline;
            if (part.highlight > 0)
                run.Background = Highlights.Brush(part.highlight);
            if (string.IsNullOrEmpty(part.card))
                return run;
            var span = new Span(run) { Tag = LinkTag + part.card, Foreground = LinkColor };
            var card = LinkedCard(part);
            span.ToolTip = card == null ? "Linked card" : "Card: " + card.english;
            return span;
        }

        public static RichTextBox Editor(List<BoardRun> runs, string fallback)
        {
            var paragraph = new Paragraph { Margin = new Thickness(0), LineHeight = 21 };
            foreach (var run in Effective(runs, fallback))
                paragraph.Inlines.Add(EditorInline(run));

            var document = new FlowDocument(paragraph)
            {
                FontFamily = new FontFamily("Arial"),
                FontSize = 14,
                PagePadding = new Thickness(8),
                Background = Brushes.White
            };
            return new RichTextBox(document)
            {
                Background = Brushes.White,
                Foreground = Brushes.Black,
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1),
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MinHeight = 90,
                SelectionBrush = Retro.Navy
            };
        }

        // Reads the editor's document back into runs. Paragraphs become line breaks;
        // lists and tables (e.g. pasted from Word) are flattened to their text.
        public static List<BoardRun> Capture(RichTextBox box)
        {
            return Capture(box.Document);
        }

        public static List<BoardRun> Capture(FlowDocument document)
        {
            var runs = new List<BoardRun>();
            ReadBlocks(document.Blocks, runs);
            if (runs.Count > 0)
                runs[runs.Count - 1].text = runs[runs.Count - 1].text.TrimEnd('\r', '\n');
            return runs.Where(r => !string.IsNullOrEmpty(r.text)).ToList();
        }

        public static string Plain(List<BoardRun> runs)
        {
            return string.Concat(runs.Select(r => r.text));
        }

        private static void ReadBlocks(IEnumerable<Block> blocks, List<BoardRun> target)
        {
            foreach (var block in blocks)
            {
                var paragraph = block as Paragraph;
                var section = block as Section;
                var list = block as List;
                var table = block as Table;
                if (paragraph != null)
                {
                    ReadInlines(paragraph.Inlines, target);
                    Append(target, "\n", null);
                }
                else if (section != null)
                {
                    ReadBlocks(section.Blocks, target);
                }
                else if (list != null)
                {
                    foreach (var item in list.ListItems)
                        ReadBlocks(item.Blocks, target);
                }
                else if (table != null)
                {
                    foreach (var group in table.RowGroups)
                        foreach (var row in group.Rows)
                            foreach (var cell in row.Cells)
                                ReadBlocks(cell.Blocks, target);
                }
            }
        }

        private static void ReadInlines(InlineCollection inlines, List<BoardRun> target)
        {
            foreach (var inline in inlines)
            {
                var run = inline as Run;
                var span = inline as Span;
                if (run != null)
                    Append(target, run.Text, run);
                else if (span != null)
                    ReadInlines(span.Inlines, target);
                else if (inline is LineBreak)
                    Append(target, "\n", inline);
            }
        }

        private static bool IsLink(Inline inline)
        {
            var tag = inline.Tag as string;
            return tag != null && tag.StartsWith(LinkTag);
        }

        // Adds text with the formatting of source, merging with the previous run if it looks the same.
        private static void Append(List<BoardRun> target, string text, Inline source)
        {
            if (string.IsNullOrEmpty(text))
                return;

            bool bold = source != null && (FontWeight)source.GetValue(TextElement.FontWeightProperty) >= FontWeights.Bold;
            bool italic = source != null && (FontStyle)source.GetValue(TextElement.FontStyleProperty) == FontStyles.Italic;
            bool underline = false;
            int highlight = 0;
            bool backgroundFound = false;
            string card = null;
            // Underline and background are not inherited as property values, so the enclosing spans are checked too.
            // The innermost background set wins ("no highlight" inside a highlighted span is transparent).
            for (var inline = source; inline != null; inline = inline.Parent as Inline)
            {
                if (IsLink(inline))
                {
                    card = card ?? ((string)inline.Tag).Substring(LinkTag.Length);
                    continue;
                }
                var decorations = inline.GetValue(System.Windows.Documents.Inline.TextDecorationsProperty) as TextDecorationCollection;
                if (decorations != null && decorations.Any(d => d.Location == TextDecorationLocation.Underline))
                    underline = true;
                if (!backgroundFound && inline.ReadLocalValue(TextElement.BackgroundProperty) != DependencyProperty.UnsetValue)
                {
                    highlight = Highlights.IndexOf(inline.Background);
                    backgroundFound = true;
                }
            }

            var piece = new BoardRun { text = text, bold = bold, italic = italic, underline = underline, highlight = highlight, card = text == "\n" ? null : card };
            var last = target.LastOrDefault();
            if (last != null && last.SameFormat(piece))
                last.text += text;
            else
                target.Add(piece);
        }

        // Bold / italic / underline and highlight buttons for whichever editor has focus.
        public static FrameworkElement FormatBar(Func<RichTextBox> target)
        {
            var panel = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
            Action<string, string, RoutedUICommand> add = (icon, tip, command) =>
            {
                var button = Retro.Tiny(icon, tip, () =>
                {
                    var editor = target();
                    if (editor == null)
                        return;
                    editor.Focus();
                    if (command.CanExecute(null, editor))
                        command.Execute(null, editor);
                });
                button.Focusable = false;
                panel.Children.Add(button);
            };
            add("bold", "Bold (Ctrl+B)", EditingCommands.ToggleBold);
            add("italic", "Italic (Ctrl+I)", EditingCommands.ToggleItalic);
            add("underline", "Underline (Ctrl+U)", EditingCommands.ToggleUnderline);
            panel.Children.Add(new Border { Width = 10 });
            for (int i = 0; i <= Highlights.Count; i++)
                panel.Children.Add(HighlightButton(i, target));
            return panel;
        }

        // A small colour square; 0 removes the highlight.
        private static Button HighlightButton(int index, Func<RichTextBox> target)
        {
            var swatch = new Border
            {
                Width = 14,
                Height = 14,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Background = index == 0 ? (Brush)Brushes.White : Highlights.Brush(index)
            };
            if (index == 0)
                swatch.Child = new TextBlock { Text = "×", FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -3, 0, 0) };
            else if (index == Highlights.Mistake)
                swatch.Child = new Border { Height = 2, Background = Brushes.Firebrick, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(1, 0, 1, 1) };
            var button = new Button
            {
                Name = "Highlight" + index,
                Content = swatch,
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 2, 0),
                Focusable = false,
                ToolTip = index == 0 ? "No highlight" : "Highlight: " + Highlights.Name(index)
            };
            button.Click += delegate
            {
                var editor = target();
                if (editor == null)
                    return;
                editor.Focus();
                ApplyHighlight(editor.Selection, index);
            };
            return button;
        }

        public static void ApplyHighlight(TextRange range, int index)
        {
            if (range == null || range.IsEmpty)
                return;
            range.ApplyPropertyValue(TextElement.BackgroundProperty, index == 0 ? Brushes.Transparent : Highlights.Brush(index));
        }
    }
}
