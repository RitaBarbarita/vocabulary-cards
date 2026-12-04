using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Vocab
{
    // The list of saved boards as a tree of folders, like the left side of Windows Explorer.
    // Folders come first (by name), then boards (newest first). Items can be dragged onto a folder.
    public sealed class BoardTree : TreeView
    {
        private const string DragFormat = "VocabBoardTreeItem";

        // Which folders are open. Kept for the session, so rebuilding the tree does not fold everything.
        private readonly HashSet<string> expanded = new HashSet<string>();
        private readonly Dictionary<string, TreeViewItem> boardItems = new Dictionary<string, TreeViewItem>();
        private readonly Dictionary<string, TreeViewItem> folderItems = new Dictionary<string, TreeViewItem>();
        private BoardBook book;
        private bool updating;
        private Point dragStart;
        private TreeViewItem dragItem;

        public BoardTree()
        {
            Name = "SavedBoards";
            AllowDrop = true;
            SelectedItemChanged += delegate
            {
                var board = SelectedTag as StudyBoard;
                if (!updating && board != null && BoardPicked != null)
                    BoardPicked(board);
            };
            PreviewMouseRightButtonDown += (s, e) =>
            {
                // Right-click selects the item first, as in Explorer, so the menu is about it.
                var item = ItemAt(e.OriginalSource as DependencyObject);
                if (item != null)
                    item.IsSelected = true;
            };
            PreviewMouseLeftButtonDown += (s, e) =>
            {
                dragStart = e.GetPosition(this);
                dragItem = ItemAt(e.OriginalSource as DependencyObject);
            };
            PreviewMouseMove += OnDragMove;
            DragOver += OnDragOver;
            Drop += OnDrop;
        }

        public event Action<StudyBoard> BoardPicked;

        // (dragged StudyBoard or BoardFolder, target folder id; "" = top level)
        public event Action<object, string> ItemDropped;

        public object SelectedTag
        {
            get
            {
                var item = SelectedItem as TreeViewItem;
                return item == null ? null : item.Tag;
            }
        }

        // The folder a new board or folder should go to: the selected folder, or the folder of the selected board.
        public string SelectedFolderId
        {
            get
            {
                var folder = SelectedTag as BoardFolder;
                if (folder != null)
                    return folder.id;
                var board = SelectedTag as StudyBoard;
                return board == null ? "" : board.folder ?? "";
            }
        }

        public void Show(BoardBook source, string currentBoard)
        {
            book = source;
            updating = true;
            Items.Clear();
            boardItems.Clear();
            folderItems.Clear();
            AddLevel(Items, "");
            updating = false;
            // A rebuild keeps folders the way the user left them, even if the open board is inside a closed one.
            SelectBoard(currentBoard, reveal: false);
        }

        // reveal: open the folders around the board and scroll to it (when a board is opened).
        public void SelectBoard(string id, bool reveal = true)
        {
            updating = true;
            TreeViewItem item;
            if (id != null && boardItems.TryGetValue(id, out item))
            {
                if (reveal)
                    OpenParents(item);
                item.IsSelected = true;
                if (reveal)
                    item.BringIntoView();
            }
            else
            {
                var selected = SelectedItem as TreeViewItem;
                if (selected != null && selected.Tag is StudyBoard)
                    selected.IsSelected = false;
            }
            updating = false;
        }

        public void SelectFolder(string id)
        {
            TreeViewItem item;
            if (id == null || !folderItems.TryGetValue(id, out item))
                return;
            updating = true;
            OpenParents(item);
            item.IsSelected = true;
            updating = false;
        }

        public void Expand(string folderId)
        {
            if (!string.IsNullOrEmpty(folderId))
                expanded.Add(folderId);
        }

        private void OpenParents(TreeViewItem item)
        {
            for (var parent = ItemsControl.ItemsControlFromItemContainer(item) as TreeViewItem; parent != null;
                 parent = ItemsControl.ItemsControlFromItemContainer(parent) as TreeViewItem)
            {
                parent.IsExpanded = true;
            }
        }

        private void AddLevel(ItemCollection target, string folderId)
        {
            foreach (var folder in book.folders.Where(f => f.parent == folderId).OrderBy(f => f.name, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = Item(folder.name, "folder", folder);
                item.IsExpanded = expanded.Contains(folder.id);
                string id = folder.id;
                item.Expanded += (s, e) =>
                {
                    if (e.OriginalSource == s)
                        expanded.Add(id);
                };
                item.Collapsed += (s, e) =>
                {
                    if (e.OriginalSource == s)
                        expanded.Remove(id);
                };
                folderItems[folder.id] = item;
                target.Add(item);
                AddLevel(item.Items, folder.id);
            }
            foreach (var board in book.boards.Where(b => (b.folder ?? "") == folderId).OrderByDescending(b => b.updatedAt))
            {
                var image = string.IsNullOrEmpty(board.icon) ? Retro.Icon("boards") : PixelIcons.Image(board.icon, board.iconColor, 16);
                var item = Item(board.title, image, board);
                boardItems[board.id] = item;
                target.Add(item);
            }
        }

        private static TreeViewItem Item(string text, string icon, object tag)
        {
            return Item(text, Retro.Icon(icon), tag);
        }

        private static TreeViewItem Item(string text, Image image, object tag)
        {
            // No colour of its own: the text follows the item (white when selected).
            var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var header = new StackPanel { Orientation = Orientation.Horizontal };
            header.Children.Add(image);
            header.Children.Add(label);
            return new TreeViewItem { Header = header, Tag = tag, Padding = new Thickness(0, 1, 0, 1) };
        }

        private static TreeViewItem ItemAt(DependencyObject element)
        {
            while (element != null && !(element is TreeViewItem))
                element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
            return element as TreeViewItem;
        }

        // ---- drag and drop ----

        private void OnDragMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || dragItem == null)
                return;
            var offset = e.GetPosition(this) - dragStart;
            if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            var dragged = dragItem.Tag;
            dragItem = null;
            DragDrop.DoDragDrop(this, new DataObject(DragFormat, dragged), DragDropEffects.Move);
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DragFormat) && CanDrop(e.Data.GetData(DragFormat), DropFolder(e))
                ? DragDropEffects.Move
                : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnDrop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(DragFormat))
                return;
            var dragged = e.Data.GetData(DragFormat);
            string target = DropFolder(e);
            if (CanDrop(dragged, target) && ItemDropped != null)
                ItemDropped(dragged, target);
            e.Handled = true;
        }

        // Dropped on a folder: into it; on a board: next to it; on empty space: top level.
        private static string DropFolder(DragEventArgs e)
        {
            var item = ItemAt(e.OriginalSource as DependencyObject);
            if (item == null)
                return "";
            var folder = item.Tag as BoardFolder;
            if (folder != null)
                return folder.id;
            var board = item.Tag as StudyBoard;
            return board == null ? "" : board.folder ?? "";
        }

        public bool CanDrop(object dragged, string target)
        {
            var folder = dragged as BoardFolder;
            if (folder != null)
                return folder.id != target && !IsInside(target, folder.id) && folder.parent != target;
            var board = dragged as StudyBoard;
            return board != null && (board.folder ?? "") != target;
        }

        private bool IsInside(string id, string ancestor)
        {
            for (string current = id; !string.IsNullOrEmpty(current); )
            {
                if (current == ancestor)
                    return true;
                var folder = book.folders.FirstOrDefault(f => f.id == current);
                current = folder == null ? "" : folder.parent;
            }
            return false;
        }
    }
}
