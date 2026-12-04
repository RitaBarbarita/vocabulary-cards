using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    // "Save your board before leaving?" Decision is "save", "discard" or "cancel".
    public sealed class BoardLeaveWindow : RetroWindow
    {
        public string Decision = "cancel";

        public BoardLeaveWindow()
            : base("Unsaved board", 440, 170)
        {
            var buttons = Retro.Row(
                Retro.Button("Save", "save", () => Decide("save")),
                Retro.Button("Discard changes", null, () => Decide("discard")),
                Retro.Button("Cancel", null, Close));
            buttons.Margin = new Thickness(0, 24, 0, 0);

            var layout = new StackPanel { Margin = new Thickness(14) };
            layout.Children.Add(Retro.Text("Save your board before leaving?", bold: true, size: 14));
            layout.Children.Add(buttons);
            Body = layout;
        }

        private void Decide(string decision)
        {
            Decision = decision;
            Close();
        }
    }
}
