using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Vocab
{
    // All arrows of a board, drawn under the blocks: a line with a filled head that fits its thickness.
    // By default a dark grey solid 2 px line; each arrow can be dashed or dotted, thicker or coloured.
    // An arrow runs from the edge of one block to the edge of the other, along the line between their centres.
    // The selected arrow gets a soft navy halo, so its own colour stays visible.
    public sealed class BoardArrows : FrameworkElement
    {
        private const double Gap = 3;           // space between the arrow head and the block
        private const double HitDistance = 6;   // how close a click must be to pick an arrow

        private static readonly Color Ink = Color.FromRgb(64, 64, 64);
        private static readonly Brush Halo = Frozen(new SolidColorBrush(Color.FromArgb(80, 0, 0, 128)));

        private readonly StudyBoard board;
        private readonly Func<string, Rect?> blockArea;

        public BoardArrows(StudyBoard source, Func<string, Rect?> area)
        {
            board = source;
            blockArea = area;
            SnapsToDevicePixels = true;
        }

        public string SelectedLink { get; set; }

        public event Action<BoardLink, MouseButtonEventArgs> LinkClicked;

        protected override void OnRender(DrawingContext drawing)
        {
            foreach (var link in board.links)
            {
                Point start, end;
                if (!Ends(link, out start, out end))
                    continue;
                double width = link.LineWidth();
                var brush = Frozen(new SolidColorBrush(PixelIcons.Parse(link.color, Ink)));
                Vector direction = end - start;
                direction.Normalize();
                Point lineEnd = end - direction * (HeadLength(width) - 1);
                if (link.id == SelectedLink)
                    drawing.DrawLine(Frozen(new Pen(Halo, width + 7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }), start, end);
                drawing.DrawLine(PenFor(link, brush), start, lineEnd);
                drawing.DrawGeometry(brush, null, Head(end, direction, width));
            }
        }

        public static double HeadLength(double thickness)
        {
            return 7 + 2 * thickness;
        }

        public static Pen PenFor(BoardLink link, Brush brush)
        {
            var pen = new Pen(brush, link.LineWidth()) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
            if (link.LineStyle() == "dash")
                pen.DashStyle = new DashStyle(new double[] { 3, 2 }, 0);
            else if (link.LineStyle() == "dot")
            {
                // Round dots: zero-length dashes with round caps, one gap of two widths between them.
                pen.DashStyle = new DashStyle(new double[] { 0, 2 }, 0);
                pen.DashCap = PenLineCap.Round;
            }
            pen.Freeze();
            return pen;
        }

        private static Geometry Head(Point tip, Vector direction, double thickness)
        {
            double length = HeadLength(thickness), halfWidth = 3 + thickness;
            var normal = new Vector(-direction.Y, direction.X);
            Point back = tip - direction * length;
            var figure = new PathFigure { StartPoint = tip, IsClosed = true, IsFilled = true };
            figure.Segments.Add(new LineSegment(back + normal * halfWidth, true));
            figure.Segments.Add(new LineSegment(back - normal * halfWidth, true));
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            geometry.Freeze();
            return geometry;
        }

        // Start on the edge of the first block, end just before the edge of the second.
        // No arrow while the blocks overlap: there is nothing to point across.
        public bool Ends(BoardLink link, out Point start, out Point end)
        {
            start = end = new Point();
            var from = blockArea(link.from);
            var to = blockArea(link.to);
            if (from == null || to == null || from.Value.IntersectsWith(to.Value))
                return false;

            Point a = Center(from.Value), b = Center(to.Value);
            Vector direction = b - a;
            if (direction.Length < 1)
                return false;
            direction.Normalize();
            start = a + direction * ToEdge(from.Value, direction);
            end = b - direction * (ToEdge(to.Value, direction) + Gap);
            return (end - start).Length > HeadLength(link.LineWidth());
        }

        private static Point Center(Rect area)
        {
            return new Point(area.X + area.Width / 2, area.Y + area.Height / 2);
        }

        // Distance from the centre of a rectangle to its border along a direction.
        private static double ToEdge(Rect area, Vector direction)
        {
            double x = Math.Abs(direction.X) < 1e-9 ? double.MaxValue : area.Width / 2 / Math.Abs(direction.X);
            double y = Math.Abs(direction.Y) < 1e-9 ? double.MaxValue : area.Height / 2 / Math.Abs(direction.Y);
            return Math.Min(x, y);
        }

        public BoardLink LinkAt(Point point)
        {
            BoardLink best = null;
            double bestDistance = HitDistance;
            foreach (var link in board.links)
            {
                Point start, end;
                if (!Ends(link, out start, out end))
                    continue;
                double distance = DistanceToSegment(point, start, end);
                if (distance <= bestDistance)
                {
                    best = link;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static double DistanceToSegment(Point p, Point a, Point b)
        {
            Vector ab = b - a;
            double t = Math.Max(0, Math.Min(1, ((p - a) * ab) / ab.LengthSquared));
            return (p - (a + ab * t)).Length;
        }

        // Only the arrows themselves take clicks; everywhere else the layer is transparent to the mouse.
        protected override HitTestResult HitTestCore(PointHitTestParameters hit)
        {
            return LinkAt(hit.HitPoint) != null ? new PointHitTestResult(this, hit.HitPoint) : null;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Clicked(e);
        }

        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            Clicked(e);
        }

        private void Clicked(MouseButtonEventArgs e)
        {
            var link = LinkAt(e.GetPosition(this));
            if (link != null && LinkClicked != null)
            {
                LinkClicked(link, e);
                // The right button stays unhandled: the canvas opens the arrow's menu on release.
                if (e.ChangedButton == MouseButton.Left)
                    e.Handled = true;
            }
        }

        private static T Frozen<T>(T freezable) where T : Freezable
        {
            freezable.Freeze();
            return freezable;
        }
    }
}
