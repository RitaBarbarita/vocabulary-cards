using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Vocab
{
    // Import from pasted cells or an Excel / CSV file, with a column-to-field mapping step.
    public sealed class ImportWindow : RetroWindow
    {
        private const string EmptyHint = "Paste a table or choose a file.";

        private readonly Store store;
        private readonly TextBox input = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            Height = 130,
            Margin = new Thickness(0, 8, 0, 8)
        };
        private readonly StackPanel mapping = new StackPanel();
        private readonly TextBlock status = Retro.Text(EmptyHint);
        private readonly CheckBox skipExisting = new CheckBox
        {
            Content = "Skip cards whose Word or Phrase already exists",
            IsChecked = true
        };
        private readonly Dictionary<string, ComboBox> choices = new Dictionary<string, ComboBox>();
        private List<List<string>> rows = new List<List<string>>();
        private bool updating;

        public ImportWindow(Store data)
            : base("Import Cards", 820, Math.Min(780, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            store = data;

            var footer = Retro.Row(Retro.Button("Import", "import", RunImport), Retro.Button("Cancel", null, Close));
            footer.HorizontalAlignment = HorizontalAlignment.Right;
            footer.Margin = new Thickness(8);
            DockPanel.SetDock(footer, Dock.Bottom);

            var form = new StackPanel { Margin = new Thickness(10) };
            form.Children.Add(Retro.Text("Import a vocabulary table", bold: true));
            form.Children.Add(new TextBlock
            {
                Text = "1. Put column names in the first row.\n"
                     + "2. Put one card in each row. Word or Phrase is required.\n"
                     + "3. Paste cells below or choose an Excel / CSV file.",
                LineHeight = 20,
                Margin = new Thickness(0, 4, 0, 8)
            });
            form.Children.Add(Retro.Row(
                Retro.Button("Download template", "document", DownloadTemplate),
                Retro.Button("Choose Excel / CSV file", "folder", Choose)));
            form.Children.Add(input);
            status.Margin = new Thickness(6);
            form.Children.Add(Retro.Frame(status, inset: true));
            form.Children.Add(Retro.Heading("Match your columns"));
            form.Children.Add(mapping);
            form.Children.Add(skipExisting);

            var layout = new DockPanel();
            layout.Children.Add(footer);
            layout.Children.Add(new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Body = layout;

            input.TextChanged += delegate
            {
                if (updating)
                    return;
                try
                {
                    rows = Tables.Parse(input.Text);
                    Render();
                }
                catch (Exception ex)
                {
                    status.Text = ex.Message;
                }
            };
        }

        private void Choose()
        {
            var dialog = new OpenFileDialog { Filter = "Excel / text tables|*.xlsx;*.xls;*.csv;*.tsv;*.txt|All files|*.*" };
            if (dialog.ShowDialog(this) != true)
                return;
            rows = Tables.ReadFile(dialog.FileName);
            updating = true;
            input.Text = Tables.Tsv(rows);
            updating = false;
            Render();
        }

        // One combo box per card field, pre-set to the column whose header matches.
        private void Render()
        {
            mapping.Children.Clear();
            choices.Clear();
            if (rows.Count == 0)
            {
                status.Text = EmptyHint;
                return;
            }

            var header = rows[0];
            int[] guessed = Tables.Map(header);
            for (int i = 0; i < Tables.Fields.Length; i++)
            {
                var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(Retro.Text(Tables.Labels[i], bold: i == 0));

                var column = new ComboBox();
                column.Items.Add("— Not imported —");
                for (int j = 0; j < header.Count; j++)
                    column.Items.Add((j + 1) + ". " + header[j]);
                column.SelectedIndex = guessed[i] + 1;
                Grid.SetColumn(column, 1);
                row.Children.Add(column);

                choices[Tables.Fields[i]] = column;
                mapping.Children.Add(row);
            }
            status.Text = (rows.Count - 1) + " rows · " + header.Count + " columns";
        }

        private void RunImport()
        {
            if (rows.Count < 2)
            {
                Retro.Message("Paste a header row and at least one card.");
                return;
            }
            int[] columns = Tables.Fields.Select(f => choices[f].SelectedIndex - 1).ToArray();
            int skipped;
            var imported = Tables.Import(rows, columns, skipExisting.IsChecked == true, store, out skipped);
            Retro.Message("Imported " + imported.Count + " cards" + (skipped > 0 ? "; skipped " + skipped : "") + ".");
            Close();
        }

        private void DownloadTemplate()
        {
            var dialog = new SaveFileDialog { Filter = "Excel workbook (*.xlsx)|*.xlsx", FileName = "Vocabulary-template.xlsx" };
            if (dialog.ShowDialog(this) != true)
                return;
            var example = new[]
            {
                "close friend", "близкий друг", "best friend; good friend", "stranger", "She is a close friend.",
                "A person you know very well.", "adjective + noun", "Phrases & Expressions", "Relationships", "B1",
                "New", "Neutral", "No", "Are you close friends?", "Yes, we are."
            };
            Tables.WriteXlsx(dialog.FileName, new[] { Tables.Labels, example });
        }
    }
}
