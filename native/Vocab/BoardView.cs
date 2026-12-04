using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Vocab
{
    // Read-only content of a board block (editing canvas, PNG export). Practice mode uses BoardPractice.
    public static class BoardView
    {
        public static string KindName(string kind)
        {
            switch (kind)
            {
                case "choice": return "Multiple choice";
                case "cloze": return "Fill in the blanks";
                case "forms": return "Choose the right form";
                case "dialogue": return "Dialogue";
                case "words": return "Words";
                case "note": return "Note";
                case "image": return "Picture";
                case "table": return "Table";
                case "mindmap": return "Mind map";
                default: return "Text";
            }
        }

        public static string IconName(string kind)
        {
            switch (kind)
            {
                case "cloze":
                case "forms":
                case "choice": return "exercise";
                case "dialogue": return "dialog";
                case "words": return "book";
                case "note": return "edit";
                case "image": return "image";
                case "table": return "table";
                case "mindmap": return "opposites";
                default: return "document";
            }
        }

        public static bool HasAnswers(BoardBlock block)
        {
            return block.kind == "cloze" || block.kind == "forms" || block.kind == "choice";
        }

        // With answers, blanks are filled in and each question shows its answer (answer key).
        // actions: card-link suggestions for text and notes while editing (null elsewhere).
        public static FrameworkElement Body(BoardBlock block, bool answers = false, RichActions actions = null)
        {
            if (block.kind == "mindmap")
                return MapView(block);
            var panel = new StackPanel { Margin = new Thickness(10) };
            switch (block.kind)
            {
                case "words":
                    foreach (var word in block.words)
                        AddWord(panel, word, block.display);
                    break;
                case "dialogue":
                    for (int i = 0; i < block.lines.Count; i++)
                        panel.Children.Add(DialogueLine(block.lines[i], i < block.lineRuns.Count ? block.lineRuns[i] : null));
                    break;
                case "choice":
                    AddQuestions(panel, block, answers);
                    break;
                case "cloze":
                    panel.Children.Add(BoardRich.View(null, BoardExercises.Visible(block.text, answers)));
                    break;
                case "forms":
                    panel.Children.Add(BoardRich.View(null, BoardExercises.FormsVisible(block.text, answers)));
                    break;
                case "image":
                    AddPicture(panel, block);
                    break;
                case "table":
                    panel.Children.Add(TableView(block.table));
                    break;
                default:
                    panel.Children.Add(BoardRich.View(block.runs, block.text, 12, actions));
                    break;
            }
            return panel;
        }

        private static void AddWord(Panel panel, BoardWord word, string display)
        {
            var title = BoardRich.View(new List<BoardRun> { new BoardRun { text = word.word, bold = true } }, word.word);
            title.FontWeight = FontWeights.Bold;
            panel.Children.Add(title);
            if (display != "words" && !string.IsNullOrEmpty(word.translation))
                panel.Children.Add(BoardRich.View(null, word.translation));
            panel.Children.Add(new Border { Height = 6 });
        }

        public static readonly Brush NoteBackground = Retro.Solid(255, 255, 225);

        private static void AddPicture(Panel panel, BoardBlock block)
        {
            var bitmap = BoardImages.Load(block.image);
            if (bitmap == null)
            {
                panel.Children.Add(MissingPicture(string.IsNullOrEmpty(block.image) ? "No picture chosen yet." : "Picture file is missing: " + block.image));
            }
            else
            {
                // Shrinks to the block width but never enlarges small pictures.
                panel.Children.Add(new Image
                {
                    Source = bitmap,
                    Stretch = Stretch.Uniform,
                    StretchDirection = StretchDirection.DownOnly,
                    HorizontalAlignment = HorizontalAlignment.Left
                });
            }
            if (!string.IsNullOrWhiteSpace(block.text))
            {
                var caption = BoardRich.View(null, block.text, 11);
                caption.Margin = new Thickness(0, 6, 0, 0);
                panel.Children.Add(caption);
            }
        }

        // Shown instead of a picture whose file is gone: the block itself stays as it was.
        public static FrameworkElement MissingPicture(string text)
        {
            var row = Retro.Row(Retro.Icon("image", 32), new TextBlock
            {
                Text = text,
                Foreground = Brushes.DimGray,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                MaxWidth = 300
            });
            return new Border
            {
                Name = "MissingPicture",
                Child = row,
                Background = Retro.Solid(236, 236, 236),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                MinHeight = 70,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
        }

        // ---- table ----

        private static readonly Brush GridLine = Retro.Solid(128, 128, 128);
        private static readonly Brush HeaderFill = Retro.Solid(228, 228, 228);

        public static FrameworkElement TableView(BoardTable table)
        {
            var grid = new Grid { Name = "BoardTable" };
            if (table == null)
                return grid;
            foreach (double width in table.widths)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width, GridUnitType.Star) });
            for (int r = 0; r < table.rows.Count; r++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                bool header = table.header && r == 0;
                for (int c = 0; c < table.ColumnCount() && c < table.rows[r].Count; c++)
                {
                    var cell = table.rows[r][c];
                    var runs = BoardRich.Effective(cell.runs, cell.text);
                    if (header)
                        runs = runs.Select(x => { var copy = x.With(x.text); copy.bold = true; return copy; }).ToList();
                    var border = new Border
                    {
                        BorderBrush = GridLine,
                        BorderThickness = new Thickness(c == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1),
                        Background = header ? HeaderFill : Brushes.White,
                        Padding = new Thickness(5, 3, 5, 3),
                        Child = BoardRich.View(runs, BoardRich.Plain(runs))
                    };
                    Grid.SetRow(border, r);
                    Grid.SetColumn(border, c);
                    grid.Children.Add(border);
                }
            }
            return grid;
        }

        // ---- mind map ----

        // Light tints of the interface tones, so black text stays readable on every node.
        public static readonly string[] MapColors = { "", "#D6DEE5", "#D5DFD6", "#E6DDCB", "#E8D7D5", "#E3D9EA", "#F3E7B5" };
        private static readonly Brush MapLine = Retro.Solid(96, 96, 96);
        private static readonly Brush NodeLine = Retro.Solid(0x56, 0x61, 0x6B);

        public static Brush NodeFill(BoardNode node)
        {
            var color = PixelIcons.Parse(node.color, node.parent == "" ? Color.FromRgb(0xD6, 0xDE, 0xE5) : Color.FromRgb(0xF4, 0xF3, 0xEF));
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // A node box as it is drawn on the board and in the mind map editor.
        public static Border NodeBox(BoardNode node, Func<string, Card> findCard)
        {
            bool root = node.parent == "";
            var card = string.IsNullOrEmpty(node.card) || findCard == null ? null : findCard(node.card);
            var text = new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(node.text) ? "…" : node.text,
                FontSize = root ? 14 : 12,
                FontWeight = root ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                MaxWidth = 150,
                Foreground = card != null ? BoardRich.LinkColor : Brushes.Black
            };
            if (card != null)
                text.TextDecorations = TextDecorations.Underline;
            return new Border
            {
                Tag = node.id,
                Child = text,
                Background = NodeFill(node),
                BorderBrush = NodeLine,
                BorderThickness = new Thickness(root ? 2 : 1),
                Padding = new Thickness(root ? 10 : 7, root ? 6 : 4, root ? 10 : 7, root ? 6 : 4),
                ToolTip = card != null ? "Card: " + card.english : null
            };
        }

        // Lines from each node to its parent, then the nodes, on a canvas around the map's own coordinates.
        // The whole map is scaled to the block (a Viewbox), so resizing the block resizes the map.
        public static FrameworkElement MapView(BoardBlock block)
        {
            var nodes = block.nodes ?? new List<BoardNode>();
            var canvas = new Canvas();
            var boxes = new Dictionary<string, Border>();
            foreach (var node in nodes)
            {
                var box = NodeBox(node, BoardRich.FindCard);
                box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                boxes[node.id] = box;
                var card = string.IsNullOrEmpty(node.card) || BoardRich.FindCard == null ? null : BoardRich.FindCard(node.card);
                if (card != null && BoardRich.OpenCard != null)
                {
                    box.Cursor = Cursors.Hand;
                    box.MouseLeftButtonUp += (s, e) =>
                    {
                        e.Handled = true;
                        BoardRich.OpenCard(card);
                    };
                }
            }
            if (nodes.Count == 0)
                return new Border();

            double left = nodes.Min(n => n.x - boxes[n.id].DesiredSize.Width / 2) - 12;
            double top = nodes.Min(n => n.y - boxes[n.id].DesiredSize.Height / 2) - 12;
            double right = nodes.Max(n => n.x + boxes[n.id].DesiredSize.Width / 2) + 12;
            double bottom = nodes.Max(n => n.y + boxes[n.id].DesiredSize.Height / 2) + 12;
            canvas.Width = right - left;
            canvas.Height = bottom - top;

            var byId = nodes.ToDictionary(n => n.id);
            foreach (var node in nodes.Where(n => n.parent != "" && byId.ContainsKey(n.parent)))
            {
                var parent = byId[node.parent];
                canvas.Children.Add(new System.Windows.Shapes.Line
                {
                    X1 = parent.x - left, Y1 = parent.y - top,
                    X2 = node.x - left, Y2 = node.y - top,
                    Stroke = MapLine,
                    StrokeThickness = parent.parent == "" ? 2.5 : 1.5,
                    SnapsToDevicePixels = true
                });
            }
            foreach (var node in nodes)
            {
                var box = boxes[node.id];
                Canvas.SetLeft(box, node.x - left - box.DesiredSize.Width / 2);
                Canvas.SetTop(box, node.y - top - box.DesiredSize.Height / 2);
                canvas.Children.Add(box);
            }
            return new Viewbox
            {
                Name = "BoardMindMap",
                Child = canvas,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(8),
                VerticalAlignment = VerticalAlignment.Top
            };
        }

        public static UIElement DialogueLine(Line line, List<BoardRun> runs)
        {
            var speaker = Retro.Text(line.speaker + ":", bold: true, color: line.speaker == "B" ? Brushes.Maroon : Retro.Navy);
            speaker.Width = 24;
            speaker.VerticalAlignment = VerticalAlignment.Top;
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 4) };
            row.Children.Add(speaker);
            row.Children.Add(BoardRich.View(runs, line.text));
            return row;
        }

        private static void AddQuestions(Panel panel, BoardBlock block, bool answers)
        {
            var questions = BoardExercises.Questions(block).ToArray();
            for (int i = 0; i < questions.Length; i++)
            {
                var question = questions[i];
                // Questions are numbered only when there is more than one.
                var text = BoardRich.View(null, (questions.Length > 1 ? (i + 1) + ". " : "") + question.text);
                text.Margin = new Thickness(0, i == 0 ? 0 : 16, 0, 0);
                panel.Children.Add(text);

                for (int k = 0; k < question.options.Count; k++)
                {
                    var option = BoardRich.View(null, (char)('A' + k) + ". " + question.options[k]);
                    option.Margin = new Thickness(0, 5, 0, 0);
                    panel.Children.Add(option);
                }
                if (answers)
                {
                    var answer = BoardRich.View(null, "Answer: " + question.answer);
                    answer.FontWeight = FontWeights.Bold;
                    answer.Margin = new Thickness(0, 8, 0, 0);
                    panel.Children.Add(answer);
                }
            }
        }
    }
}
