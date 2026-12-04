using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Vocab
{
    public sealed class ImageViewerWindow : RetroWindow
    {
        private readonly Image image;
        private readonly ScrollViewer scroll;
        private readonly BitmapSource bitmap;
        private bool fit;

        public ImageViewerWindow(string title, BitmapSource source)
            : base(title, Math.Min(1000, SystemParameters.WorkArea.Width - 30), Math.Min(780, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            bitmap = source;
            image = new Image
            {
                Name = "FullSizeImage",
                Source = source,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top
            };
            scroll = new ScrollViewer
            {
                Content = image,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };

            var toolbar = Retro.Row(
                Retro.Button("Fit to window", null, () => SetFit(true)),
                Retro.Button("100%", null, () => SetFit(false)),
                Retro.Button("Close", null, Close));
            toolbar.Margin = new Thickness(6);
            DockPanel.SetDock(toolbar, Dock.Top);

            var layout = new DockPanel();
            layout.Children.Add(toolbar);
            layout.Children.Add(scroll);
            Body = layout;

            scroll.SizeChanged += delegate { ResizeImage(); };
            // Resizable windows do not close on Escape by default; a viewer should.
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    Close();
                }
            };
            SetFit(false);
        }

        public void SetFit(bool value)
        {
            fit = value;
            var bars = fit ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = bars;
            scroll.VerticalScrollBarVisibility = bars;
            ResizeImage();
        }

        // "Fit" only scales down; small pictures stay at 100%.
        private void ResizeImage()
        {
            double scale = 1;
            if (fit)
            {
                double byWidth = Math.Max(1, scroll.ActualWidth - 4) / bitmap.PixelWidth;
                double byHeight = Math.Max(1, scroll.ActualHeight - 4) / bitmap.PixelHeight;
                scale = Math.Min(1, Math.Min(byWidth, byHeight));
            }
            image.Width = bitmap.PixelWidth * scale;
            image.Height = bitmap.PixelHeight * scale;
        }
    }
}
