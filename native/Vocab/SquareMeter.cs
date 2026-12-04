using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Vocab
{
    // Windows 95 style progress bar made of blocks. With no percentage it shows a moving marquee.
    public class SquareMeter : FrameworkElement
    {
        private const int BlockStep = 18;
        private static readonly Pen Outline = CreateOutline();

        public int Value;
        public bool Active;

        private int frame;
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(130) };

        public SquareMeter()
        {
            Height = 27;
            timer.Tick += delegate
            {
                frame++;
                if (Active)
                    InvalidateVisual();
            };
            Loaded += delegate { timer.Start(); };
            Unloaded += delegate { timer.Stop(); };
        }

        public void Set(int percent, bool active)
        {
            Value = Math.Max(0, Math.Min(100, percent));
            Active = active;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawing)
        {
            base.OnRender(drawing);
            int blocks = Math.Max(1, (int)(ActualWidth - 8) / BlockStep);
            drawing.DrawRectangle(Retro.Silver, Outline, new Rect(1, 1, Math.Max(0, ActualWidth - 2), 25));

            int filled = (int)Math.Ceiling(blocks * Value / 100.0);
            for (int i = 0; i < blocks; i++)
            {
                bool lit = Value > 0
                    ? i < filled
                    : Active && (i - frame % blocks + blocks) % blocks < 3;
                drawing.DrawRectangle(lit ? Retro.Navy : Retro.Silver, null, new Rect(4 + i * BlockStep, 5, 14, 17));
            }
        }

        private static Pen CreateOutline()
        {
            var pen = new Pen(Brushes.Gray, 1);
            pen.Freeze();
            return pen;
        }
    }
}
