using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Vocab
{
    // Add / edit card dialog. The main window keeps one instance and reuses it (see PrepareForReuse),
    // because building the form takes a noticeable moment.
    public sealed partial class EditorWindow : RetroWindow
    {
        private static readonly Brush LabelBrush = Retro.Solid(64, 64, 64);

        private readonly Store store;
        private Card original;
        private readonly ScrollViewer formScroll;
        private bool reusable;
        private bool releasing;

        public Card Draft;
        public readonly Dictionary<string, TextBox> TextFields = new Dictionary<string, TextBox>();
        public readonly Dictionary<string, ComboBox> Choices = new Dictionary<string, ComboBox>();
        private readonly Dictionary<string, CheckBox> sections = new Dictionary<string, CheckBox>();
        private readonly Dictionary<string, CheckBox> topics = new Dictionary<string, CheckBox>();

        // Images picked in this session: attachment id -> source file. Copied into the store on Save.
        private readonly Dictionary<string, string> pendingImages = new Dictionary<string, string>();

        private readonly StackPanel dialogPanel = new StackPanel();
        private readonly StackPanel attachmentPanel = new StackPanel();
        private readonly StackPanel sectionPanel = new StackPanel { Name = "SectionChoices", Margin = new Thickness(7) };
        private readonly StackPanel topicPanel = new StackPanel { Name = "TopicChoices", Margin = new Thickness(7) };
        private readonly CheckBox fav = new CheckBox { Content = "Favorite" };

        private readonly Button save;

        public EditorWindow(Store data, LanguageChoice chosen, Card card)
            : base(card == null ? "Add Card" : "Edit Card", 580, Math.Min(780, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            store = data;
            SetLanguage(chosen);
            original = card;
            Draft = card == null ? new Card() : card.Copy();
            Draft.Normalize();

            save = Retro.Button("Save", "save", Save);

            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(8)
            };
            footer.Children.Add(save);
            footer.Children.Add(Retro.Button("Cancel", null, Close));
            DockPanel.SetDock(footer, Dock.Bottom);

            var form = new StackPanel { Margin = new Thickness(10) };
            AddAssistant(form);

            form.Children.Add(Retro.Heading("Main"));
            AddText(form, "english", "Word or Phrase *", multiline: false);
            AddText(form, "russian", "Translation", multiline: false);
            AddText(form, "explanation", "Explanation", multiline: true);
            AddText(form, "example", "Example", multiline: true);

            var pair = new Grid();
            pair.ColumnDefinitions.Add(new ColumnDefinition());
            pair.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel { Margin = new Thickness(0, 0, 5, 0) };
            var right = new StackPanel { Margin = new Thickness(5, 0, 0, 0) };
            AddText(left, "synonyms", "Synonyms / Similar", multiline: true);
            AddText(right, "antonyms", "Antonyms / Opposite", multiline: true);
            Grid.SetColumn(right, 1);
            pair.Children.Add(left);
            pair.Children.Add(right);
            form.Children.Add(pair);
            AddText(form, "grammar", "Grammar note", multiline: true);

            form.Children.Add(Retro.Heading("Dialogues (A: / B:)", "dialog"));
            form.Children.Add(Retro.Frame(dialogPanel, inset: true, background: Brushes.White));
            RenderDialogs();
            var dialogButtons = Retro.Row(
                Retro.Button("Add dialogue", "add", AddDialogueLine),
                Retro.Button("New dialogue", "add", AddDialogue));
            dialogButtons.Margin = new Thickness(0, 4, 0, 0);
            form.Children.Add(dialogButtons);

            form.Children.Add(Retro.Heading("Attached images", "attach"));
            form.Children.Add(Retro.Text("Add screenshots or associations for this card: a file, Ctrl+V or drag and drop. "
                + "Pictures are reduced to " + ImageIntake.MaxSide + " px; your original file is not changed.", size: 11, color: Brushes.Gray));
            var addImages = Retro.Button("Add images", "image", AddImages);
            var pasteImage = Retro.Button("Paste image", "import", PasteImage);
            pasteImage.Name = "PasteCardImage";
            var imageButtons = Retro.Row(addImages, pasteImage);
            imageButtons.Margin = new Thickness(0, 5, 0, 5);
            form.Children.Add(imageButtons);
            AllowDrop = true;
            PreviewDragOver += (s, e) =>
            {
                if (ImageIntake.HasPicture(e.Data))
                {
                    e.Effects = DragDropEffects.Copy;
                    e.Handled = true;
                }
            };
            Drop += (s, e) =>
            {
                if (!ImageIntake.HasPicture(e.Data))
                    return;
                e.Handled = true;
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null)
                    QueueImages(files.Where(ImageIntake.IsPictureFile));
                else
                    QueuePicture(ImageIntake.Read(e.Data), "pasted.png");
            };
            form.Children.Add(attachmentPanel);
            RenderAttachments();

            form.Children.Add(Retro.Heading("Meta"));
            AddChoice(form, "register", "Register", Defaults.Registers);
            AddChoice(form, "level", "Level", Defaults.Levels);
            AddChoice(form, "status", "Status", Defaults.Statuses);
            fav.IsChecked = Draft.favorite;
            form.Children.Add(fav);

            form.Children.Add(Retro.Heading("Sections"));
            form.Children.Add(Retro.Frame(sectionPanel, inset: true, background: Brushes.White));
            AddTagRow(form, "section");
            form.Children.Add(Retro.Heading("Topics"));
            form.Children.Add(Retro.Frame(topicPanel, inset: true, background: Brushes.White));
            AddTagRow(form, "topic");
            RenderTags();

            formScroll = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var layout = new DockPanel();
            layout.Children.Add(footer);
            layout.Children.Add(formScroll);
            Body = layout;

            Closing += OnClosing;
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    if (!Filling)
                        Save();
                    e.Handled = true;
                }
                // Ctrl+V with a picture: attach it. Text on the clipboard still goes into the text field.
                else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && ImageIntake.ClipboardHasPicture()
                    && (!(e.OriginalSource is System.Windows.Controls.Primitives.TextBoxBase) || !Clipboard.ContainsText()))
                {
                    e.Handled = true;
                    PasteImage();
                }
            };
        }

        public bool Saved { get; private set; }

        // The AI assistant at the top of the form lives in EditorAssistant.cs; the edition without AI
        // builds without that file, and these hooks then do nothing.
        partial void SetLanguage(LanguageChoice chosen);
        partial void AddAssistant(StackPanel form);
        partial void ResetAssistant();
        partial void StopAssistant();
        partial void CheckFilling(ref bool filling);

        public bool Filling
        {
            get
            {
                bool filling = false;
                CheckFilling(ref filling);
                return filling;
            }
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            StopAssistant();
            if (reusable && !releasing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        // Creates the window handle and lays the form out now, so the first ShowDialog opens instantly.
        public void PrepareForReuse()
        {
            reusable = true;
            ShowInTaskbar = false;
            new WindowInteropHelper(this).EnsureHandle();
            Measure(new Size(Width, Height));
            Arrange(new Rect(0, 0, Width, Height));
            UpdateLayout();
        }

        public void CloseForExit()
        {
            releasing = true;
            Close();
        }

        public void LoadCard(Card card)
        {
            StopAssistant();
            original = card;
            Draft = card == null ? new Card() : card.Copy();
            Draft.Normalize();
            Saved = false;
            SetCaption(card == null ? "Add Card" : "Edit Card");

            pendingImages.Clear();
            ResetAssistant();

            foreach (var field in TextFields)
                field.Value.Text = Convert.ToString(GetField(Draft, field.Key));
            foreach (var choice in Choices)
            {
                choice.Value.SelectedValue = Convert.ToString(GetField(Draft, choice.Key));
                if (choice.Value.SelectedIndex < 0)
                    choice.Value.SelectedIndex = 0;
            }
            fav.IsChecked = Draft.favorite;
            RenderDialogs();
            RenderAttachments();

            // Rebuild the tag check boxes only if the lists changed since last time.
            if (!sections.Keys.SequenceEqual(store.Sections()) || !topics.Keys.SequenceEqual(store.Topics()))
            {
                RenderTags();
            }
            else
            {
                foreach (var box in sections)
                    box.Value.IsChecked = Draft.sections.Contains(box.Key);
                foreach (var box in topics)
                    box.Value.IsChecked = Draft.topics.Contains(box.Key);
            }

            FocusManager.SetFocusedElement(this, TextFields["english"]);
            formScroll.ScrollToTop();
        }

        private static object GetField(Card card, string name)
        {
            return typeof(Card).GetProperty(name).GetValue(card, null);
        }

        private static void SetField(Card card, string name, object value)
        {
            typeof(Card).GetProperty(name).SetValue(card, value, null);
        }

        private void AddText(Panel panel, string key, string label, bool multiline)
        {
            panel.Children.Add(new TextBlock
            {
                Text = label,
                FontWeight = FontWeights.Bold,
                Foreground = LabelBrush,
                Margin = new Thickness(0, 7, 0, 4)
            });
            var box = new TextBox
            {
                Text = GetField(Draft, key) as string ?? "",
                AcceptsReturn = multiline,
                TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MinHeight = multiline ? 48 : 24,
                VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden
            };
            TextFields[key] = box;
            panel.Children.Add(box);
        }

        private void AddChoice(Panel panel, string key, string label, string[] values)
        {
            var row = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(Retro.Text(label, bold: true));

            var box = new ComboBox
            {
                ItemsSource = values.Select(v => new Choice
                {
                    Value = v,
                    Label = key == "status" ? Defaults.Status(v) : (v == "" ? "—" : v)
                }).ToList(),
                DisplayMemberPath = "Label",
                SelectedValuePath = "Value"
            };
            box.SelectedValue = Convert.ToString(GetField(Draft, key));
            if (box.SelectedItem == null)
                box.SelectedIndex = 0;
            Grid.SetColumn(box, 1);
            row.Children.Add(box);
            Choices[key] = box;
            panel.Children.Add(row);
        }

        // Text box + "Add" under the tag list, for a section or topic that does not exist yet.
        private void AddTagRow(Panel panel, string kind)
        {
            var input = new TextBox { Width = 210, Margin = new Thickness(0, 0, 4, 0) };
            var row = Retro.Row(input, Retro.Button("Add", null, () =>
            {
                Capture();
                string name = input.Text.Trim();
                if (name.Length == 0)
                    return;
                bool isSection = kind == "section";
                if (!(isSection ? store.Sections() : store.Topics()).Contains(name))
                    (isSection ? store.Data.settings.customSections : store.Data.settings.customTopics).Add(name);
                (isSection ? Draft.sections : Draft.topics).Add(name);
                store.Save();
                RenderTags();
                input.Text = "";
            }));
            row.Margin = new Thickness(0, 4, 0, 0);
            panel.Children.Add(row);
        }

        private void RenderTags()
        {
            FillTagBoxes(sectionPanel, sections, store.Sections(), Draft.sections);
            FillTagBoxes(topicPanel, topics, store.Topics(), Draft.topics);
        }

        private static void FillTagBoxes(Panel panel, Dictionary<string, CheckBox> boxes, string[] names, List<string> selected)
        {
            panel.Children.Clear();
            boxes.Clear();
            var wrap = new WrapPanel();
            foreach (string name in names)
            {
                var box = new CheckBox
                {
                    Content = name,
                    IsChecked = selected.Contains(name),
                    Margin = new Thickness(0, 3, 10, 3)
                };
                boxes[name] = box;
                wrap.Children.Add(box);
            }
            panel.Children.Add(wrap);
        }

        // Copies the form into Draft. Dialogue lines are written to Draft as they are typed.
        public Card Capture()
        {
            foreach (var field in TextFields)
                SetField(Draft, field.Key, field.Value.Text);
            foreach (var choice in Choices)
                SetField(Draft, choice.Key, Convert.ToString(choice.Value.SelectedValue));
            Draft.favorite = fav.IsChecked == true;
            Draft.sections = sections.Where(p => p.Value.IsChecked == true).Select(p => p.Key).ToList();
            Draft.topics = topics.Where(p => p.Value.IsChecked == true).Select(p => p.Key).ToList();
            return Draft;
        }

        public void ApplyField(string key, object value)
        {
            if (TextFields.ContainsKey(key))
            {
                TextFields[key].Text = Convert.ToString(value);
                return;
            }
            if (Choices.ContainsKey(key))
            {
                Choices[key].SelectedValue = Convert.ToString(value);
                return;
            }
            // Values arrive as generic JSON objects; a round trip turns them into typed lists.
            switch (key)
            {
                case "sections":
                    Draft.sections = Json.Read<List<string>>(Json.Write(value));
                    RenderTags();
                    break;
                case "topics":
                    Draft.topics = Json.Read<List<string>>(Json.Write(value));
                    RenderTags();
                    break;
                case "dialogs":
                    Draft.dialogs = Json.Read<List<Dialogue>>(Json.Write(value));
                    RenderDialogs();
                    break;
            }
        }

        private void AddDialogueLine()
        {
            Capture();
            if (Draft.dialogs.Count == 0)
                Draft.dialogs.Add(new Dialogue());
            var dialogue = Draft.dialogs.Last();
            dialogue.lines.Add(new Line { speaker = dialogue.lines.Count % 2 == 0 ? "A" : "B", text = "" });
            RenderDialogs();
        }

        private void AddDialogue()
        {
            Capture();
            Draft.dialogs.Add(new Dialogue { lines = new List<Line> { new Line(), new Line { speaker = "B" } } });
            RenderDialogs();
        }

        private void RenderDialogs()
        {
            dialogPanel.Children.Clear();
            if (Draft.dialogs.Count == 0)
            {
                dialogPanel.Children.Add(new TextBlock
                {
                    Text = "No dialogues yet. Click New dialogue to start.",
                    Foreground = Brushes.Gray,
                    Margin = new Thickness(8)
                });
                return;
            }

            for (int i = 0; i < Draft.dialogs.Count; i++)
            {
                int dialogIndex = i;
                var dialogue = Draft.dialogs[i];
                var block = new StackPanel { Margin = new Thickness(7) };

                var remove = Retro.Button("Remove dialogue", null, () =>
                {
                    Draft.dialogs.RemoveAt(dialogIndex);
                    RenderDialogs();
                });
                remove.Foreground = Brushes.Maroon;
                DockPanel.SetDock(remove, Dock.Right);
                var header = new DockPanel();
                header.Children.Add(remove);
                header.Children.Add(Retro.Text("Dialogue " + (i + 1), bold: true));
                block.Children.Add(header);

                for (int j = 0; j < dialogue.lines.Count; j++)
                    block.Children.Add(DialogueLineRow(dialogIndex, j, dialogue.lines[j]));
                dialogPanel.Children.Add(block);
            }
        }

        private UIElement DialogueLineRow(int dialogIndex, int lineIndex, Line line)
        {
            // Speakers simply alternate A, B, A…
            line.speaker = lineIndex % 2 == 0 ? "A" : "B";

            var row = new Grid { Margin = new Thickness(0, 3, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(25) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            row.Children.Add(Retro.Text(line.speaker + ":", bold: true, color: line.speaker == "B" ? Brushes.Maroon : Retro.Navy));

            var text = new TextBox { Text = line.text ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
            text.TextChanged += delegate { line.text = text.Text; };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            var remove = Retro.Tiny("close", "Remove line", () =>
            {
                var lines = Draft.dialogs[dialogIndex].lines;
                lines.RemoveAt(lineIndex);
                if (lines.Count == 0)
                    Draft.dialogs.RemoveAt(dialogIndex);
                RenderDialogs();
            });
            Grid.SetColumn(remove, 2);
            row.Children.Add(remove);
            return row;
        }

        private void AddImages()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.tif;*.tiff|All files|*.*",
                Multiselect = true
            };
            if (dialog.ShowDialog(this) == true)
                QueueImages(dialog.FileNames);
        }

        // Each picture is reduced to 512 px into a temporary PNG; the original file is only read.
        public void QueueImages(IEnumerable<string> files)
        {
            foreach (string file in files)
            {
                try
                {
                    QueuePicture(ImageIntake.ReadFile(file), Path.GetFileName(file), render: false);
                }
                catch (Exception)
                {
                    Retro.Message("This file is not a picture the app can read: " + Path.GetFileName(file));
                }
            }
            RenderAttachments();
        }

        public void QueuePicture(System.Windows.Media.Imaging.BitmapSource picture, string name, bool render = true)
        {
            if (picture == null)
                return;
            string prepared = ImageIntake.PrepareForCard(picture);
            var attachment = new Attachment
            {
                id = Guid.NewGuid().ToString("N"),
                name = name,
                type = "image/png",
                size = new FileInfo(prepared).Length
            };
            Draft.attachments.Add(attachment);
            pendingImages[attachment.id] = prepared;
            if (render)
                RenderAttachments();
        }

        private void PasteImage()
        {
            if (!ImageIntake.ClipboardHasPicture())
            {
                Retro.Message("The clipboard has no picture.");
                return;
            }
            try
            {
                var data = Clipboard.GetDataObject();
                var files = data.GetData(DataFormats.FileDrop) as string[];
                if (files != null)
                    QueueImages(files.Where(ImageIntake.IsPictureFile));
                else
                    QueuePicture(ImageIntake.Read(data), "pasted.png");
            }
            catch (Exception ex)
            {
                Retro.Message("The picture could not be pasted: " + ex.Message);
            }
        }

        private void RenderAttachments()
        {
            attachmentPanel.Children.Clear();
            if (Draft.attachments.Count == 0)
            {
                attachmentPanel.Children.Add(Retro.Text("No images attached.", size: 11, color: Brushes.Gray));
                return;
            }

            foreach (var attachment in Draft.attachments.ToList())
            {
                var item = attachment;
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
                var remove = Retro.Tiny("delete", "Remove image", () =>
                {
                    Draft.attachments.Remove(item);
                    pendingImages.Remove(item.id);
                    RenderAttachments();
                });
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);

                string path;
                if (!pendingImages.TryGetValue(item.id, out path))
                    path = store.ImagePath(item.id);
                var preview = Thumbnail(path);
                if (preview != null)
                    row.Children.Add(preview);

                row.Children.Add(Retro.Text(item.name, size: 11));
                attachmentPanel.Children.Add(row);
            }
        }

        private static Image Thumbnail(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path);
                bitmap.DecodePixelWidth = 160;
                bitmap.EndInit();
                return new Image
                {
                    Source = bitmap,
                    Width = 80,
                    Height = 55,
                    Stretch = Stretch.Uniform,
                    Margin = new Thickness(0, 0, 7, 0)
                };
            }
            catch (Exception)
            {
                // Not an image we can decode; the file name alone is shown.
                return null;
            }
        }

        public void Save()
        {
            Capture();
            Draft.english = Draft.english.Trim();
            if (Draft.english.Length == 0)
            {
                Retro.Message("Word or Phrase is required.");
                TextFields["english"].Focus();
                return;
            }

            var card = Draft.Copy();
            card.dialogs = card.dialogs
                .Select(d => new Dialogue
                {
                    lines = d.lines
                        .Where(l => !string.IsNullOrWhiteSpace(l.text))
                        .Select(l => new Line { speaker = l.speaker, text = l.text.Trim() })
                        .ToList()
                })
                .Where(d => d.lines.Count > 0)
                .ToList();

            foreach (var attachment in card.attachments)
            {
                string source;
                if (pendingImages.TryGetValue(attachment.id, out source))
                    File.Copy(source, store.ImagePath(attachment.id), overwrite: true);
            }

            int index = original == null ? -1 : store.Data.cards.FindIndex(c => c.id == original.id);
            var previous = index < 0 ? null : store.Data.cards[index];
            var customSections = store.Data.settings.customSections.ToList();
            var customTopics = store.Data.settings.customTopics.ToList();
            try
            {
                if (index < 0)
                    store.Data.cards.Insert(0, card);
                else
                    store.Data.cards[index] = card;
                store.RegisterTags(card);
                store.Save();
            }
            catch
            {
                // Put the in-memory data back the way it was if writing the file failed.
                if (index < 0)
                    store.Data.cards.Remove(card);
                else
                    store.Data.cards[index] = previous;
                store.Data.settings.customSections = customSections;
                store.Data.settings.customTopics = customTopics;
                throw;
            }
            Saved = true;
            Close();
        }
    }
}
