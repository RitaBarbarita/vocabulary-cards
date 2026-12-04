using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ShapeLine = System.Windows.Shapes.Line;

namespace Vocab
{
    // Edit dialog for a mind map: click a node, then add a branch to it, rename, recolour, link it to a card
    // or delete it; drag nodes to place them (their branches move along). Layout is manual.
    public sealed class BoardMapEditor : RetroWindow
    {
        private const double OriginX = 700, OriginY = 480;

        private readonly Store store;
        private readonly BoardBlock original;
        private readonly List<BoardNode> nodes;
        private readonly Canvas surface = new Canvas { Name = "MapSurface", Width = 1400, Height = 960, Background = Brushes.White };
        private readonly Dictionary<string, Border> boxes = new Dictionary<string, Border>();
        private readonly List<ShapeLine> lines = new List<ShapeLine>();
        private readonly TextBlock cardLabel = Retro.Text("", size: 11);
        private readonly Button unlink;
        private readonly Button remove;
        private bool updating;
        private Point dragFrom;
        private string dragging;

        public readonly TextBox TitleField = new TextBox { Name = "BlockTitle" };
        public readonly TextBox NodeText = new TextBox { Name = "NodeText", AcceptsReturn = false };

        public BoardMapEditor(Store data, BoardBlock block)
            : base("Mind map", 900, Math.Min(720, SystemParameters.WorkArea.Height - 30), resize: true)
        {
            store = data;
            original = block.Copy();
            nodes = BoardMap.Normalize(Json.Read<List<BoardNode>>(Json.Write(block.nodes ?? BoardMap.Create("Topic"))));
            TitleField.Text = block.title;

            var side = new StackPanel { Width = 230, Margin = new Thickness(10, 0, 0, 0) };
            side.Children.Add(Retro.Text("Title"));
            TitleField.Margin = new Thickness(0, 3, 0, 10);
            side.Children.Add(TitleField);

            var add = Retro.Button("Add branch", "add", () => AddBranch());
            add.Name = "AddMapBranch";
            remove = Retro.Button("Delete branch", "delete", () => DeleteSelected());
            remove.Name = "DeleteMapBranch";
            var commands = Retro.Row(add, remove);
            commands.Margin = new Thickness(0, 0, 0, 10);
            side.Children.Add(commands);

            side.Children.Add(Label("Selected node", true));
            side.Children.Add(Label("Text", false));
            side.Children.Add(NodeText);
            side.Children.Add(Label("Colour", false));
            var colors = new WrapPanel();
            foreach (string value in BoardView.MapColors)
            {
                string chosen = value;
                var swatch = new Border
                {
                    Width = 18,
                    Height = 18,
                    BorderBrush = Brushes.Black,
                    BorderThickness = new Thickness(1),
                    Background = value == "" ? (Brush)Brushes.White : new SolidColorBrush(PixelIcons.Parse(value, Colors.White))
                };
                if (value == "")
                    swatch.Child = new TextBlock { Text = "–", HorizontalAlignment = HorizontalAlignment.Center, FontSize = 10 };
                var button = new Button { Content = swatch, Padding = new Thickness(2), Margin = new Thickness(0, 3, 3, 0), ToolTip = value == "" ? "Default" : value };
                button.Click += delegate { SetColor(chosen); };
                colors.Children.Add(button);
            }
            side.Children.Add(colors);
            side.Children.Add(Label("Card", true));
            side.Children.Add(cardLabel);
            var link = Retro.Button("Link to card...", "cards", ChooseCard);
            link.Name = "LinkNodeToCard";
            unlink = Retro.Button("Remove link", "close", () => SetCard(""));
            unlink.Name = "UnlinkNode";
            var cardButtons = Retro.Row(link, unlink);
            cardButtons.Margin = new Thickness(0, 4, 0, 0);
            side.Children.Add(cardButtons);
            side.Children.Add(Retro.Text("Drag a node to move it; its branches move with it.", size: 11, color: Brushes.DimGray));

            var ok = Retro.Button("OK", "yes", Apply);
            ok.Name = "MapOK";
            var buttons = Retro.Row(ok, Retro.Button("Cancel", null, Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 10, 0, 0);
            DockPanel.SetDock(buttons, Dock.Bottom);
            DockPanel.SetDock(side, Dock.Right);

            var scroll = new ScrollViewer
            {
                Content = surface,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            var layout = new DockPanel { Margin = new Thickness(12) };
            layout.Children.Add(buttons);
            layout.Children.Add(side);
            layout.Children.Add(Retro.Frame(scroll, inset: true, background: Brushes.White));
            Body = layout;

            NodeText.TextChanged += delegate
            {
                if (updating || Selected == null)
                    return;
                Selected.text = NodeText.Text;
                Redraw();
            };
            surface.MouseMove += OnDrag;
            surface.MouseLeftButtonUp += delegate
            {
                dragging = null;
                surface.ReleaseMouseCapture();
            };

            SelectedId = BoardMap.Root(nodes).id;
            Redraw();
            Loaded += delegate { scroll.ScrollToHorizontalOffset(OriginX - 300); scroll.ScrollToVerticalOffset(OriginY - 240); };
        }

        private static TextBlock Label(string text, bool bold)
        {
            var label = Retro.Text(text, bold: bold);
            label.Margin = new Thickness(0, bold ? 10 : 6, 0, 2);
            return label;
        }

        public BoardBlock Result { get; private set; }
        public string SelectedId { get; private set; }

        public List<BoardNode> Nodes
        {
            get { return nodes; }
        }

        private BoardNode Selected
        {
            get { return nodes.FirstOrDefault(n => n.id == SelectedId); }
        }

        public void Select(string id)
        {
            SelectedId = id;
            Redraw();
        }

        public BoardNode AddBranch()
        {
            var node = BoardMap.AddChild(nodes, SelectedId, "New branch");
            SelectedId = node.id;
            Redraw();
            NodeText.Focus();
            NodeText.SelectAll();
            return node;
        }

        public void DeleteSelected()
        {
            var node = Selected;
            if (node == null || node.parent == "")
                return;
            string parent = node.parent;
            BoardMap.Remove(nodes, node.id);
            SelectedId = parent;
            Redraw();
        }

        public void MoveSelected(double dx, double dy)
        {
            if (Selected == null)
                return;
            BoardMap.Move(nodes, SelectedId, dx, dy);
            Redraw();
        }

        public void SetColor(string color)
        {
            if (Selected == null)
                return;
            Selected.color = color;
            Redraw();
        }

        public void SetCard(string cardId)
        {
            if (Selected == null)
                return;
            Selected.card = cardId ?? "";
            Redraw();
        }

        private void ChooseCard()
        {
            if (Selected == null)
                return;
            var dialog = new RetroWindow("Link to card", 420, 520, resize: true) { Owner = this };
            var picker = new CardPicker(store.Data.cards);
            picker.Select(Selected.card);
            if (string.IsNullOrEmpty(Selected.card))
                picker.Search.Text = Selected.text;
            Action use = () =>
            {
                if (picker.Selected == null)
                    return;
                SetCard(picker.Selected.id);
                dialog.DialogResult = true;
            };
            picker.Chosen += card => use();
            var buttons = Retro.Row(Retro.Button("OK", "yes", use), Retro.Button("Cancel", null, dialog.Close));
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 8, 0, 0);
            DockPanel.SetDock(buttons, Dock.Bottom);
            var layout = new DockPanel { Margin = new Thickness(10) };
            layout.Children.Add(buttons);
            layout.Children.Add(picker);
            dialog.Body = layout;
            dialog.ShowDialog();
        }

        private void Redraw()
        {
            surface.Children.Clear();
            boxes.Clear();
            lines.Clear();
            var byId = nodes.ToDictionary(n => n.id);
            foreach (var node in nodes.Where(n => n.parent != "" && byId.ContainsKey(n.parent)))
            {
                var parent = byId[node.parent];
                var line = new ShapeLine
                {
                    X1 = parent.x + OriginX, Y1 = parent.y + OriginY,
                    X2 = node.x + OriginX, Y2 = node.y + OriginY,
                    Stroke = Brushes.DimGray,
                    StrokeThickness = parent.parent == "" ? 2.5 : 1.5,
                    Tag = node.id
                };
                lines.Add(line);
                surface.Children.Add(line);
            }
            foreach (var node in nodes)
            {
                var box = BoardView.NodeBox(node, cardId => store.Data.cards.FirstOrDefault(c => c.id == cardId));
                if (node.id == SelectedId)
                {
                    box.BorderBrush = Brushes.Red;
                    box.BorderThickness = new Thickness(node.parent == "" ? 3 : 2);
                }
                box.Cursor = Cursors.SizeAll;
                box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(box, node.x + OriginX - box.DesiredSize.Width / 2);
                Canvas.SetTop(box, node.y + OriginY - box.DesiredSize.Height / 2);
                string id = node.id;
                box.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    if (SelectedId != id)
                        Select(id);
                    dragging = id;
                    dragFrom = e.GetPosition(surface);
                    surface.CaptureMouse();
                };
                boxes[node.id] = box;
                surface.Children.Add(box);
            }
            ShowSelected();
        }

