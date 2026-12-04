using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace Vocab
{
    // Wrap panel that centres every row, so the card grid stays balanced at any window width.
    public sealed class CenteredCardsPanel : Panel
    {
        private const double TileSlot = 342;

        protected override Size MeasureOverride(Size available)
        {
            double width = available.Width;
            if (double.IsInfinity(width))
                width = TileSlot * Math.Max(1, Children.Count);

            double rowWidth = 0, rowHeight = 0, total = 0;
            foreach (UIElement child in Children)
            {
                child.Measure(new Size(width, double.PositiveInfinity));
                Size size = child.DesiredSize;
                if (rowWidth > 0 && rowWidth + size.Width > width + 0.1)
                {
                    total += rowHeight;
                    rowWidth = 0;
                    rowHeight = 0;
                }
                rowWidth += size.Width;
                rowHeight = Math.Max(rowHeight, size.Height);
            }
            return new Size(width, total + rowHeight);
        }

        protected override Size ArrangeOverride(Size area)
        {
            var row = new List<UIElement>();
            double rowWidth = 0, rowHeight = 0, y = 0;

            foreach (UIElement child in Children)
            {
                if (row.Count > 0 && rowWidth + child.DesiredSize.Width > area.Width + 0.1)
                {
                    ArrangeRow(row, rowWidth, rowHeight, y, area.Width);
                    y += rowHeight;
                    row.Clear();
                    rowWidth = 0;
                    rowHeight = 0;
                }
                row.Add(child);
                rowWidth += child.DesiredSize.Width;
                rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            }
            if (row.Count > 0)
                ArrangeRow(row, rowWidth, rowHeight, y, area.Width);
            return area;
        }

        private static void ArrangeRow(List<UIElement> row, double rowWidth, double rowHeight, double y, double areaWidth)
        {
            double x = Math.Max(0, (areaWidth - rowWidth) / 2);
            foreach (var item in row)
            {
                item.Arrange(new Rect(x, y, item.DesiredSize.Width, rowHeight));
                x += item.DesiredSize.Width;
            }
        }
    }
}
