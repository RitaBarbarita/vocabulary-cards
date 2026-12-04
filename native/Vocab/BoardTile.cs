using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Vocab
{
    // A block on the canvas: title bar (drag to move), content, and resize handles around the edge.
    public sealed class BoardTile : Grid
    {
        public readonly BoardBlock Block;

        private readonly BoardCanvas canvas;
        private readonly BoardsPanel owner;
        private readonly Border header;
        private readonly TextBlock title;
        private readonly List<Thumb> handles = new List<Thumb>();
        private readonly Button close;
        private readonly bool practice;

        public BoardTile(BoardCanvas canvas, BoardsPanel panel, BoardBlock block, bool practiceMode, bool snapshot = false, bool answers = false)
        {
            this.canvas = canvas;
            owner = panel;
            Block = block;
            practice = practiceMode;
            Tag = block.id;
            Width = block.width;
            Height = block.height;
            Margin = new Thickness(0);
            SnapsToDevicePixels = true;

            // A large pixel icon makes the title bar taller.
            var headerGrid = new Grid { Height = HeaderHeight(block), Margin = new Thickness(2, 2, 2, 0) };
            header = new Border { Background = Retro.Silver, Child = headerGrid };
            DockPanel.SetDock(header, Dock.Top);

            var caption = new DockPanel { Margin = new Thickness(4, 0, 23, 0), IsHitTestVisible = false };
            var icon = string.IsNullOrEmpty(block.icon)
                ? Retro.Icon(BoardView.IconName(block.kind))
                : PixelIcons.Image(block.icon, block.iconColor, block.iconSize);
            icon.Margin = new Thickness(0, 0, 4, 0);
            DockPanel.SetDock(icon, Dock.Left);
            caption.Children.Add(icon);
            title = new TextBlock
            {
                Text = block.title,
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            caption.Children.Add(title);
            headerGrid.Children.Add(caption);

            close = Retro.Tiny("close", "Remove block", () => owner.RemoveBlock(block.id));
            close.Padding = new Thickness(0);
            close.Margin = new Thickness(0);
            close.Width = 20;
            close.Height = 18;
            close.MinHeight = 18;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            close.VerticalAlignment = VerticalAlignment.Center;
            close.Visibility = Visibility.Collapsed;

            bool editable = !practice && !snapshot;
            if (editable)
            {
                headerGrid.Children.Add(MoveThumb());
                headerGrid.Children.Add(close);
            }

            var background = block.kind == "note" ? BoardView.NoteBackground : Brushes.White;
            bool textBlock = block.kind == "text" || block.kind == "note";
            var content = practice ? BoardPractice.Build(block, false, panel == null ? null : (Action<List<Mistake>>)panel.AddMistakes)
                                   : BoardView.Body(block, answers, editable && textBlock ? panel.TextActions(block) : null);
            var layout = new DockPanel { LastChildFill = true };
            layout.Children.Add(header);
            layout.Children.Add(new ScrollViewer
            {
                Content = content,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Background = background
            });
            Children.Add(Retro.Frame(layout, inset: false, background: background));

            if (editable)
            {
                AddHandle("N", Cursors.SizeNS, HorizontalAlignment.Stretch, VerticalAlignment.Top, double.NaN, 5);
                AddHandle("S", Cursors.SizeNS, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, double.NaN, 5);
                AddHandle("E", Cursors.SizeWE, HorizontalAlignment.Right, VerticalAlignment.Stretch, 5, double.NaN);
                AddHandle("W", Cursors.SizeWE, HorizontalAlignment.Left, VerticalAlignment.Stretch, 5, double.NaN);
                AddHandle("NW", Cursors.SizeNWSE, HorizontalAlignment.Left, VerticalAlignment.Top, 7, 7);
                AddHandle("NE", Cursors.SizeNESW, HorizontalAlignment.Right, VerticalAlignment.Top, 7, 7);
                AddHandle("SW", Cursors.SizeNESW, HorizontalAlignment.Left, VerticalAlignment.Bottom, 7, 7);
                AddHandle("SE", Cursors.SizeNWSE, HorizontalAlignment.Right, VerticalAlignment.Bottom, 9, 9);

                PreviewMouseLeftButtonDown += (s, e) =>
                {
                    // While an arrow is being drawn, a click on a block finishes it.
                    if (owner.TryCompleteLink(block.id))
                    {
                        e.Handled = true;
                        return;
                    }
                    canvas.Select(block.id);
                    if (e.ClickCount == 2 && !InsideControl(e.OriginalSource as DependencyObject))
                    {
                        e.Handled = true;
                        owner.EditBlock(block.id);
                    }
                };
                PreviewMouseRightButtonDown += delegate { canvas.Select(block.id); };
                ContextMenu = panel.BlockMenu(block.id);
            }

            if (snapshot)
                return;

            // Close button and handles appear on hover and stay visible while the block is selected.
            MouseEnter += delegate
            {
                if (practice)
                    return;
                close.Visibility = Visibility.Visible;
                foreach (var handle in handles)
                    handle.Visibility = Visibility.Visible;
            };
            MouseLeave += delegate { SetSelected(canvas.SelectedId == block.id); };
        }

        public static double HeaderHeight(BoardBlock block)
        {
            return string.IsNullOrEmpty(block.icon) ? 24 : Math.Max(24, block.iconSize + 4);
        }

        private Thumb MoveThumb()
        {
            var move = CreateThumb("MoveBoardBlock", Cursors.SizeAll);
            move.ToolTip = "Drag to move. Double-click to edit.";
            move.DragStarted += delegate
            {
                canvas.Select(Block.id);
                owner.BeginGeometry();
            };
            move.DragDelta += (s, e) =>
            {
                owner.MoveSelected(e.HorizontalChange, e.VerticalChange);
                Sync();
            };
            move.DragCompleted += (s, e) =>
            {
                owner.EndGeometry(e.Canceled);
                Sync();
            };
            move.MouseDoubleClick += (s, e) =>
            {
                if (move.IsDragging)
                    move.CancelDrag();
                e.Handled = true;
                owner.EditBlock(Block.id);
            };
            return move;
        }

        private static bool InsideControl(DependencyObject item)
        {
            while (item != null)
            {
                if (item is Thumb || item is ButtonBase)
                    return true;
                var contentElement = item as FrameworkContentElement;
                item = contentElement != null ? contentElement.Parent : VisualTreeHelper.GetParent(item);
            }
            return false;
        }

        // Invisible thumb (a transparent border) that only provides the drag behaviour and the cursor.
        private static Thumb CreateThumb(string name, Cursor cursor)
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            return new Thumb
            {
                Name = name,
                Cursor = cursor,
                Focusable = false,
                Template = new ControlTemplate(typeof(Thumb)) { VisualTree = border }
            };
        }

        private void AddHandle(string edge, Cursor cursor, HorizontalAlignment horizontal, VerticalAlignment vertical, double width, double height)
        {
            var thumb = CreateThumb("Resize" + edge, cursor);
            thumb.HorizontalAlignment = horizontal;
            thumb.VerticalAlignment = vertical;
            thumb.Width = width;
            thumb.Height = height;
            if (edge == "SE")
            {
                // The bottom-right corner shows the classic size grip.
                var grip = new FrameworkElementFactory(typeof(Image));
                grip.SetValue(Image.SourceProperty, Retro.Bitmap("resize"));
                grip.SetValue(Image.StretchProperty, Stretch.None);
                thumb.Template = new ControlTemplate(typeof(Thumb)) { VisualTree = grip };
            }

            thumb.DragStarted += delegate
            {
                canvas.Select(Block.id);
                owner.BeginGeometry();
            };
            thumb.DragDelta += (s, e) =>
            {
                owner.ResizeSelected(edge, e.HorizontalChange, e.VerticalChange);
                Sync();
            };
            thumb.DragCompleted += (s, e) =>
            {
                owner.EndGeometry(e.Canceled);
                Sync();
            };
            handles.Add(thumb);
            Children.Add(thumb);
        }

        // Applies the block's position and size to the tile.
        public void Sync()
        {
            Width = Block.width;
            Height = Block.height;
            Canvas.SetLeft(this, Block.x);
            Canvas.SetTop(this, Block.y);
            canvas.UpdateExtent();
        }

        public void SetSelected(bool selected)
        {
            header.Background = selected ? Retro.Navy : Retro.Silver;
            title.Foreground = selected ? Brushes.White : Brushes.Black;
            if (practice)
                return;
            var visibility = selected || IsMouseOver ? Visibility.Visible : Visibility.Collapsed;
            close.Visibility = visibility;
            foreach (var handle in handles)
                handle.Visibility = visibility;
        }
    }
}
