using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Vocab
{
    // The board surface with its block tiles. A snapshot canvas is a static copy used for PNG export.
    public sealed class BoardCanvas : Canvas
    {
        private const double Gap = 24;
        private const double LeftColumn = 24;
        private const double RightColumn = 484;
        private const double HalfWidth = 430;
        private const double FullWidth = 890;
        private const double MinBlockHeight = 108;

        private readonly BoardsPanel owner;
        private readonly Dictionary<string, BoardTile> tiles = new Dictionary<string, BoardTile>();
        private readonly BoardArrows arrows;

        public BoardCanvas(BoardsPanel panel, StudyBoard board, bool practice, string selected, bool snapshot = false, bool answers = false)
        {
            TextElement.SetFontFamily(this, new FontFamily("Arial"));
            TextElement.SetFontSize(this, 12);
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            owner = panel;
            Name = "BoardCanvas";
            Background = Retro.Silver;
            Focusable = true;
            ClipToBounds = false;
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Top;
            SelectedId = selected;

            foreach (var block in board.blocks)
            {
                var tile = new BoardTile(this, panel, block, practice, snapshot, answers);
                tiles[block.id] = tile;
                Children.Add(tile);
                SetLeft(tile, block.x);
                SetTop(tile, block.y);
            }

            // Arrows lie under the blocks and read the blocks' current positions, so they follow every move.
            arrows = new BoardArrows(board, BlockArea) { IsHitTestVisible = !practice && !snapshot };
            SetLeft(arrows, 0);
            SetTop(arrows, 0);
            Panel.SetZIndex(arrows, -1);
            Children.Insert(0, arrows);

            if (snapshot)
            {
                Width = Math.Max(320, tiles.Count == 0 ? 0 : tiles.Values.Max(t => t.Block.x + t.Block.width) + Gap);
                Height = Math.Max(80, tiles.Count == 0 ? 0 : tiles.Values.Max(t => t.Block.y + t.Block.height) + Gap);
                arrows.Width = Width;
                arrows.Height = Height;
                return;
            }

            arrows.LinkClicked += (link, e) => panel.ArrowClicked(link.id, e.ChangedButton == MouseButton.Right);
            MouseLeftButtonDown += (s, e) =>
            {
                // A click on empty space clears the selection (and ends drawing an arrow).
                if (ReferenceEquals(e.OriginalSource, this))
                {
                    panel.CancelLink();
                    Focus();
                    Select(null);
                }
            };
            ContextMenu = panel.AddMenu();
            // Built again on every right click: on an arrow it is the arrow's menu, elsewhere the Add menu
            // (whose items depend on what is selected right now).
            ContextMenuOpening += (s, e) =>
            {
                var link = practice ? null : arrows.LinkAt(Mouse.GetPosition(arrows));
                ContextMenu = link != null ? panel.ArrowMenu(link.id) : panel.AddMenu();
            };
            UpdateExtent();
            Select(selected);
        }

        public string SelectedId { get; private set; }

        public BoardArrows Arrows
        {
            get { return arrows; }
        }

        private Rect? BlockArea(string id)
        {
            BoardTile tile;
            if (id == null || !tiles.TryGetValue(id, out tile))
                return null;
            return new Rect(tile.Block.x, tile.Block.y, tile.Block.width, tile.Block.height);
        }

        public void SelectLink(string id)
        {
            if (id != null)
                Select(null);
            owner.SelectedLink = id;
            arrows.SelectedLink = id;
            arrows.InvalidateVisual();
            if (id != null)
                Focus();
        }

        public BoardTile Tile(string id)
        {
            BoardTile tile;
            return id != null && tiles.TryGetValue(id, out tile) ? tile : null;
        }

        public static BoardCanvas Snapshot(StudyBoard source, bool answers = false)
        {
            var board = source.Copy();
            if (board.blocks.Any(b => b.x < 0 || b.y < 0 || b.width <= 0 || b.height <= 0))
                Place(board);
            // An answer key has extra lines, so blocks may need to grow.
            if (answers)
                GrowToFit(board, block => NeedHeight(block, block.width, answers: true));
            return new BoardCanvas(null, board, practice: false, selected: null, snapshot: true, answers: answers);
        }

        // Makes every block at least as tall as needed and moves the blocks below it down by the same amount.
        public static void GrowToFit(StudyBoard board, Func<BoardBlock, double> needed)
        {
            foreach (var block in board.blocks.OrderBy(b => b.y).ToList())
            {
                double extra = needed(block) - block.height;
                if (extra <= 0)
                    continue;
                foreach (var below in board.blocks.Where(b => b != block && b.y >= block.y + block.height))
                    below.y += extra;
                block.height += extra;
            }
        }

        // Practice blocks have input boxes and buttons, so they are usually taller than in the editor.
        public static double PracticeHeight(BoardBlock block)
        {
            var body = BoardPractice.Build(block, true, delegate { });
            body.Measure(new Size(Math.Max(200, block.width - 4), double.PositiveInfinity));
            return Math.Max(MinBlockHeight, Math.Ceiling(body.DesiredSize.Height) + 6 + BoardTile.HeaderHeight(block));
        }

        public void Select(string id)
        {
            SelectedId = id;
            owner.SelectedBlock = id;
            if (id != null)
            {
                owner.SelectedLink = null;
                arrows.SelectedLink = null;
                arrows.InvalidateVisual();
                Focus();
            }
            int z = 0;
            foreach (var tile in tiles.Values)
            {
                bool selected = tile.Block.id == id;
                tile.SetSelected(selected);
                Panel.SetZIndex(tile, selected ? 100000 : z++);
            }
        }

        // Canvas size follows the blocks, with a margin, so the scroll viewer can reach every block.
        public void UpdateExtent()
        {
            Width = Math.Max(930, tiles.Count == 0 ? 0 : tiles.Values.Max(t => t.Block.x + t.Block.width) + 32);
            Height = Math.Max(760, tiles.Count == 0 ? 0 : tiles.Values.Max(t => t.Block.y + t.Block.height) + 32);
            arrows.Width = Width;
            arrows.Height = Height;
            arrows.InvalidateVisual();
        }

        // Height a block needs to show all its content at the given width (header included).
        public static double NeedHeight(BoardBlock block, double width, bool answers = false)
        {
            var body = BoardView.Body(block, answers);
            body.Measure(new Size(Math.Max(200, width - 4), double.PositiveInfinity));
            return Math.Max(MinBlockHeight, Math.Ceiling(body.DesiredSize.Height) + 6 + BoardTile.HeaderHeight(block));
        }

        // Lays out blocks that have no position yet (boards from older versions) in two columns,
        // below the blocks that are already placed.
        public static void Place(StudyBoard board)
        {
            double rowTop = Gap;
            double rowBottom = Gap;
            bool leftTaken = false;
            foreach (var block in board.blocks)
            {
                if (block.width <= 0)
                    block.width = block.span == 1 ? HalfWidth : FullWidth;
                block.height = Math.Max(block.height, NeedHeight(block, block.width));

                if (block.x >= 0 && block.y >= 0)
                {
                    rowTop = Math.Max(rowTop, block.y + block.height + 20);
                    rowBottom = rowTop;
                    leftTaken = false;
                    continue;
                }

                if (block.span == 2 && leftTaken)
                {
                    rowTop = rowBottom + 20;
                    leftTaken = false;
                }
                block.x = leftTaken ? RightColumn : LeftColumn;
                block.y = rowTop;
                rowBottom = Math.Max(rowBottom, rowTop + block.height);
                if (block.span == 2 || leftTaken)
                {
                    rowTop = rowBottom + 20;
                    rowBottom = rowTop;
                    leftTaken = false;
                }
                else
                {
                    leftTaken = true;
                }
            }
        }

        // Finds the first free spot for a new block, scanning down in both columns.
        public static void PlaceNew(StudyBoard board, BoardBlock block)
        {
            block.width = block.kind == "dialogue" ? 450 : block.kind == "note" ? 260 : block.kind == "mindmap" ? 520 : HalfWidth;
            block.span = 1;
            block.height = NeedHeight(block, block.width);
            for (double top = Gap; top < 30000; top += Gap)
            {
                foreach (double left in new[] { LeftColumn, RightColumn })
                {
                    var area = new Rect(left - 8, top - 8, block.width + 16, block.height + 16);
                    if (board.blocks.All(b => !area.IntersectsWith(new Rect(b.x, b.y, b.width, b.height))))
                    {
                        block.x = left;
                        block.y = top;
                        return;
                    }
                }
            }
            block.x = LeftColumn;
            block.y = board.blocks.Count == 0 ? Gap : board.blocks.Max(b => b.y + b.height) + Gap;
        }
    }
}
