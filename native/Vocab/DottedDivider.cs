using System.Windows;
using System.Windows.Media;

namespace Vocab
{
    public sealed class DottedDivider : FrameworkElement
    {
        private static readonly Pen DottedPen = CreatePen();

        public DottedDivider()
        {
            Height = 1;
            Margin = new Thickness(0, 5, 0, 5);
            SnapsToDevicePixels = true;
        }

        protected override void OnRender(DrawingContext drawing)
        {
            drawing.DrawLine(DottedPen, new Point(0, 0.5), new Point(ActualWidth, 0.5));
        }

        private static Pen CreatePen()
        {
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(192, 192, 192)), 1)
            {
                DashStyle = new DashStyle(new[] { 3.0, 3.0 }, 0)
            };
            pen.Freeze();
            return pen;
        }
    }
}
