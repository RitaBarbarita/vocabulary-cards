using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace Vocab
{
    // Small factory for the Windows 95 look: bevelled frames, icon buttons, message boxes.
    public static class Retro
    {
        public static readonly Brush Silver = Solid(192, 192, 192);
        public static readonly Brush Navy = Solid(0, 0, 128);

        private static readonly Brush DarkEdge = Solid(64, 64, 64);
        private static readonly Brush ShadowEdge = Solid(128, 128, 128);
        private static readonly Dictionary<string, BitmapSource> images = new Dictionary<string, BitmapSource>();

        public static void Init()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml"))
                Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
        }

        // Icons are embedded as "Icons.<name>.png" and decoded once.
        public static BitmapSource Bitmap(string name)
        {
            BitmapSource cached;
            if (images.TryGetValue(name, out cached))
                return cached;

            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Icons." + name + ".png"))
            {
                if (stream == null)
                    return null;
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                images[name] = bitmap;
                return bitmap;
            }
        }

        public static Image Icon(string name, int size = 16)
        {
            var image = new Image
            {
                Source = Bitmap(name),
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 0, 4, 0)
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
            return image;
        }

        public static TextBlock Text(string value, bool bold = false, double size = 12, Brush color = null)
        {
            return new TextBlock
            {
                Text = value ?? "",
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                FontSize = size,
                Foreground = color ?? Brushes.Black,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        // Errors thrown by the action are shown in a message box instead of crashing the app.
        public static Button Button(string text, string icon, Action action)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            if (icon != null)
                content.Children.Add(Icon(icon));
            if (!string.IsNullOrEmpty(text))
                content.Children.Add(Text(text));

            var button = new Button
            {
                HorizontalContentAlignment = HorizontalAlignment.Center,
                ToolTip = text,
                Content = content
            };
            if (action != null)
            {
                button.Click += delegate
                {
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        Message(ex.Message);
                    }
                };
            }
            return button;
        }

        public static Button Tiny(string icon, string tip, Action action)
        {
            var button = Button("", icon, action);
            button.ToolTip = tip;
            button.Padding = new Thickness(3, 1, 0, 1);
            button.MinHeight = 22;
            return button;
        }

        // Minimize / maximize / close buttons of the custom title bar.
        public static Button Caption(string icon, string tip, Action action)
        {
            var image = Icon(icon);
            image.Margin = new Thickness(0);
            var button = Button("", null, action);
            button.Name = "Caption" + tip;
            button.Content = image;
            button.ToolTip = tip;
            button.Width = 20;
            button.Height = 18;
            button.MinHeight = 18;
            button.Padding = new Thickness(0);
            button.Margin = new Thickness(0, 3, 2, 3);
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            return button;
        }

        // Two nested borders give the raised (or, with inset, sunken) 3D edge.
        public static Border Frame(UIElement content, bool inset = false, Brush background = null)
        {
            var inner = new Border
            {
                BorderBrush = inset ? Brushes.White : DarkEdge,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Child = content
            };
            return new Border
            {
                BorderBrush = inset ? ShadowEdge : Brushes.White,
                BorderThickness = new Thickness(1, 1, 0, 0),
                Background = background ?? Silver,
                Child = inner,
                SnapsToDevicePixels = true
            };
        }

        public static StackPanel Row(params UIElement[] items)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var item in items)
                row.Children.Add(item);
            return row;
        }

        public static UIElement Heading(string label, string icon = null)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 5) };
            row.Children.Add(new Border { Width = 3, Height = 16, Background = Navy, Margin = new Thickness(0, 0, 8, 0) });
            if (icon != null)
                row.Children.Add(Icon(icon));
            row.Children.Add(Text(label, bold: true, color: Navy));
            return row;
        }

        // Read-only text on a white sunken panel.
        public static FrameworkElement White(string value, bool italic = false)
        {
            var text = new TextBlock
            {
                Text = value ?? "",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.Black,
                FontStyle = italic ? FontStyles.Italic : FontStyles.Normal,
                Margin = new Thickness(8),
                LineHeight = 18
            };
            return Frame(text, inset: true, background: Brushes.White);
        }

        public static string Prompt(string title, string value = "")
        {
            var window = new RetroWindow(title, 420, 160);
            var input = new TextBox { Text = value, Margin = new Thickness(10) };
            var buttons = Row(
                Button("OK", null, () => window.DialogResult = true),
                Button("Cancel", null, () => window.DialogResult = false));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(10);

            var layout = new StackPanel();
            layout.Children.Add(input);
            layout.Children.Add(buttons);
            window.Body = layout;
            input.Focus();
            return window.ShowDialog() == true ? input.Text : null;
        }

        public static void Message(string text)
        {
            var window = new RetroWindow(AppInfo.Name, 480, 210);
            var ok = Button("OK", null, window.Close);
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            ok.Margin = new Thickness(0, 16, 0, 0);

            var layout = new StackPanel { Margin = new Thickness(14) };
            layout.Children.Add(Text(text));
            layout.Children.Add(ok);
            window.Body = layout;
            window.ShowDialog();
        }

        public static bool Confirm(string text)
        {
            var window = new RetroWindow(AppInfo.Name, 450, 200);
            var buttons = Row(
                Button("Yes", null, () => window.DialogResult = true),
                Button("No", null, () => window.DialogResult = false));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 16, 0, 0);

            var layout = new StackPanel { Margin = new Thickness(14) };
            layout.Children.Add(Text(text));
            layout.Children.Add(buttons);
            window.Body = layout;
            return window.ShowDialog() == true;
        }

        // Renders an element that is not on screen into a PNG; scale 2 gives a sharper picture.
        public static void SavePng(FrameworkElement visual, string path, int width, int scale = 1)
        {
            visual.Measure(new Size(width, double.PositiveInfinity));
            visual.Arrange(new Rect(0, 0, width, visual.DesiredSize.Height));
            visual.UpdateLayout();

            int height = (int)Math.Ceiling(visual.ActualHeight);
            if (height <= 0 || height * scale > 60000)
                throw new InvalidOperationException("The card is too large to export.");

            var bitmap = new RenderTargetBitmap(width * scale, height * scale, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path))
                encoder.Save(stream);
        }

        // Shared, frozen brush: cheaper than a new brush per element and safe to reuse.
        public static Brush Solid(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
