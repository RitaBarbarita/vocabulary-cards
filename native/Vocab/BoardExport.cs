using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Vocab
{
    // Board as a PNG: title bar, the blocks without editing controls, and a block count.
    public static class BoardExport
    {
        public static FrameworkElement Build(StudyBoard board, bool answers = false)
        {
            var canvas = BoardCanvas.Snapshot(board, answers);

            var icon = string.IsNullOrEmpty(board.icon) ? Retro.Icon("boards", 20) : PixelIcons.Image(board.icon, board.iconColor, 32);
            icon.Margin = new Thickness(7);
            icon.VerticalAlignment = VerticalAlignment.Top;
            var titleBar = new DockPanel { Margin = new Thickness(8, 7, 8, 0), Background = Retro.Navy };
            titleBar.Children.Add(icon);
            titleBar.Children.Add(new TextBlock
            {
                Text = board.title + (answers ? " — answers" : ""),
                FontFamily = new FontFamily("Tahoma"),
                Foreground = Brushes.White,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 5, 8, 6)
            });

            canvas.Margin = new Thickness(8, 12, 8, 12);
            var page = new StackPanel { Background = Retro.Silver };
            page.Children.Add(titleBar);
            page.Children.Add(canvas);
            page.Children.Add(new Border
            {
                Margin = new Thickness(8, 0, 8, 8),
                Child = Retro.Text("  " + board.blocks.Count + " blocks", size: 11),
                Padding = new Thickness(2, 3, 2, 3),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1, 1, 0, 0)
            });

            var frame = Retro.Frame(page, inset: false, background: Retro.Silver);
            frame.Width = Math.Ceiling(canvas.Width + 18);
            frame.UseLayoutRounding = true;
            TextElement.SetFontFamily(frame, new FontFamily("Arial"));
            TextElement.SetFontSize(frame, 12);
            frame.Measure(new Size(frame.Width, double.PositiveInfinity));
            frame.Arrange(new Rect(0, 0, frame.Width, frame.DesiredSize.Height));
            frame.UpdateLayout();
            return frame;
        }

        // Rendered at 2x for sharp text. Written to a temporary file first, so a failed export
        // never leaves a broken image in place of an existing one.
        public static void Png(StudyBoard board, string file, bool answers = false)
        {
            var image = Build(board, answers);
            image.Measure(new Size(image.Width, double.PositiveInfinity));
            double width = image.Width * 2;
            double height = Math.Ceiling(image.DesiredSize.Height) * 2;
            if (width > 32760 || height > 60000 || width * height > 100000000)
                throw new InvalidOperationException("This board is too large for one image. Reduce its empty space or divide it into smaller boards.");

            string temp = file + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                Retro.SavePng(image, temp, (int)image.Width, 2);
                if (File.Exists(file))
                    File.Replace(temp, file, null);
                else
                    File.Move(temp, file);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
        }
    }
}
