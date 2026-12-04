using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vocab
{
    // Chooses a pixel icon, its colour and (for blocks) its size. "No icon" brings back the default.
    public sealed class IconPickerWindow : RetroWindow
    {
        private readonly ContentControl preview = new ContentControl { Name = "IconPreview", Width = 56, Height = 56 };
        private readonly TextBlock previewName = Retro.Text("", size: 11);
        private readonly List<Button> iconButtons = new List<Button>();
        private readonly List<RadioButton> sizeButtons = new List<RadioButton>();

        public IconPickerWindow(string icon, string color, int size, bool sizes)
            : base("Icon", 640, Math.Min(640, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            IconName = PixelIcons.Exists(icon) ? icon : "";
            IconColor = PixelIcons.ValidColor(color) ? color : "";
            IconSize = PixelIcons.Sizes.Contains(size) ? size : 16;

            var list = new StackPanel();
            foreach (string category in PixelIcons.Categories)
            {
                list.Children.Add(Retro.Heading(PixelIcons.CategoryName(category)));
                var row = new WrapPanel();
                foreach (string name in PixelIcons.InCategory(category))
                {
                    string chosen = name;
                    var button = new Button
                    {
                        Name = "Icon_" + name,
                        Tag = name,
                        Content = PixelIcons.Image(name, "", 32),
                        Padding = new Thickness(4),
                        Margin = new Thickness(0, 0, 4, 4),
                        ToolTip = name
                    };
                    button.Click += delegate { Choose(chosen); };
                    iconButtons.Add(button);
                    row.Children.Add(button);
                }
                list.Children.Add(row);
            }

            var colors = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            colors.Children.Add(ColorButton("", "Icon's own colour"));
            foreach (string value in PixelIcons.Palette)
                colors.Children.Add(ColorButton(value, value));

            var side = new StackPanel { Width = 170, Margin = new Thickness(12, 0, 0, 0) };
            side.Children.Add(Retro.Text("Preview", bold: true));
            side.Children.Add(Retro.Frame(new Grid { Children = { preview }, Background = Brushes.White, Height = 64 }, inset: true, background: Brushes.White));
            side.Children.Add(previewName);
            side.Children.Add(Retro.Text("Colour", bold: true));
            side.Children.Add(colors);
            if (sizes)
            {
                side.Children.Add(Retro.Text("Size", bold: true));
                foreach (int value in PixelIcons.Sizes)
                {
                    int chosen = value;
                    var radio = new RadioButton { Name = "IconSize" + value, Content = value + " px", IsChecked = value == IconSize, Margin = new Thickness(0, 3, 0, 0) };
                    radio.Checked += delegate
                    {
                        IconSize = chosen;
                        UpdatePreview();
                    };
                    sizeButtons.Add(radio);
                    side.Children.Add(radio);
                }
            }
            var none = Retro.Button("No icon", "close", () =>
            {
                IconName = "";
                UpdatePreview();
            });
            none.Name = "NoIcon";
            none.Margin = new Thickness(0, 12, 0, 0);
            none.HorizontalAlignment = HorizontalAlignment.Left;
            side.Children.Add(none);

            var ok = Retro.Button("OK", "yes", () => DialogResult = true);
            ok.Name = "IconOK";
            var buttons = Retro.Row(ok, Retro.Button("Cancel", null, Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(buttons, Dock.Bottom);
            DockPanel.SetDock(side, Dock.Right);

            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(buttons);
            layout.Children.Add(side);
            layout.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Body = layout;
            UpdatePreview();
        }

        public string IconName { get; private set; }
        public string IconColor { get; private set; }
        public int IconSize { get; private set; }

        public void Choose(string name)
        {
            IconName = PixelIcons.Exists(name) ? name : "";
            UpdatePreview();
        }

        public void ChooseColor(string value)
        {
            IconColor = PixelIcons.ValidColor(value) ? value : "";
            UpdatePreview();
        }

        public void ChooseSize(int value)
        {
            var radio = sizeButtons.FirstOrDefault(r => r.Name == "IconSize" + value);
            if (radio != null)
                radio.IsChecked = true;
        }

        private Button ColorButton(string value, string tip)
        {
            var swatch = new Border
            {
                Width = 16,
                Height = 16,
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
                Background = value == "" ? (Brush)Brushes.White : new SolidColorBrush(PixelIcons.Parse(value, Colors.Black))
            };
            if (value == "")
                swatch.Child = new TextBlock { Text = "A", FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center };
            var button = new Button { Content = swatch, Padding = new Thickness(2), Margin = new Thickness(0, 0, 3, 3), ToolTip = tip };
            button.Click += delegate { ChooseColor(value); };
            return button;
        }

        private void UpdatePreview()
        {
            preview.Content = string.IsNullOrEmpty(IconName) ? null : PixelIcons.Image(IconName, IconColor, 48);
            previewName.Text = string.IsNullOrEmpty(IconName) ? "No icon (the block type's icon is shown)" : IconName + (IconColor == "" ? "" : ", " + IconColor) + ", " + IconSize + " px";
            foreach (var button in iconButtons)
                button.BorderBrush = (string)button.Tag == IconName ? Retro.Navy : Brushes.Gray;
        }
    }
}
