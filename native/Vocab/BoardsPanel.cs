using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Vocab
{
    // The Boards workspace: list of saved boards on the left, the open board (Draft) on the right.
    // Draft is a working copy; nothing is written until Save.
    public sealed partial class BoardsPanel : DockPanel
    {
        private const int UndoLimit = 100;
        private const double MinBlockWidth = 240;
        public const double MinListWidth = 140;
        public const double MaxListWidth = 600;
        private const double MaxBlockWidth = 1800;
        private const double MaxCoordinate = 30000;

        private readonly Store vocabulary;
        private MistakeRepository mistakes;   // loaded on first use
        private readonly Button mistakesButton;
        public readonly BoardRepository Repository;
        public string SelectedBlock;
        public string SelectedLink;
        private string linkFrom;           // block an arrow is being drawn from

        private readonly BoardTree boardTree = new BoardTree();
        private readonly TextBox title = new TextBox
        {
            Name = "BoardTitle",
            FontSize = 16,
            FontWeight = FontWeights.Bold,
            MinWidth = 110,
            Margin = new Thickness(0, 0, 8, 0)
        };
        private readonly ContentControl canvasHost = new ContentControl();
        private readonly ContentControl boardIcon = new ContentControl { Name = "BoardIcon", VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock status = Retro.Text("");
        private readonly Button saveButton;
        private readonly Button practiceButton;
        private readonly Button addButton;
        private readonly Button exportButton;

        // Snapshots of the whole board; the newest is last.
        private readonly List<StudyBoard> undo = new List<StudyBoard>();
        private readonly List<StudyBoard> redo = new List<StudyBoard>();

        private string baseline = "";      // JSON of the board as saved; "" for a board never saved
        private bool loading;
        private bool selecting;
        private bool practice;
        private StudyBoard gesture;        // board before the current drag / resize
        private double gestureNeedWidth = -1;
        private double gestureNeedHeight;
        private string nudgedBlock;        // arrow-key moves of one block share one undo step
        private DateTime lastNudge;

        public BoardsPanel(Store store)
        {
            Name = "BoardsWorkspace";
            vocabulary = store;
            Repository = new BoardRepository(store.Root);
            InitTextFeatures();

            status.Margin = new Thickness(8, 3, 8, 4);
            SetDock(status, Dock.Bottom);
            Children.Add(status);

            var grid = new Grid { Margin = new Thickness(6) };
            // The list of boards can be made wider by dragging its right edge; the width is remembered.
            double saved = store.Data.settings.boardListWidth;
            ListColumn = new ColumnDefinition { Width = new GridLength(saved >= MinListWidth && saved <= MaxListWidth ? saved : 185), MinWidth = MinListWidth, MaxWidth = MaxListWidth };
            grid.ColumnDefinitions.Add(ListColumn);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var listSplitter = new GridSplitter
            {
                Name = "BoardListSplitter",
                Width = 8,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext,
                ToolTip = "Drag to make the list wider or narrower"
            };
            Grid.SetColumn(listSplitter, 1);
            listSplitter.DragCompleted += delegate { RememberListWidth(); };
            grid.Children.Add(listSplitter);

            var newBoard = Retro.Button("New board", "add", NewBoard);
            var newFolder = Retro.Tiny("folder", "New folder", () => NewFolder(boardTree.SelectedFolderId));
            newFolder.Name = "NewBoardFolder";
            newFolder.Margin = new Thickness(4, 0, 0, 0);
            SetDock(newFolder, Dock.Right);
            var newRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            newRow.Children.Add(newFolder);
            newRow.Children.Add(newBoard);
            SetDock(newRow, Dock.Top);
            mistakesButton = Retro.Button("Mistakes", "no", OpenMistakes);
            mistakesButton.Name = "BoardMistakes";
            mistakesButton.Margin = new Thickness(0, 6, 0, 0);
            SetDock(mistakesButton, Dock.Bottom);
            var listColumn = new DockPanel();
            listColumn.Children.Add(newRow);
            listColumn.Children.Add(mistakesButton);
            listColumn.Children.Add(Retro.Frame(boardTree, inset: true, background: Brushes.White));
            grid.Children.Add(listColumn);

            boardTree.ContextMenu = new ContextMenu();
            boardTree.ContextMenuOpening += delegate { FillTreeMenu(boardTree.ContextMenu); };
            boardTree.ItemDropped += MoveItem;

            addButton = Retro.Button("Add", "add", () => OpenMenu(addButton, AddMenu()));
            addButton.Name = "AddBoardBlock";
            saveButton = Retro.Button("Save", "save", () => SaveOrTell());
            saveButton.Name = "SaveBoard";
            // Switching between editing and practice is a mode, not a file action,
            // so it sits on its own at the start of the toolbar.
            practiceButton = Retro.Button("Practice", "play", () => SetPractice(!practice));
            practiceButton.Name = "PracticeBoard";
            practiceButton.ToolTip = "Practise this board / back to editing";
            practiceButton.MinWidth = 92;
            practiceButton.Margin = new Thickness(0, 0, 8, 0);
            SetDock(practiceButton, Dock.Left);
            exportButton = Retro.Button("Save PNG", "image", () => SaveExport(answers: false));
            exportButton.Name = "ExportBoard";

            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(addButton);
            buttons.Children.Add(saveButton);
            buttons.Children.Add(exportButton);
            SetDock(buttons, Dock.Right);

            var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            toolbar.Children.Add(practiceButton);
            toolbar.Children.Add(buttons);
            boardIcon.Margin = new Thickness(0, 0, 6, 0);
            SetDock(boardIcon, Dock.Left);
            toolbar.Children.Add(boardIcon);
            toolbar.Children.Add(title);
            SetDock(toolbar, Dock.Top);

            var boardArea = new DockPanel();
            Grid.SetColumn(boardArea, 2);
            boardArea.Children.Add(toolbar);
            boardArea.Children.Add(Retro.Frame(new ScrollViewer
            {
                Name = "BoardScroll",
                Content = canvasHost,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = Retro.Silver
            }, inset: true));
            grid.Children.Add(boardArea);
            Children.Add(grid);

            title.TextChanged += delegate
            {
                if (loading || Draft == null)
                    return;
                Draft.title = title.Text;
                UpdateStatus();
            };
            title.ContextMenu = new ContextMenu();
            title.ContextMenu.Items.Add(Item("Board details...", "edit", Details));
            title.ContextMenu.Items.Add(Item("Board icon...", "favorite", ChooseBoardIcon));

            boardTree.BoardPicked += picked =>
            {
                if (selecting || (Draft != null && picked.id == Draft.id))
                    return;
                // After the tree has finished its own selection change.
                Dispatcher.BeginInvoke((Action)delegate
                {
                    if (ConfirmLeave())
                        OpenInternal(picked);
                    else
                        SelectCurrent();
                });
            };
            PreviewKeyDown += OnPreviewKeyDown;

            RefreshList();
            OpenInternal(Repository.Book.boards.FirstOrDefault());
        }

        public StudyBoard Draft { get; private set; }

        public bool IsDirty
        {
            get { return Draft != null && Json.Write(Draft) != baseline; }
        }

        public BoardCanvas Canvas
        {
            get { return canvasHost.Content as BoardCanvas; }
        }

        private Window OwnerWindow
        {
            get { return Window.GetWindow(this); }
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            var modifiers = Keyboard.Modifiers;
            if (e.Key == Key.S && modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
                SaveOrTell();
                return;
            }
            if (e.Key == Key.Escape && linkFrom != null)
            {
                e.Handled = true;
                CancelLink();
                return;
            }
            if (e.Key == Key.Escape && gesture != null)
            {
                e.Handled = true;
                var thumb = Mouse.Captured as Thumb;
                if (thumb != null && thumb.IsDragging)
                    thumb.CancelDrag();
                else
                    EndGeometry(cancel: true);
                return;
            }
            // The remaining shortcuts must not steal keys from text boxes.
            if (e.OriginalSource is TextBoxBase)
                return;

            if (modifiers == ModifierKeys.Control && e.Key == Key.Z)
            {
                e.Handled = true;
                Undo();
            }
            else if (modifiers == ModifierKeys.Control && e.Key == Key.Y)
            {
                e.Handled = true;
                Redo();
            }
            else if (modifiers == ModifierKeys.Control && e.Key == Key.V && !practice && ImageIntake.ClipboardHasPicture())
            {
                e.Handled = true;
                try
                {
                    PastePicture();
                }
                catch (Exception ex)
                {
                    Retro.Message(ex.Message);
                }
            }
            else if (modifiers == ModifierKeys.Control && e.Key == Key.D && SelectedBlock != null && !practice)
            {
                e.Handled = true;
                DuplicateBlock(SelectedBlock);
            }
            else if (e.Key == Key.Delete && SelectedLink != null && !practice)
            {
                e.Handled = true;
                RemoveLink(SelectedLink);
            }
            else if (e.Key == Key.Delete && SelectedBlock != null && !practice)
            {
                e.Handled = true;
                RemoveBlock(SelectedBlock);
            }
            else if (e.Key == Key.F2)
            {
                e.Handled = true;
                title.Focus();
                title.SelectAll();
            }
            else if (IsArrow(e.Key) && SelectedBlock != null && !practice
                && (modifiers == ModifierKeys.None || modifiers == ModifierKeys.Shift)
                && Canvas != null && Canvas.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                double step = modifiers == ModifierKeys.Shift ? 10 : 1;
                Nudge(SelectedBlock,
                    e.Key == Key.Left ? -step : e.Key == Key.Right ? step : 0,
                    e.Key == Key.Up ? -step : e.Key == Key.Down ? step : 0);
            }
        }

        private static bool IsArrow(Key key)
        {
            return key == Key.Left || key == Key.Right || key == Key.Up || key == Key.Down;
        }

        private static MenuItem Item(string label, string icon, Action action)
        {
            var item = new MenuItem { Header = label };
            if (icon != null)
                item.Icon = Retro.Icon(icon);
            item.Click += delegate
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    Retro.Message(ex.Message);
                }
            };
            return item;
        }

        private static void OpenMenu(Button button, ContextMenu menu)
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        public ContextMenu AddMenu()
        {
            var menu = new ContextMenu();
            foreach (string kind in BoardBlock.Kinds)
            {
                string chosen = kind;
                var item = Item(kind == "image" ? "Picture..." : BoardView.KindName(kind), BoardView.IconName(kind), () => AddBlock(chosen));
                item.IsEnabled = !practice;
                menu.Items.Add(item);
                if (kind == "image" && Draft != null && !practice && CardPicture.OnBoard(vocabulary, Draft).Count > 0)
                    menu.Items.Add(Item("Picture from a card...", "cards", AddCardPicture));
            }
            menu.Items.Add(new Separator());
            var arrow = Item("Arrow from selected block", "export", () => BeginLink(SelectedBlock));
            arrow.IsEnabled = !practice && SelectedBlock != null;
            menu.Items.Add(arrow);
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Undo  Ctrl+Z", "back", Undo));
            menu.Items.Add(Item("Redo  Ctrl+Y", "reset", Redo));
            return menu;
        }

        public ContextMenu BlockMenu(string id)
        {
            var menu = new ContextMenu();
            menu.Items.Add(Item("Edit...", "edit", () => EditBlock(id)));
            menu.Items.Add(Item("Duplicate  Ctrl+D", "document", () => DuplicateBlock(id)));
            var block = Draft == null ? null : Draft.blocks.FirstOrDefault(b => b.id == id);
            if (block != null && block.kind == "words")
                menu.Items.Add(Item("Update from cards", "reset", () => UpdateWordsFromCards(id)));
            if (block != null && (block.kind == "text" || block.kind == "note" || block.kind == "table"))
                menu.Items.Add(Item("Link words to cards...", "cards", () => LinkWords(id)));
            if (block != null && block.kind == "image")
                menu.Items.Add(Item("Change picture...", "image", () => ReplacePicture(id, fromClipboard: false)));
            menu.Items.Add(Item("Icon...", "favorite", () => ChooseBlockIcon(id)));
            menu.Items.Add(Item("Draw arrow from here", "export", () => BeginLink(id)));
            if (Draft != null && Draft.links.Any(l => l.from == id || l.to == id))
                menu.Items.Add(Item("Remove its arrows", "close", () => RemoveLinksOf(id)));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Delete", "delete", () => RemoveBlock(id)));
            return menu;
        }

        private void Details()
        {
            if (Draft == null)
                return;
            var dialog = new RetroWindow("Board details", 480, 290) { Owner = OwnerWindow };
            var name = new TextBox { Text = Draft.title };
            var note = new TextBox
            {
                Text = Draft.description,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Height = 100,
                Margin = new Thickness(0, 3, 0, 12)
            };
            var layout = new StackPanel { Margin = new Thickness(12) };
            layout.Children.Add(Retro.Text("Title"));
            layout.Children.Add(name);
            layout.Children.Add(Retro.Heading("Note"));
            layout.Children.Add(note);
            layout.Children.Add(Retro.Row(
                Retro.Button("OK", "yes", () =>
                {
                    Record();
                    Draft.title = name.Text;
                    Draft.description = note.Text;
                    dialog.DialogResult = true;
                }),
                Retro.Button("Cancel", null, dialog.Close)));
            dialog.Body = layout;
            if (dialog.ShowDialog() == true)
                RenderDraft();
        }

        private void SelectCurrent()
        {
            selecting = true;
            boardTree.SelectBoard(Draft == null ? null : Draft.id);
            selecting = false;
        }

        private void RefreshList()
        {
            selecting = true;
            boardTree.Show(Repository.Book, Draft == null ? null : Draft.id);
            selecting = false;
        }

        // ---- folders ----

        private void FillTreeMenu(ContextMenu menu)
        {
            menu.Items.Clear();
            var board = boardTree.SelectedTag as StudyBoard;
            var folder = boardTree.SelectedTag as BoardFolder;
            if (board != null)
            {
                menu.Items.Add(Item("Board details...", "edit", Details));
                menu.Items.Add(Item("Duplicate", "document", DuplicateBoard));
                menu.Items.Add(Item("Save answer key as PNG...", "image", () => SaveExport(answers: true)));
                menu.Items.Add(MoveMenu(board));
                menu.Items.Add(new Separator());
                menu.Items.Add(Item("New folder...", "folder", () => NewFolder(board.folder)));
                menu.Items.Add(new Separator());
                menu.Items.Add(Item("Delete board", "delete", DeleteBoard));
            }
            else if (folder != null)
            {
                menu.Items.Add(Item("New folder inside...", "folder", () => NewFolder(folder.id)));
                menu.Items.Add(Item("Rename folder...", "edit", () => RenameFolder(folder)));
                menu.Items.Add(MoveMenu(folder));
                menu.Items.Add(new Separator());
                menu.Items.Add(Item("Delete folder", "delete", () => DeleteFolder(folder)));
            }
            else
            {
                menu.Items.Add(Item("New folder...", "folder", () => NewFolder("")));
            }
        }

        // "Move to" with the top level and every folder (indented by depth) the item may go to.
        private MenuItem MoveMenu(object item)
        {
            var move = new MenuItem { Header = "Move to", Icon = Retro.Icon("folder") };
            string currentFolder = item is StudyBoard ? ((StudyBoard)item).folder ?? "" : ((BoardFolder)item).parent;
            Action<string, string, int> add = (id, name, depth) =>
            {
                string target = id;
                var entry = Item("", null, () => MoveItem(item, target));
                // Plain text: in a menu header "_" would otherwise turn into a keyboard shortcut.
                entry.Header = new TextBlock { Text = new string(' ', depth * 3) + name };
                entry.IsEnabled = boardTree.CanDrop(item, target);
                if (target == currentFolder)
                    entry.FontWeight = FontWeights.Bold;
                move.Items.Add(entry);
            };
            add("", "(Top level)", 0);
            AddFolderEntries(add, "", 1);
            return move;
        }

        private void AddFolderEntries(Action<string, string, int> add, string parent, int depth)
        {
            foreach (var folder in Repository.Book.folders.Where(f => f.parent == parent).OrderBy(f => f.name, StringComparer.CurrentCultureIgnoreCase))
            {
                add(folder.id, folder.name, depth);
                AddFolderEntries(add, folder.id, depth + 1);
            }
        }

        public void NewFolder(string parent)
        {
            string name = Retro.Prompt("New folder", "New folder");
            if (name == null)
                return;
            string id = Repository.AddFolder(name, parent);
            boardTree.Expand(parent);
            RefreshList();
            boardTree.SelectFolder(id);
        }

        private void RenameFolder(BoardFolder folder)
        {
            string name = Retro.Prompt("Rename folder", folder.name);
            if (name == null)
                return;
            Repository.RenameFolder(folder.id, name);
            RefreshList();
            boardTree.SelectFolder(folder.id);
        }

        private void DeleteFolder(BoardFolder folder)
        {
            if (!Retro.Confirm("Delete folder \"" + folder.name + "\"? The boards and folders in it are kept and move up one level."))
                return;
            Repository.DeleteFolder(folder.id);
            if (Draft != null && Draft.folder == folder.id)
                SetDraftFolder(folder.parent);
            RefreshList();
        }

        // Moves a saved board or a folder (from the menu or by dragging in the tree).
        public void MoveItem(object item, string folder)
        {
            try
            {
                var board = item as StudyBoard;
                if (board != null)
                {
                    Repository.MoveBoard(board.id, folder);
                    if (Draft != null && Draft.id == board.id)
                        SetDraftFolder(folder);
                }
                else
                {
                    Repository.MoveFolder(((BoardFolder)item).id, folder);
                }
                boardTree.Expand(folder);
                RefreshList();
            }
            catch (Exception ex)
            {
                Retro.Message(ex.Message);
            }
        }

        // The folder is not part of the board's content: changing it does not make the board "unsaved"
        // and undo does not move the board back.
        private void SetDraftFolder(string folder)
        {
            bool clean = !IsDirty;
            Draft.folder = folder;
            if (clean)
                baseline = Json.Write(Draft);
        }

        private void OpenInternal(StudyBoard board)
        {
            Draft = board == null ? null : board.Copy();
            if (Draft != null)
                BoardCanvas.Place(Draft);
            baseline = Draft == null ? "" : Json.Write(Draft);
            practice = false;
            SelectedBlock = null;
            ClearHistory();
            RenderDraft();
            SelectCurrent();
        }

        public bool OpenBoard(string id)
        {
            if (!ConfirmLeave())
                return false;
            OpenInternal(Repository.Book.boards.First(b => b.id == id));
            return true;
        }

        // Asks about unsaved changes. Returns false if the user chose to stay.
        public bool ConfirmLeave()
        {
            if (!IsDirty)
                return true;
            var dialog = new BoardLeaveWindow { Owner = OwnerWindow };
            dialog.ShowDialog();
            if (dialog.Decision == "cancel")
                return false;
            if (dialog.Decision == "save")
                return SaveOrTell();
            OpenInternal(Repository.Book.boards.FirstOrDefault(b => b.id == Draft.id));
            return true;
        }

        public void NewBoard()
        {
            string folder = boardTree.SelectedFolderId;
            if (!ConfirmLeave())
                return;
            Draft = new StudyBoard { folder = folder };
            baseline = ""; // a new board counts as unsaved
            practice = false;
            SelectedBlock = null;
            ClearHistory();
            RenderDraft();
            SelectCurrent();
            title.Focus();
            title.SelectAll();
        }

        // Save from a button or the "Save changes?" question: a failure is shown in a message, not only
        // in the status line, so it is never silent.
        public bool SaveOrTell()
        {
            if (SaveBoard())
                return true;
            if (Draft != null)
                Retro.Message(status.Text + "\n\nThe board is still open with your changes.");
            return false;
        }

        public bool SaveBoard()
        {
            if (Draft == null)
                return false;
            try
            {
                foreach (var block in Draft.blocks)
                    BoardExercises.Validate(block);
                bool first = !Repository.Book.boards.Any(b => b.id == Draft.id);
                Repository.Save(Draft);
                baseline = Json.Write(Draft);
                RefreshList();
                if (first)
                    SelectCurrent();   // show where a new board went
                UpdateStatus();
                return true;
            }
            catch (Exception ex)
            {
                status.Text = "Unable to save: " + ex.Message;
                status.Foreground = Brushes.Maroon;
                return false;
            }
        }

        public void DuplicateBoard()
        {
            if (Draft == null || !ConfirmLeave() || Draft == null)
                return;
            Draft = Draft.Copy();
            Draft.id = Guid.NewGuid().ToString("N");
            Draft.title += " - copy";
            // New block ids, and the arrows follow them.
            var newIds = new Dictionary<string, string>();
            foreach (var block in Draft.blocks)
            {
                string id = Guid.NewGuid().ToString("N");
                newIds[block.id] = id;
                block.id = id;
            }
            Draft.links.RemoveAll(l => !newIds.ContainsKey(l.from) || !newIds.ContainsKey(l.to));
            foreach (var link in Draft.links)
            {
                link.id = Guid.NewGuid().ToString("N");
                link.from = newIds[link.from];
                link.to = newIds[link.to];
            }
            baseline = "";
            ClearHistory();
            practice = false;
            RenderDraft();
            SelectCurrent();
        }

        private void DeleteBoard()
        {
            if (Draft == null || !Retro.Confirm("Delete board \"" + Draft.title + "\"?"))
                return;
            Repository.Delete(Draft.id);
            OpenInternal(Repository.Book.boards.FirstOrDefault());
            RefreshList();
        }

        // ---- undo / redo ----

        private void Record()
        {
            Push(undo, Draft.Copy());
            redo.Clear();
            nudgedBlock = null;
        }

        private static void Push(List<StudyBoard> history, StudyBoard board)
        {
            history.Add(board);
            if (history.Count > UndoLimit)
                history.RemoveAt(0);
        }

        private static StudyBoard Pop(List<StudyBoard> history)
        {
            var board = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            return board;
        }

        // Also used when another board is opened: selection and drawing state belong to the old one.
        private void ClearHistory()
        {
            SelectedLink = null;
            linkFrom = null;
            undo.Clear();
            redo.Clear();
            nudgedBlock = null;
        }

        public void Undo()
        {
            if (Draft == null || undo.Count == 0 || practice)
                return;
            Push(redo, Draft.Copy());
            string folder = Draft.folder;
            Draft = Pop(undo);
            Draft.folder = folder;
            nudgedBlock = null;
            RenderDraft();
        }

        public void Redo()
        {
            if (Draft == null || redo.Count == 0 || practice)
                return;
            Push(undo, Draft.Copy());
            string folder = Draft.folder;
            Draft = Pop(redo);
            Draft.folder = folder;
            nudgedBlock = null;
            RenderDraft();
        }

        // ---- moving and resizing with the mouse ----

        public void BeginGeometry()
        {
            if (Draft == null || practice)
                return;
            gesture = Draft.Copy();
            gestureNeedWidth = -1;
        }

        public void MoveSelected(double dx, double dy)
        {
            if (SelectedBlock == null || gesture == null)
                return;
            var block = Draft.blocks.First(b => b.id == SelectedBlock);
            block.x = Clamp(block.x + dx, 0, MaxCoordinate);
            block.y = Clamp(block.y + dy, 0, MaxCoordinate);
            ShowUnsaved();
        }

        // edge is a combination of N, S, E, W. A block cannot be made shorter than its content.
        public void ResizeSelected(string edge, double dx, double dy)
        {
            if (SelectedBlock == null || gesture == null)
                return;
            var block = Draft.blocks.First(b => b.id == SelectedBlock);
            double right = block.x + block.width;
            double bottom = block.y + block.height;

            double width = block.width + (edge.Contains("W") ? -dx : edge.Contains("E") ? dx : 0);
            width = Clamp(width, MinBlockWidth, MaxBlockWidth);
            if (edge.Contains("W"))
                block.x = Math.Max(0, right - width);
            block.width = width;

            // Measuring the content is the slow part of a resize, so it is redone only when the width changes.
            if (width != gestureNeedWidth)
            {
                gestureNeedHeight = BoardCanvas.NeedHeight(block, width);
                gestureNeedWidth = width;
            }
            double height = block.height + (edge.Contains("N") ? -dy : edge.Contains("S") ? dy : 0);
            block.height = Math.Max(gestureNeedHeight, Math.Min(10000, height));
            if (edge.Contains("N"))
                block.y = Math.Max(0, bottom - block.height);
            block.span = width >= 650 ? 2 : 1;
            ShowUnsaved();
        }

        public void EndGeometry(bool cancel)
        {
            if (gesture == null)
                return;
            var before = gesture;
            gesture = null;
            if (cancel)
            {
                Draft = before;
                RenderDraft();
                return;
            }
            if (Json.Write(before) != Json.Write(Draft))
            {
                Push(undo, before);
                redo.Clear();
                nudgedBlock = null;
                // The block that was moved last is drawn on top of the others.
                var block = Draft.blocks.FirstOrDefault(b => b.id == SelectedBlock);
                if (block != null)
                {
                    Draft.blocks.Remove(block);
                    Draft.blocks.Add(block);
                }
            }
            UpdateStatus();
        }

        // Arrow keys move the selected block by 1 px (10 px with Shift).
        private void Nudge(string id, double dx, double dy)
        {
            var block = Draft.blocks.FirstOrDefault(b => b.id == id);
            if (block == null)
                return;
            bool sameSeries = nudgedBlock == id && (DateTime.UtcNow - lastNudge).TotalSeconds < 1.5;
            if (!sameSeries)
                Record();
            nudgedBlock = id;
            lastNudge = DateTime.UtcNow;

            block.x = Clamp(block.x + dx, 0, MaxCoordinate);
            block.y = Clamp(block.y + dy, 0, MaxCoordinate);
            var tile = Canvas == null ? null : Canvas.Tile(id);
            if (tile != null)
                tile.Sync();
            UpdateStatus();
        }

        private static double Clamp(double value, double min, double max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        // ---- block operations ----

        public void ReplaceBlock(string id, BoardBlock replacement)
        {
            int index = Draft.blocks.FindIndex(b => b.id == id);
            if (index < 0)
                return;
            Record();
            var block = replacement.Copy();
            block.height = Math.Max(block.height, BoardCanvas.NeedHeight(block, block.width));
            Draft.blocks[index] = block;
            SelectedBlock = block.id;
            RenderDraft();
        }

        public void AppendBlock(BoardBlock block)
        {
            BoardExercises.Validate(block);
            Record();
            var copy = block.Copy();
            if (copy.x < 0 || copy.y < 0 || copy.width <= 0)
                BoardCanvas.PlaceNew(Draft, copy);
            Draft.blocks.Add(copy);
            SelectedBlock = copy.id;
            RenderDraft();
        }

        public void MoveBlock(string id, int change)
        {
            int from = Draft.blocks.FindIndex(b => b.id == id);
            int to = from + change;
            if (from < 0 || to < 0 || to >= Draft.blocks.Count)
                return;
            Record();
            var block = Draft.blocks[from];
            Draft.blocks.RemoveAt(from);
            Draft.blocks.Insert(to, block);
            RenderDraft();
        }

        public void SetSpan(string id, int span)
        {
            Record();
            var block = Draft.blocks.First(b => b.id == id);
            block.span = span;
            block.width = span == 1 ? 430 : 890;
            block.height = Math.Max(block.height, BoardCanvas.NeedHeight(block, block.width));
            RenderDraft();
        }

        public void RemoveBlock(string id)
        {
            if (Draft == null || practice)
                return;
            Record();
            Draft.blocks.RemoveAll(b => b.id == id);
            Draft.links.RemoveAll(l => l.from == id || l.to == id);
            SelectedBlock = null;
            RenderDraft();
        }

        // ---- arrows ----

        // Starts drawing an arrow; the next click on a block finishes it (Esc or a click on empty space cancels).
        public void BeginLink(string from)
        {
            if (Draft == null || practice || from == null)
                return;
            linkFrom = from;
            if (Canvas != null)
                Canvas.Cursor = Cursors.Cross;
            status.Text = "Click the block the arrow should point to. Esc cancels.";
            status.Foreground = Brushes.Navy;
        }

        public void CancelLink()
        {
            if (linkFrom == null)
                return;
            linkFrom = null;
            if (Canvas != null)
                Canvas.Cursor = null;
            UpdateStatus();
        }

        // Called when a block is clicked. Returns true if the click was used to finish an arrow.
        public bool TryCompleteLink(string to)
        {
            if (linkFrom == null)
                return false;
            string from = linkFrom;
            CancelLink();
            bool exists = Draft.links.Any(l => l.from == from && l.to == to);
            if (from != to && !exists && Draft.blocks.Any(b => b.id == from))
            {
                Record();
                var link = new BoardLink { from = from, to = to };
                Draft.links.Add(link);
                SelectedBlock = null;
                SelectedLink = link.id;
                RenderDraft();
            }
            return true;
        }

        public void ArrowClicked(string id, bool rightButton)
        {
            if (Canvas == null || practice)
                return;
            CancelLink();
            Canvas.SelectLink(id);
        }

        // Shown by the canvas when the right click lands on an arrow.
        public ContextMenu ArrowMenu(string id)
        {
            var menu = new ContextMenu();
            AddArrowStyleItems(menu, id);
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Reverse direction", "reset", () => ReverseLink(id)));
            menu.Items.Add(Item("Remove arrow  Del", "delete", () => RemoveLink(id)));
            return menu;
        }

        public void RemoveLink(string id)
        {
            if (Draft == null || practice || !Draft.links.Any(l => l.id == id))
                return;
            Record();
            Draft.links.RemoveAll(l => l.id == id);
            SelectedLink = null;
            RenderDraft();
        }

        private void RemoveLinksOf(string blockId)
        {
            if (Draft == null || practice)
                return;
            Record();
            Draft.links.RemoveAll(l => l.from == blockId || l.to == blockId);
            SelectedLink = null;
            RenderDraft();
        }

        private void ReverseLink(string id)
        {
            var link = Draft == null ? null : Draft.links.FirstOrDefault(l => l.id == id);
            if (link == null || practice)
                return;
            Record();
            // If the opposite arrow already exists, reversing just leaves that one.
            if (Draft.links.Any(l => l.from == link.to && l.to == link.from))
                Draft.links.Remove(link);
            else
            {
                string from = link.from;
                link.from = link.to;
                link.to = from;
            }
            RenderDraft();
        }

        private void DuplicateBlock(string id)
        {
            var copy = Draft.blocks.First(b => b.id == id).Copy();
            copy.id = Guid.NewGuid().ToString("N");
            copy.x += 24;
            copy.y += 24;
            AppendBlock(copy);
        }

        // Words are copies of cards; this pulls in the current text of those cards.
        private void UpdateWordsFromCards(string id)
        {
            var block = Draft.blocks.FirstOrDefault(b => b.id == id);
            if (block == null || practice)
                return;
            var cards = vocabulary.Data.cards.GroupBy(c => c.id).ToDictionary(g => g.Key, g => g.First());

            var updated = block.Copy();
            int changed = 0, missing = 0;
            for (int i = 0; i < updated.words.Count; i++)
            {
                Card card;
                if (updated.words[i].sourceId == null || !cards.TryGetValue(updated.words[i].sourceId, out card))
                {
                    missing++;
                    continue;
                }
                var fresh = BoardWord.From(card);
                if (Json.Write(fresh) != Json.Write(updated.words[i]))
                {
                    updated.words[i] = fresh;
                    changed++;
                }
            }

            if (changed > 0)
                ReplaceBlock(id, updated);
            status.Text = (changed == 0 ? "Words are up to date" : "Updated " + changed + " word(s)")
                + (missing > 0 ? "; " + missing + " card(s) no longer exist and were kept as they are" : "") + ".";
            status.Foreground = Brushes.DimGray;
        }

        public void EditBlock(string id)
        {
            if (practice)
                return;
            var block = Draft.blocks.FirstOrDefault(b => b.id == id);
            if (block == null)
                return;
            var edited = Edit(block);
            if (edited != null)
                ReplaceBlock(id, edited);
        }

        private void AddBlock(string kind)
        {
            if (Draft == null)
                NewBoard();
            if (Draft == null)
                return;
            if (kind == "image")
            {
                AddPictureFromFile();
                return;
            }
            var fresh = new BoardBlock { kind = kind, title = BoardView.KindName(kind) };
            if (kind == "table")
                fresh.table = BoardTable.Create(3, 2);
            if (kind == "mindmap")
                fresh.nodes = BoardMap.Create("Topic");
            var edited = Edit(fresh);
            if (edited != null)
                AppendBlock(edited);
        }

        private BoardBlock Edit(BoardBlock block)
        {
            if (block.kind == "image")
            {
                var pictures = new BoardPictureEditor(vocabulary, block, Draft) { Owner = OwnerWindow };
                return pictures.ShowDialog() == true ? pictures.Result : null;
            }
            if (block.kind == "words")
            {
                var picker = new BoardWordPicker(vocabulary, block) { Owner = OwnerWindow };
                return picker.ShowDialog() == true ? picker.Result : null;
            }
            if (block.kind == "table")
            {
                var table = new BoardTableEditor(block) { Owner = OwnerWindow };
                return table.ShowDialog() == true ? table.Result : null;
            }
            if (block.kind == "mindmap")
            {
                var map = new BoardMapEditor(vocabulary, block) { Owner = OwnerWindow };
                return map.ShowDialog() == true ? map.Result : null;
            }
            var editor = new BoardBlockEditor(block) { Owner = OwnerWindow };
            return editor.ShowDialog() == true ? OfferLinks(editor.Result) : null;
        }

        public void SetPractice(bool value)
        {
            CancelLink();
            practice = value;
            SelectedBlock = null;
            SelectedLink = null;
            RenderDraft();
        }

        private void SaveExport(bool answers)
        {
            if (Draft == null)
                return;
            if (answers && !Draft.blocks.Any(BoardView.HasAnswers))
            {
                Retro.Message("This board has no exercises, so there are no answers to show.");
                return;
            }

            string name = CardView.SafeFileName(Draft.title);
            if (name.Length > 100)
                name = name.Substring(0, 100);
            var dialog = new SaveFileDialog
            {
                FileName = name + (answers ? " - answers" : "") + ".png",
                Filter = "PNG image (*.png)|*.png",
                AddExtension = true,
                DefaultExt = ".png"
            };
            if (dialog.ShowDialog(OwnerWindow) == true)
                BoardExport.Png(Draft, dialog.FileName, answers);
        }

        // ---- display ----

        private void ShowUnsaved()
        {
            status.Text = "Unsaved changes";
            status.Foreground = Brushes.Maroon;
        }

        private void UpdateStatus()
        {
            bool editable = Draft != null && !practice;
            saveButton.IsEnabled = editable;
            addButton.IsEnabled = editable;
            practiceButton.IsEnabled = Draft != null;
            exportButton.IsEnabled = Draft != null;

            bool dirty = IsDirty;
            status.Text = Draft == null ? "" : dirty ? "Unsaved changes" : "Saved";
            status.Foreground = dirty ? Brushes.Maroon : Brushes.DimGray;
        }

        public void RenderDraft()
        {
            loading = true;
            boardIcon.Content = Draft == null || string.IsNullOrEmpty(Draft.icon) ? null : PixelIcons.Image(Draft.icon, Draft.iconColor, 32);
            title.Text = Draft == null ? "" : Draft.title;
            title.IsEnabled = Draft != null && !practice;
            loading = false;

            if (Draft == null)
            {
                canvasHost.Content = new Border { Background = Retro.Silver };
            }
            else
            {
                BoardCanvas.Place(Draft);
                // Practice works on a copy whose blocks are stretched to fit their exercises; the board itself is not changed.
                var shown = Draft;
                if (practice)
                {
                    shown = Draft.Copy();
                    BoardCanvas.GrowToFit(shown, BoardCanvas.PracticeHeight);
                }
                if (SelectedLink != null && !Draft.links.Any(l => l.id == SelectedLink))
                    SelectedLink = null;
                var canvas = new BoardCanvas(this, shown, practice, SelectedBlock);
                canvasHost.Content = canvas;
                if (SelectedLink != null)
                    canvas.SelectLink(SelectedLink);
            }
            practiceButton.Content = Retro.Row(Retro.Icon(practice ? "edit" : "play"), Retro.Text(practice ? "Edit" : "Practice"));
            UpdateStatus();
        }

        // ---- mistakes ----

        private MistakeRepository Mistakes()
        {
            if (mistakes == null)
                mistakes = new MistakeRepository(vocabulary.Root);
            return mistakes;
        }

        // Called from practice when the user clicks "Add to Mistakes".
        public void AddMistakes(List<Mistake> items)
        {
            string source = Draft == null ? "" : Draft.title;
            foreach (var item in items)
                item.board = source;
            int added = Mistakes().Add(items);
            status.Text = added == 0 ? "Already in Mistakes." : "Added " + added + " to Mistakes.";
            status.Foreground = Brushes.DimGray;
        }

        private void OpenMistakes()
        {
            var window = new MistakesWindow(Mistakes()) { Owner = OwnerWindow };
            if (window.ShowDialog() == true && window.ForBoard.Count > 0)
                NewBoardFromMistakes(window.ForBoard);
        }

        // A new, unsaved board with the chosen mistakes as exercises.
        public void NewBoardFromMistakes(List<Mistake> items)
        {
            if (!ConfirmLeave())
                return;
            var board = new StudyBoard { title = "Mistakes " + DateTime.Now.ToString("d MMM") };

            var sentences = items.Where(m => m.kind == "cloze").Select(m => m.text).ToList();
            if (sentences.Count > 0)
            {
                var cloze = new BoardBlock { kind = "cloze", title = BoardView.KindName("cloze"), text = string.Join("\n", sentences) };
                BoardCanvas.PlaceNew(board, cloze);
                board.blocks.Add(cloze);
            }
            var forms = items.Where(m => m.kind == "forms").Select(m => m.text).ToList();
            if (forms.Count > 0)
            {
                var block = new BoardBlock { kind = "forms", title = BoardView.KindName("forms"), text = string.Join("\n", forms) };
                BoardCanvas.PlaceNew(board, block);
                board.blocks.Add(block);
            }
            var questions = items.Where(m => m.kind == "choice")
                .Select(m => new BoardQuestion { text = m.text, options = m.options.ToList(), answer = m.answer })
                .ToList();
            if (questions.Count > 0)
            {
                var choice = new BoardBlock
                {
                    kind = "choice",
                    title = BoardView.KindName("choice"),
                    questions = questions,
                    text = questions[0].text,
                    options = questions[0].options.ToList(),
                    answer = questions[0].answer
                };
                BoardCanvas.PlaceNew(board, choice);
                board.blocks.Add(choice);
            }

            Draft = board;
            baseline = "";
            practice = false;
            SelectedBlock = null;
            ClearHistory();
            RenderDraft();
            SelectCurrent();
        }

        public static FrameworkElement PracticeBlock(BoardBlock block)
        {
            return BoardPractice.Build(block);
        }
    }
}
