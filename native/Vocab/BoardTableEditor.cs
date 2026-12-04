using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vocab
{
    // Edit dialog for a table block, kept close to a spreadsheet: type in the cells, add or delete
    // the row / column of the cell you are in, drag the borders between columns to change their width.
    // Cells take bold / italic / underline / highlight; links to cards keep working.
    public sealed class BoardTableEditor : RetroWindow
    {
        private const double SplitterWidth = 6;

        private readonly BoardBlock original;
        private readonly BoardTable table;
        private readonly Grid grid = new Grid { Name = "TableCells" };
        private readonly List<List<RichTextBox>> cells = new List<List<RichTextBox>>();
        private readonly List<ColumnDefinition> columns = new List<ColumnDefinition>();
        private readonly CheckBox header = new CheckBox { Name = "TableHeader", Content = "First row is a header", Margin = new Thickness(0, 0, 0, 8) };
        public readonly TextBox TitleField = new TextBox { Name = "BlockTitle" };
        private RichTextBox active;
        private int activeRow, activeColumn;

        public BoardTableEditor(BoardBlock block)
            : base("Table", 760, Math.Min(640, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            original = block.Copy();
            table = Json.Read<BoardTable>(Json.Write(block.table ?? BoardTable.Create(3, 2)));
            table.Normalize();
            header.IsChecked = table.header;
            TitleField.Text = block.title;
            TitleField.Margin = new Thickness(0, 3, 0, 8);

            var form = new StackPanel();
            form.Children.Add(Retro.Text("Title"));
            form.Children.Add(TitleField);
            form.Children.Add(header);

            var tools = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            tools.Children.Add(Command("Add row", "add", () => Change(t => t.InsertRow(activeRow + 1))));
            tools.Children.Add(Command("Add column", "add", () => Change(t => t.InsertColumn(activeColumn + 1))));
            tools.Children.Add(Command("Delete row", "delete", () => Change(t => t.RemoveRow(activeRow))));
            tools.Children.Add(Command("Delete column", "delete", () => Change(t => t.RemoveColumn(activeColumn))));
            tools.Children.Add(new Border { Width = 10 });
            tools.Children.Add(BoardRich.FormatBar(() => active));
            form.Children.Add(tools);
            form.Children.Add(Retro.Text("Rows and columns are added after (deleted at) the cell with the cursor. "
                + "Drag the line between two columns to make one wider.", size: 11, color: Brushes.DimGray));
            grid.Margin = new Thickness(0, 6, 0, 0);
            form.Children.Add(grid);

            var ok = Retro.Button("OK", "yes", () => Apply());
            ok.Name = "TableOK";
            var buttons = Retro.Row(ok, Retro.Button("Cancel", null, Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(buttons, Dock.Bottom);

            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(buttons);
            layout.Children.Add(new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Body = layout;
            Rebuild();
        }

        public BoardBlock Result { get; private set; }

        public BoardTable Table
        {
            get { return table; }
        }

        private static Button Command(string text, string icon, Action action)
        {
            var button = Retro.Button(text, icon, action);
            button.Margin = new Thickness(0, 0, 4, 4);
            button.Focusable = false; // keeps the cursor (and so the current row / column) in the table
            return button;
        }

        // Structure changes keep what was typed: the cells are read back first.
        public void Change(Action<BoardTable> change)
        {
            Capture();
            change(table);
            activeRow = Math.Max(0, Math.Min(activeRow, table.rows.Count - 1));
            activeColumn = Math.Max(0, Math.Min(activeColumn, table.ColumnCount() - 1));
            Rebuild();
            // Back into the same cell, so the next Add / Delete works on it without another click.
            var box = cells[activeRow][activeColumn];
            Dispatcher.BeginInvoke((Action)(() => box.Focus()), System.Windows.Threading.DispatcherPriority.Input);
        }

        public void SetCurrentCell(int row, int column)
        {
            activeRow = row;
            activeColumn = column;
        }

        private void Rebuild()
        {
            grid.Children.Clear();
            grid.RowDefinitions.Clear();
            grid.ColumnDefinitions.Clear();
            cells.Clear();
            columns.Clear();

            // Data columns, with a thin draggable splitter column between each two.
            for (int c = 0; c < table.ColumnCount(); c++)
            {
                if (c > 0)
                    grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SplitterWidth) });
                var column = new ColumnDefinition { Width = new GridLength(table.widths[c], GridUnitType.Star), MinWidth = 50 };
                columns.Add(column);
                grid.ColumnDefinitions.Add(column);
            }
            for (int r = 0; r < table.rows.Count; r++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var row = new List<RichTextBox>();
                for (int c = 0; c < table.ColumnCount(); c++)
                {
                    var cell = table.rows[r][c];
                    var box = BoardRich.Editor(cell.runs, cell.text);
                    box.MinHeight = 40;
                    box.Margin = new Thickness(0, 0, 0, 2);
                    box.Document.PagePadding = new Thickness(4);
                    box.Document.FontSize = 13;
                    if (table.header && r == 0)
                        box.Document.Background = Retro.Solid(228, 228, 228);
                    int rowIndex = r, columnIndex = c;
                    box.GotKeyboardFocus += delegate
                    {
                        active = box;
                        SetCurrentCell(rowIndex, columnIndex);
                    };
                    Grid.SetRow(box, r);
                    Grid.SetColumn(box, c * 2);
                    grid.Children.Add(box);
                    row.Add(box);
                }
                cells.Add(row);
            }
            for (int c = 1; c < table.ColumnCount(); c++)
            {
                var splitter = new GridSplitter
                {
                    Width = SplitterWidth,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = Brushes.Transparent,
                    ResizeBehavior = GridResizeBehavior.PreviousAndNext,
                    ToolTip = "Drag to change the column width"
                };
                Grid.SetColumn(splitter, c * 2 - 1);
                Grid.SetRowSpan(splitter, Math.Max(1, table.rows.Count));
                grid.Children.Add(splitter);
            }
            header.Checked -= OnHeaderChanged;
            header.Unchecked -= OnHeaderChanged;
            header.Checked += OnHeaderChanged;
            header.Unchecked += OnHeaderChanged;
            active = null;
        }

        private void OnHeaderChanged(object sender, RoutedEventArgs e)
        {
            Change(t => t.header = header.IsChecked == true);
        }

        // Reads the cells and the column widths (as dragged) back into the table.
        private void Capture()
        {
            double total = columns.Sum(c => c.ActualWidth);
            for (int c = 0; c < columns.Count && c < table.ColumnCount(); c++)
            {
                // Before the window has been laid out there are no actual widths: keep the stored ones.
                if (total > 0)
                    table.widths[c] = Math.Max(10, Math.Min(1000, Math.Round(columns[c].ActualWidth / total * 100 * table.ColumnCount())));
            }
            for (int r = 0; r < cells.Count; r++)
            {
                for (int c = 0; c < cells[r].Count; c++)
                {
                    var runs = BoardRich.Capture(cells[r][c]);
                    table.rows[r][c].runs = runs;
                    table.rows[r][c].text = BoardRich.Plain(runs);
                }
            }
            table.header = header.IsChecked == true;
        }

        public bool Apply()
        {
            Capture();
            var block = original.Copy();
            block.title = string.IsNullOrWhiteSpace(TitleField.Text) ? BoardView.KindName("table") : TitleField.Text.Trim();
            block.table = Json.Read<BoardTable>(Json.Write(table));
            block.table.Normalize();
            Result = block;
            DialogResult = true;
            return true;
        }
    }
}
