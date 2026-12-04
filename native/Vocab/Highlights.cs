using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Vocab
{
    // Background highlights for board text. Five light colours that keep black text readable on screen,
    // in PNG and on a phone. The red one also gets a red underline (for mistakes), so it does not
    // depend on colour alone.
    public static class Highlights
    {
        public const int Count = 5;
        public const int Mistake = 4;

        // Plain colour names, for the tooltips of the highlight buttons. Colours have no fixed meaning.
        private static readonly string[] Names =
        {
            "Blue", "Green", "Violet", "Red (underlined)", "Yellow"
        };

        private static readonly Color[] Colors =
        {
            Color.FromRgb(190, 222, 255),  // blue
            Color.FromRgb(200, 238, 190),  // green
            Color.FromRgb(226, 212, 255),  // violet
            Color.FromRgb(255, 205, 205),  // red
            Color.FromRgb(255, 230, 128)   // amber (stays visible on the yellow note)
        };

        private static readonly Brush[] Fills = Colors.Select(c =>
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return (Brush)brush;
        }).ToArray();

        public static readonly Pen MistakeLine = MakeMistakeLine();

        public static string Name(int index)
        {
            return index >= 1 && index <= Count ? Names[index - 1] : "";
        }

        public static Brush Brush(int index)
        {
            return index >= 1 && index <= Count ? Fills[index - 1] : null;
        }

        public static Color ColorOf(int index)
        {
            return Colors[index - 1];
        }

        // Which highlight a background brush from the rich text editor stands for (0 = none).
        public static int IndexOf(Brush brush)
        {
            var solid = brush as SolidColorBrush;
            if (solid == null || solid.Color.A < 128)
                return 0;
            int best = 0;
            double bestDistance = 40;
            for (int i = 0; i < Count; i++)
            {
                var c = Colors[i];
                double distance = Math.Abs(c.R - solid.Color.R) + Math.Abs(c.G - solid.Color.G) + Math.Abs(c.B - solid.Color.B);
                if (distance < bestDistance)
                {
                    best = i + 1;
                    bestDistance = distance;
                }
            }
            return best;
        }

        public static TextDecorationCollection MistakeDecorations()
        {
            return new TextDecorationCollection { new TextDecoration(TextDecorationLocation.Underline, MistakeLine, 1, TextDecorationUnit.FontRecommended, TextDecorationUnit.Pixel) };
        }

        private static Pen MakeMistakeLine()
        {
            var pen = new Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(200, 0, 0)), 2);
            pen.Freeze();
            return pen;
        }
    }
}
