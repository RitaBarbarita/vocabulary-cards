using System;
using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    public sealed class DetailWindow : RetroWindow
    {
        public event Action EditRequested;

        public DetailWindow(Store store, Card card)
            : base(card.english, 650, Math.Min(780, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            var buttons = Retro.Row(
                Retro.Button("Edit", "edit", () =>
                {
                    if (EditRequested != null)
                        EditRequested();
                }),
                Retro.Button("Save as PNG", "image", () => CardView.Export(store, card)),
                Retro.Button("Close", null, Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(8);
            DockPanel.SetDock(buttons, Dock.Bottom);

            var layout = new DockPanel();
            layout.Children.Add(buttons);
            layout.Children.Add(new ScrollViewer
            {
                Content = CardView.Content(store, card),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            });
            Body = layout;
        }
    }
}
