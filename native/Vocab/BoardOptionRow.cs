using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    public sealed class BoardOptionRow
    {
        public readonly TextBox Text = new TextBox { Name = "BoardOptionText", MinWidth = 160 };

        public readonly RadioButton Correct = new RadioButton
        {
            ToolTip = "Correct answer",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
    }
}