        private void OnDrag(object sender, MouseEventArgs e)
        {
            if (dragging == null || e.LeftButton != MouseButtonState.Pressed)
                return;
            var now = e.GetPosition(surface);
            var delta = now - dragFrom;
            if (Math.Abs(delta.X) < 1 && Math.Abs(delta.Y) < 1)
                return;
            dragFrom = now;
            BoardMap.Move(nodes, dragging, delta.X, delta.Y);
            // Only positions change while dragging: the elements stay, so the mouse capture is kept.
            foreach (var node in nodes)
            {
                Border box;
                if (!boxes.TryGetValue(node.id, out box))
                    continue;
                Canvas.SetLeft(box, node.x + OriginX - box.DesiredSize.Width / 2);
                Canvas.SetTop(box, node.y + OriginY - box.DesiredSize.Height / 2);
            }
            var byId = nodes.ToDictionary(n => n.id);
            foreach (var line in lines)
            {
                var child = byId[(string)line.Tag];
                var parent = byId[child.parent];
                line.X1 = parent.x + OriginX;
                line.Y1 = parent.y + OriginY;
                line.X2 = child.x + OriginX;
                line.Y2 = child.y + OriginY;
            }
        }

        private void ShowSelected()
        {
            updating = true;
            var node = Selected;
            NodeText.IsEnabled = node != null;
            if (node != null && NodeText.Text != node.text)
                NodeText.Text = node.text;
            remove.IsEnabled = node != null && node.parent != "";
            if (node != null)
            {
                var card = string.IsNullOrEmpty(node.card) ? null : store.Data.cards.FirstOrDefault(c => c.id == node.card);
                cardLabel.Text = card != null ? "Linked to “" + card.english + "”" : string.IsNullOrEmpty(node.card) ? "Not linked" : "Linked card was deleted";
                unlink.IsEnabled = !string.IsNullOrEmpty(node.card);
            }
            updating = false;
        }

        private void Apply()
        {
            var block = original.Copy();
            block.title = string.IsNullOrWhiteSpace(TitleField.Text) ? BoardView.KindName("mindmap") : TitleField.Text.Trim();
            foreach (var node in nodes)
                node.text = (node.text ?? "").Trim();
            block.nodes = BoardMap.Normalize(Json.Read<List<BoardNode>>(Json.Write(nodes)));
            Result = block;
            DialogResult = true;
        }
    }
}
