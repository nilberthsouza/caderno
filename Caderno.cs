// Caderno - app de notas com caneta, leve, para Windows (WPF / .NET Framework 4.8)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Caderno")]
[assembly: System.Reflection.AssemblyProduct("Caderno")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Caderno
{
    public class Item
    {
        public bool IsImage;
        public double X, Y, W, H, FontSize;
        public byte[] Data;
        public string Text = "";
        public Color Color;
    }

    public class Note
    {
        public string File, Title = "", Folder = "", SearchText = "";
        public bool Pinned;
        public DateTime Modified = DateTime.Now;
        public byte[] Thumb = new byte[0];
        public int Paper = 1, PaperColor, Pages = 1;
        public byte[] Isf = new byte[0];
        public List<Item> Items = new List<Item>();

        // O cabeçalho vem primeiro para a lista de notas não precisar ler a nota inteira.
        public void Save()
        {
            string tmp = File + ".tmp";
            using (var w = new BinaryWriter(System.IO.File.Create(tmp), Encoding.UTF8))
            {
                w.Write("CADERNO1");
                w.Write(Title); w.Write(Folder); w.Write(Pinned); w.Write(Modified.Ticks);
                w.Write(SearchText); Blob(w, Thumb);
                w.Write(Paper); w.Write(PaperColor); w.Write(Pages); Blob(w, Isf);
                w.Write(Items.Count);
                foreach (var i in Items)
                {
                    w.Write(i.IsImage); w.Write(i.X); w.Write(i.Y); w.Write(i.W); w.Write(i.H); w.Write(i.FontSize);
                    Blob(w, i.Data ?? new byte[0]); w.Write(i.Text);
                    w.Write(i.Color.A); w.Write(i.Color.R); w.Write(i.Color.G); w.Write(i.Color.B);
                }
            }
            // Troca atômica: uma queda de energia não corrompe a nota anterior.
            if (System.IO.File.Exists(File)) System.IO.File.Replace(tmp, File, File + ".bak");
            else System.IO.File.Move(tmp, File);
        }

        static void Blob(BinaryWriter w, byte[] b) { w.Write(b.Length); w.Write(b); }
        static byte[] Blob(BinaryReader r) { return r.ReadBytes(r.ReadInt32()); }

        public static Note Load(string file, bool headerOnly)
        {
            using (var r = new BinaryReader(System.IO.File.OpenRead(file), Encoding.UTF8))
            {
                if (r.ReadString() != "CADERNO1") throw new InvalidDataException("Formato desconhecido");
                var n = new Note { File = file };
                n.Title = r.ReadString(); n.Folder = r.ReadString(); n.Pinned = r.ReadBoolean();
                n.Modified = new DateTime(r.ReadInt64());
                n.SearchText = r.ReadString(); n.Thumb = Blob(r);
                if (headerOnly) return n;
                n.Paper = r.ReadInt32(); n.PaperColor = r.ReadInt32(); n.Pages = r.ReadInt32(); n.Isf = Blob(r);
                int count = r.ReadInt32();
                for (int k = 0; k < count; k++)
                {
                    var i = new Item();
                    i.IsImage = r.ReadBoolean(); i.X = r.ReadDouble(); i.Y = r.ReadDouble();
                    i.W = r.ReadDouble(); i.H = r.ReadDouble(); i.FontSize = r.ReadDouble();
                    i.Data = Blob(r); i.Text = r.ReadString();
                    byte a = r.ReadByte(), red = r.ReadByte(), g = r.ReadByte(), b = r.ReadByte();
                    i.Color = Color.FromArgb(a, red, g, b);
                    n.Items.Add(i);
                }
                return n;
            }
        }
    }

    // Desenho do papel (usado na tela, na miniatura e na exportação)
    public class PaperLayer : FrameworkElement
    {
        public const double PageW = 1000, PageH = 1414;
        int style, color;
        public void Set(int s, int c) { style = s; color = c; InvalidateVisual(); }
        protected override void OnRender(DrawingContext dc) { Draw(dc, style, color, 0, (int)Math.Round(Height / PageH), true); }

        public static Color Back(int c)
        {
            return c == 1 ? Color.FromRgb(253, 246, 227) : c == 2 ? Color.FromRgb(32, 33, 36) : Colors.White;
        }

        public static void Draw(DrawingContext dc, int style, int color, int first, int count, bool breaks)
        {
            double top = first * PageH, bottom = top + count * PageH;
            dc.DrawRectangle(new SolidColorBrush(Back(color)), null, new Rect(0, top, PageW, bottom - top));
            var line = new Pen(new SolidColorBrush(color == 2 ? Color.FromRgb(70, 73, 80) : Color.FromRgb(205, 214, 228)), 1);
            line.Freeze();
            if (style == 1)
                for (double y = top + 90; y < bottom; y += 36) dc.DrawLine(line, new Point(0, y), new Point(PageW, y));
            if (style == 2)
            {
                for (double y = top + 32; y < bottom; y += 32) dc.DrawLine(line, new Point(0, y), new Point(PageW, y));
                for (double x = 32; x < PageW; x += 32) dc.DrawLine(line, new Point(x, top), new Point(x, bottom));
            }
            if (style == 3)
            {
                // um ladrilho repetido é bem mais barato que milhares de elipses
                var dot = new GeometryDrawing(line.Brush, null, new EllipseGeometry(new Point(16, 16), 1.6, 1.6));
                var tile = new DrawingBrush(dot) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 32, 32), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 32, 32), ViewboxUnits = BrushMappingMode.Absolute };
                dc.DrawRectangle(tile, null, new Rect(0, top, PageW, bottom - top));
            }
            if (breaks)
            {
                var sep = new Pen(new SolidColorBrush(Color.FromRgb(150, 160, 175)), 1.5) { DashStyle = DashStyles.Dash };
                for (int p = first + 1; p < first + count; p++) dc.DrawLine(sep, new Point(0, p * PageH), new Point(PageW, p * PageH));
            }
        }
    }

    public enum Tool { Pen, Marker, Eraser, PartialEraser, Lasso, Text }

    public class MainWindow : Window
    {
        class State { public StrokeCollection Strokes; public List<Item> Items; }
        readonly string dir;
        public InkCanvas Ink = new InkCanvas();
        readonly PaperLayer paper = new PaperLayer();
        readonly Grid sheet = new Grid();
        readonly ScrollViewer scroll = new ScrollViewer();
        readonly ScaleTransform zoom = new ScaleTransform(1, 1);
        readonly ListBox list = new ListBox();
        readonly TextBox search = new TextBox(), title = new TextBox();
        readonly ComboBox folderFilter = new ComboBox(), folder = new ComboBox(), paperStyle = new ComboBox(), paperColor = new ComboBox();
        readonly Slider size = new Slider();
        readonly TextBlock sizeLabel = new TextBlock(), status = new TextBlock(), zoomLabel = new TextBlock();
        readonly Dictionary<Tool, ToggleButton> toolButtons = new Dictionary<Tool, ToggleButton>();
        readonly ToggleButton shapes = new ToggleButton(), finger = new ToggleButton();
        ToggleButton pin = new ToggleButton();
        Border sidebar;
        readonly DispatcherTimer autosave = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
        readonly List<State> history = new List<State>();
        int historyAt;
        public Note Current;
        Tool tool = Tool.Pen;
        Color penColor = Color.FromRgb(20, 20, 20), markerColor = Color.FromRgb(255, 235, 59);
        readonly Dictionary<Tool, double> sizes = new Dictionary<Tool, double> { { Tool.Pen, 3 }, { Tool.Marker, 4 }, { Tool.Eraser, 4 }, { Tool.PartialEraser, 4 }, { Tool.Lasso, 3 }, { Tool.Text, 22 } };
        bool loading, pending, dirty, panning;
        int defaultPaper = 1, defaultPaperColor;
        Point panStart; double panX, panY;

        public MainWindow(string dataDir)
        {
            dir = dataDir;
            Directory.CreateDirectory(dir);
            ReadSettings();
            Title = "Caderno";
            Width = 1280; Height = 820; MinWidth = 700; MinHeight = 450;
            WindowState = WindowState.Maximized;
            FontFamily = new FontFamily("Segoe UI"); FontSize = 13;
            Background = Brush(245, 246, 248);
            UseLayoutRounding = true;
            Build();
            autosave.Tick += delegate { SaveNow(); };
            PreviewKeyDown += OnKey;
            Closing += (s, e) =>
            {
                Keyboard.ClearFocus(); Flush();
                if (!SaveNow() && MessageBox.Show(this, "Não consegui salvar a nota. Fechar mesmo assim?", "Caderno", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) e.Cancel = true;
                else WriteSettings();
            };
            Loaded += delegate { FitWidth(); };
            var notes = Headers();
            if (notes.Count > 0) Open(notes[0].File); else NewNote();
            SetTool(Tool.Pen);
        }

        static SolidColorBrush Brush(byte r, byte g, byte b) { return new SolidColorBrush(Color.FromRgb(r, g, b)); }

        Button Btn(string text, string tip, Action click)
        {
            var b = new Button { Content = text, ToolTip = tip, Margin = new Thickness(2), Padding = new Thickness(9, 4, 9, 4), Focusable = false, Background = Brushes.White, BorderBrush = Brush(210, 214, 220) };
            b.Click += delegate { click(); };
            return b;
        }

        ToggleButton Toggle(ToggleButton b, string text, string tip)
        {
            b.Content = text; b.ToolTip = tip; b.Margin = new Thickness(2); b.Padding = new Thickness(9, 4, 9, 4);
            b.Focusable = false; b.BorderBrush = Brush(210, 214, 220);
            return b;
        }

        static UIElement Gap() { return new Border { Width = 1, Margin = new Thickness(6, 4, 6, 4), Background = Brush(210, 214, 220) }; }

        void Build()
        {
            var root = new DockPanel();
            Content = root;

            // ---- barra lateral
            var side = new DockPanel { Width = 270, Margin = new Thickness(8) };
            var top = new StackPanel();
            DockPanel.SetDock(top, Dock.Top);
            var add = Btn("+  Nova nota", "Ctrl+N", NewNote);
            add.Background = Brush(255, 138, 61); add.Foreground = Brushes.White; add.FontWeight = FontWeights.SemiBold; add.Padding = new Thickness(8);
            top.Children.Add(add);
            top.Children.Add(new TextBlock { Text = "Buscar", Margin = new Thickness(3, 8, 0, 0), Foreground = Brushes.Gray });
            search.Margin = new Thickness(2); search.Padding = new Thickness(4);
            search.TextChanged += delegate { RefreshList(); };
            top.Children.Add(search);
            folderFilter.Margin = new Thickness(2, 4, 2, 6);
            folderFilter.SelectionChanged += delegate { if (!loading) RefreshList(); };
            top.Children.Add(folderFilter);
            side.Children.Add(top);
            list.BorderThickness = new Thickness(0); list.Background = Brushes.Transparent;
            list.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            list.SelectionChanged += delegate
            {
                var it = list.SelectedItem as ListBoxItem;
                if (loading || it == null || (string)it.Tag == Current.File) return;
                Keyboard.ClearFocus(); Flush();
                if (SaveNow()) Open((string)it.Tag); else RefreshList();
            };
            side.Children.Add(list);
            sidebar = new Border { Child = side, BorderBrush = Brush(218, 221, 226), BorderThickness = new Thickness(0, 0, 1, 0) };
            DockPanel.SetDock(sidebar, Dock.Left);
            root.Children.Add(sidebar);

            // ---- linha do título
            var head = new DockPanel { Margin = new Thickness(6, 6, 6, 0) };
            DockPanel.SetDock(head, Dock.Top);
            var menu = Btn("☰", "Mostrar/ocultar lista", () => { sidebar.Visibility = sidebar.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; });
            DockPanel.SetDock(menu, Dock.Left); head.Children.Add(menu);
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(right, Dock.Right);
            right.Children.Add(new TextBlock { Text = "Pasta:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 4, 0) });
            folder.IsEditable = true; folder.Width = 150; folder.Margin = new Thickness(2);
            folder.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) => { if (!loading) MarkDirty(); }));
            right.Children.Add(folder);
            Toggle(pin, "★ Fixar", "Manter no topo da lista");
            pin.Click += delegate { MarkDirty(); SaveNow(); };
            right.Children.Add(pin);
            right.Children.Add(Btn("Exportar PDF", "Salvar como PDF", () => Export(true)));
            right.Children.Add(Btn("PNG", "Salvar como imagem", () => Export(false)));
            right.Children.Add(Btn("Excluir", "Enviar a nota para a Lixeira do Windows", DeleteNote));
            head.Children.Add(right);
            title.FontSize = 18; title.FontWeight = FontWeights.SemiBold; title.BorderThickness = new Thickness(0, 0, 0, 1); title.Background = Brushes.Transparent; title.Margin = new Thickness(6, 2, 6, 2);
            title.TextChanged += delegate { if (!loading) MarkDirty(); };
            head.Children.Add(title);
            root.Children.Add(head);

            // ---- ferramentas
            var bar = new WrapPanel { Margin = new Thickness(6, 4, 6, 4) };
            DockPanel.SetDock(bar, Dock.Top);
            AddTool(bar, Tool.Pen, "✒ Caneta", "P");
            AddTool(bar, Tool.Marker, "▍Marca-texto", "M");
            AddTool(bar, Tool.Eraser, "⌫ Borracha", "E - apaga o traço inteiro");
            AddTool(bar, Tool.PartialEraser, "Borracha parcial", "Apaga só onde passar");
            AddTool(bar, Tool.Lasso, "◌ Seleção", "S - circule para mover, redimensionar, recolorir ou apagar");
            AddTool(bar, Tool.Text, "T Texto", "T - clique na folha para digitar");
            bar.Children.Add(Gap());
            foreach (var hex in new[] { "#141414", "#FFFFFF", "#1565C0", "#D32F2F", "#2E7D32", "#7B1FA2", "#EF6C00", "#FFEB3B", "#69F0AE", "#FF80AB" })
            {
                var c = (Color)ColorConverter.ConvertFromString(hex);
                var sw = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(c), BorderBrush = Brush(150, 150, 150), BorderThickness = new Thickness(1), Margin = new Thickness(2), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
                sw.MouseLeftButtonUp += delegate { SetColor(c); };
                bar.Children.Add(sw);
            }
            bar.Children.Add(Btn("+ cor", "Escolher outra cor", PickColor));
            size.Width = 110; size.Minimum = 1; size.Maximum = 60; size.VerticalAlignment = VerticalAlignment.Center; size.Focusable = false; size.Margin = new Thickness(6, 0, 2, 0);
            size.ValueChanged += delegate { if (!loading) { sizes[tool] = Math.Round(size.Value); Apply(); } };
            bar.Children.Add(size);
            sizeLabel.VerticalAlignment = VerticalAlignment.Center; sizeLabel.Width = 24;
            bar.Children.Add(sizeLabel);
            bar.Children.Add(Gap());
            bar.Children.Add(Btn("↶", "Desfazer (Ctrl+Z)", Undo));
            bar.Children.Add(Btn("↷", "Refazer (Ctrl+Y)", Redo));
            bar.Children.Add(Toggle(shapes, "△ Formas", "Endireita linhas, retângulos e círculos desenhados à mão"));
            bar.Children.Add(Toggle(finger, "☝ Dedo desenha", "Desligado: o dedo só rola a página"));
            bar.Children.Add(Gap());
            bar.Children.Add(Btn("Imagem", "Inserir imagem (ou Ctrl+V)", InsertImage));
            foreach (var s in new[] { "Liso", "Pautado", "Quadriculado", "Pontilhado" }) paperStyle.Items.Add(s);
            foreach (var s in new[] { "Branco", "Creme", "Escuro" }) paperColor.Items.Add(s);
            paperStyle.Margin = paperColor.Margin = new Thickness(2); paperStyle.Focusable = paperColor.Focusable = false;
            paperStyle.SelectionChanged += delegate { PaperChanged(); };
            paperColor.SelectionChanged += delegate { PaperChanged(); };
            bar.Children.Add(paperStyle); bar.Children.Add(paperColor);
            bar.Children.Add(Btn("+ Página", "Acrescentar página no final", () => { SetPages(Current.Pages + 1); MarkDirty(); scroll.ScrollToBottom(); }));
            bar.Children.Add(Gap());
            bar.Children.Add(Btn("−", "Diminuir zoom", () => SetZoom(zoom.ScaleX / 1.15)));
            zoomLabel.VerticalAlignment = VerticalAlignment.Center; zoomLabel.Width = 40; zoomLabel.TextAlignment = TextAlignment.Center;
            bar.Children.Add(zoomLabel);
            bar.Children.Add(Btn("+", "Aumentar zoom (Ctrl+roda)", () => SetZoom(zoom.ScaleX * 1.15)));
            bar.Children.Add(Btn("Ajustar", "Ajustar à largura (Ctrl+0)", FitWidth));
            root.Children.Add(bar);

            status.Margin = new Thickness(10, 2, 10, 3); status.Foreground = Brushes.Gray; status.FontSize = 11;
            DockPanel.SetDock(status, Dock.Bottom);
            root.Children.Add(status);

            // ---- folha
            paper.Width = PaperLayer.PageW; Ink.Width = PaperLayer.PageW;
            Ink.Background = Brushes.Transparent;
            sheet.Children.Add(paper); sheet.Children.Add(Ink);
            sheet.LayoutTransform = zoom; sheet.HorizontalAlignment = HorizontalAlignment.Center; sheet.VerticalAlignment = VerticalAlignment.Top; sheet.Margin = new Thickness(12);
            scroll.Content = sheet; scroll.Background = Brush(222, 225, 230);
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Visible;
            root.Children.Add(scroll);

            Ink.StrokeCollected += OnStroke;
            Ink.Strokes.StrokesChanged += delegate { Changed(); };
            Ink.SelectionMoved += delegate { Changed(); };
            Ink.SelectionResized += delegate { Changed(); };
            Ink.PreviewMouseLeftButtonDown += OnCanvasDown;
            AddHandler(MouseUpEvent, new MouseButtonEventHandler((s, e) => LaterFlush()), true);
            AddHandler(Stylus.StylusUpEvent, new StylusEventHandler((s, e) => LaterFlush()), true);
            scroll.PreviewStylusDown += OnStylusDown;
            scroll.PreviewStylusMove += OnStylusMove;
            scroll.PreviewStylusUp += OnStylusUp;
            scroll.PreviewMouseWheel += (s, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                SetZoom(zoom.ScaleX * (e.Delta > 0 ? 1.1 : 1 / 1.1));
                e.Handled = true;
            };
        }

        void AddTool(Panel bar, Tool t, string text, string tip)
        {
            var b = Toggle(new ToggleButton(), text, tip);
            b.Click += delegate { SetTool(t); };
            toolButtons[t] = b;
            bar.Children.Add(b);
        }

        // Dedo rola a página; caneta e mouse desenham.
        void OnStylusDown(object s, StylusDownEventArgs e)
        {
            var d = e.StylusDevice.TabletDevice;
            if (d == null || d.Type != TabletDeviceType.Touch || finger.IsChecked == true) return;
            var src = e.OriginalSource as DependencyObject;
            if (!(src is Visual) || !Ink.IsAncestorOf(src)) return;
            panning = true; panStart = e.GetPosition(scroll); panX = scroll.HorizontalOffset; panY = scroll.VerticalOffset;
            Ink.EditingMode = InkCanvasEditingMode.None;
            e.StylusDevice.Capture(scroll);
            e.Handled = true;
        }

        void OnStylusMove(object s, StylusEventArgs e)
        {
            if (!panning || e.StylusDevice.TabletDevice.Type != TabletDeviceType.Touch) return;
            var p = e.GetPosition(scroll);
            scroll.ScrollToHorizontalOffset(panX - (p.X - panStart.X));
            scroll.ScrollToVerticalOffset(panY - (p.Y - panStart.Y));
            e.Handled = true;
        }

        void OnStylusUp(object s, StylusEventArgs e)
        {
            if (!panning) return;
            panning = false;
            e.StylusDevice.Capture(null);
            Apply();
        }

        public void SetTool(Tool t)
        {
            tool = t;
            foreach (var kv in toolButtons) kv.Value.IsChecked = kv.Key == t;
            loading = true; size.Value = sizes[t]; loading = false;
            Apply();
        }

        void Apply()
        {
            double v = sizes[tool];
            sizeLabel.Text = v.ToString("0");
            bool marker = tool == Tool.Marker;
            Ink.DefaultDrawingAttributes = new DrawingAttributes
            {
                Color = marker ? markerColor : penColor,
                Width = marker ? v * 1.5 : v,
                Height = marker ? v * 6 : v,
                IsHighlighter = marker,
                StylusTip = marker ? StylusTip.Rectangle : StylusTip.Ellipse,
                FitToCurve = !marker,
                IgnorePressure = marker
            };
            Ink.EditingMode = InkCanvasEditingMode.None;
            Ink.EraserShape = new EllipseStylusShape(v * 5, v * 5);
            Ink.EditingMode = tool == Tool.Eraser ? InkCanvasEditingMode.EraseByStroke
                : tool == Tool.PartialEraser ? InkCanvasEditingMode.EraseByPoint
                : tool == Tool.Lasso ? InkCanvasEditingMode.Select
                : tool == Tool.Text ? InkCanvasEditingMode.None
                : InkCanvasEditingMode.Ink;
            // a ponta traseira da caneta apaga
            Ink.EditingModeInverted = InkCanvasEditingMode.EraseByStroke;
            foreach (var box in Ink.Children.OfType<TextBox>()) box.IsHitTestVisible = tool == Tool.Text;
        }

        void SetColor(Color c)
        {
            if (tool == Tool.Lasso)
            {
                var sel = Ink.GetSelectedStrokes();
                foreach (var st in sel) st.DrawingAttributes.Color = c;
                var boxes = Ink.GetSelectedElements().OfType<TextBox>().ToList();
                foreach (var box in boxes) box.Foreground = new SolidColorBrush(c);
                if (sel.Count > 0 || boxes.Count > 0) { Changed(); return; }
            }
            var focused = Keyboard.FocusedElement as TextBox;
            if (focused != null && Ink.Children.Contains(focused)) { focused.Foreground = new SolidColorBrush(c); Changed(); }
            if (tool == Tool.Marker) markerColor = c; else penColor = c;
            if (tool != Tool.Marker && tool != Tool.Text && tool != Tool.Pen) SetTool(Tool.Pen); else Apply();
        }

        void PickColor()
        {
            using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true })
                if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) SetColor(Color.FromRgb(d.Color.R, d.Color.G, d.Color.B));
        }

        void SetZoom(double z)
        {
            z = Math.Max(0.3, Math.Min(4, z));
            zoom.ScaleX = zoom.ScaleY = z;
            zoomLabel.Text = (z * 100).ToString("0") + "%";
        }

        void FitWidth()
        {
            double w = scroll.ActualWidth - SystemParameters.VerticalScrollBarWidth - 24;
            SetZoom(w > 100 ? Math.Min(1.6, w / PaperLayer.PageW) : 1);
        }

        void SetPages(int n)
        {
            Current.Pages = n;
            paper.Height = Ink.Height = n * PaperLayer.PageH;
            paper.InvalidateVisual();
        }

        void PaperChanged()
        {
            if (loading) return;
            Current.Paper = defaultPaper = paperStyle.SelectedIndex;
            Current.PaperColor = defaultPaperColor = paperColor.SelectedIndex;
            paper.Set(Current.Paper, Current.PaperColor);
            // tinta invisível é a confusão mais comum ao trocar a cor do papel
            if (Current.PaperColor == 2 && penColor == Color.FromRgb(20, 20, 20)) penColor = Colors.White;
            if (Current.PaperColor != 2 && penColor == Colors.White) penColor = Color.FromRgb(20, 20, 20);
            Apply(); MarkDirty();
        }

        // ---------------- traços e formas
        void OnStroke(object s, InkCanvasStrokeCollectedEventArgs e)
        {
            var stroke = e.Stroke;
            if (tool == Tool.Pen && ScribbleErase(stroke)) return;
            if (shapes.IsChecked == true && tool == Tool.Pen)
            {
                var better = Shape(stroke);
                if (better != null) { Ink.Strokes.Replace(stroke, new StrokeCollection { better }); stroke = better; }
            }
            if (stroke.GetBounds().Bottom > Current.Pages * PaperLayer.PageH - 200 && Current.Pages < 200) SetPages(Current.Pages + 1);
        }

        // Rabiscar por cima de um traço (zigue-zague) apaga o que ficou coberto.
        bool ScribbleErase(Stroke scribble)
        {
            var targets = ScribbleTargets(scribble, Ink.Strokes);
            if (targets == null || targets.Count == 0) return false;
            Ink.Strokes.Remove(targets);
            Ink.Strokes.Remove(scribble);
            return true;
        }

        public static StrokeCollection ScribbleTargets(Stroke scribble, StrokeCollection all)
        {
            var p = scribble.StylusPoints.Select(q => q.ToPoint()).ToList();
            if (p.Count < 12) return null;
            var r = scribble.GetBounds();
            double diag = Math.Sqrt(r.Width * r.Width + r.Height * r.Height);
            if (diag < 40) return null;
            double len = 0;
            for (int i = 1; i < p.Count; i++) len += (p[i] - p[i - 1]).Length;
            if (len < diag * 3) return null;
            int rev = Math.Max(Reversals(p.Select(q => q.X).ToList()), Reversals(p.Select(q => q.Y).ToList()));
            if (rev < 4) return null;
            var zone = r; zone.Inflate(8, 8);
            var hit = new StrokeCollection();
            foreach (Stroke t in all)
            {
                if (t == scribble) continue;
                var pts = t.StylusPoints;
                if (pts.Count == 0 || !t.GetBounds().IntersectsWith(zone)) continue;
                int inside = 0;
                foreach (var q in pts) if (zone.Contains(q.ToPoint())) inside++;
                if (inside >= pts.Count * 0.6) hit.Add(t);
            }
            return hit;
        }

        // conta as viradas de direção (balanço de pelo menos 10 px) ao longo de uma coordenada
        static int Reversals(List<double> v)
        {
            int count = 0, dir = 0; double hi = v[0], lo = v[0];
            foreach (double x in v)
            {
                if (x > hi) hi = x;
                if (x < lo) lo = x;
                if (dir != -1 && hi - x >= 10) { if (dir == 1) count++; dir = -1; lo = x; hi = x; }
                else if (dir != 1 && x - lo >= 10) { if (dir == -1) count++; dir = 1; lo = x; hi = x; }
            }
            return count;
        }

        public static Stroke Shape(Stroke s)
        {
            var p = s.StylusPoints.Select(q => q.ToPoint()).ToList();
            if (p.Count < 5) return null;
            double len = 0;
            for (int i = 1; i < p.Count; i++) len += (p[i] - p[i - 1]).Length;
            Point a = p[0], b = p[p.Count - 1];
            double chord = (b - a).Length;
            var r = s.StylusPoints.Count > 0 ? new Rect(p.Min(q => q.X), p.Min(q => q.Y), p.Max(q => q.X) - p.Min(q => q.X), p.Max(q => q.Y) - p.Min(q => q.Y)) : Rect.Empty;
            List<Point> pts = null;
            if (chord > 30 && len < chord * 1.15 && p.All(q => Math.Abs(Vector.CrossProduct(b - a, q - a)) / chord < Math.Max(8, chord * 0.05)))
            {
                if (Math.Abs(b.Y - a.Y) < chord * 0.05) b.Y = a.Y;
                if (Math.Abs(b.X - a.X) < chord * 0.05) b.X = a.X;
                pts = new List<Point> { a, b };
            }
            else if (chord < len * 0.15 && r.Width > 25 && r.Height > 25)
            {
                double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2, rx = r.Width / 2, ry = r.Height / 2;
                double ellipse = p.Average(q => Math.Abs(Math.Sqrt(Math.Pow((q.X - cx) / rx, 2) + Math.Pow((q.Y - cy) / ry, 2)) - 1));
                double box = p.Average(q => Math.Min(Math.Min(q.X - r.Left, r.Right - q.X) / rx, Math.Min(q.Y - r.Top, r.Bottom - q.Y) / ry));
                if (ellipse < 0.11 && ellipse < box)
                    pts = Enumerable.Range(0, 73).Select(i => new Point(cx + rx * Math.Cos(i * Math.PI / 36), cy + ry * Math.Sin(i * Math.PI / 36))).ToList();
                else if (box < 0.11)
                    pts = new List<Point> { r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft, r.TopLeft };
            }
            if (pts == null) return null;
            var da = s.DrawingAttributes.Clone();
            da.FitToCurve = false; da.IgnorePressure = true;
            return new Stroke(new StylusPointCollection(pts), da);
        }

        // ---------------- texto e imagens
        void OnCanvasDown(object s, MouseButtonEventArgs e)
        {
            if (tool != Tool.Text) return;
            var d = e.OriginalSource as DependencyObject;
            while (d != null && d != Ink) { if (d is TextBox) return; d = VisualTreeHelper.GetParent(d); }
            var p = e.GetPosition(Ink);
            var box = AddText(new Item { X = p.X, Y = p.Y - sizes[Tool.Text], W = Math.Max(150, Math.Min(500, PaperLayer.PageW - p.X - 20)), FontSize = sizes[Tool.Text], Color = penColor });
            e.Handled = true;
            Dispatcher.BeginInvoke(new Action(() => Keyboard.Focus(box)), DispatcherPriority.Input);
        }

        TextBox AddText(Item i)
        {
            var box = new TextBox
            {
                Text = i.Text, Width = i.W, FontSize = i.FontSize, Foreground = new SolidColorBrush(i.Color), CaretBrush = new SolidColorBrush(i.Color),
                Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent,
                TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, AcceptsTab = true, IsHitTestVisible = tool == Tool.Text, MinWidth = 40
            };
            InkCanvas.SetLeft(box, i.X); InkCanvas.SetTop(box, i.Y);
            box.TextChanged += delegate { if (!loading) MarkDirty(); };
            box.GotKeyboardFocus += delegate { box.BorderBrush = Brush(255, 138, 61); };
            box.LostKeyboardFocus += delegate
            {
                box.BorderBrush = Brushes.Transparent;
                if (!Ink.Children.Contains(box)) return;
                if (box.Text.Trim().Length == 0) Ink.Children.Remove(box);
                Changed();
            };
            Ink.Children.Add(box);
            return box;
        }

        void AddImage(Item i)
        {
            var img = new Image { Source = Decode(i.Data), Width = i.W, Height = i.H, Stretch = Stretch.Fill, Tag = i.Data };
            InkCanvas.SetLeft(img, i.X); InkCanvas.SetTop(img, i.Y);
            Ink.Children.Add(img);
        }

        static BitmapImage Decode(byte[] data)
        {
            var bmp = new BitmapImage();
            using (var ms = new MemoryStream(data))
            {
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = ms; bmp.EndInit();
            }
            bmp.Freeze();
            return bmp;
        }

        static byte[] Encode(BitmapEncoder enc, BitmapSource src)
        {
            enc.Frames.Add(BitmapFrame.Create(src));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }

        public void PlaceImage(byte[] data)
        {
            var bmp = Decode(data);
            double k = Math.Min(1, 700.0 / bmp.PixelWidth);
            var item = new Item { IsImage = true, Data = data, W = bmp.PixelWidth * k, H = bmp.PixelHeight * k };
            item.X = Math.Max(0, (PaperLayer.PageW - item.W) / 2);
            item.Y = scroll.VerticalOffset / zoom.ScaleY + 40;
            while (item.Y + item.H > Current.Pages * PaperLayer.PageH && Current.Pages < 200) SetPages(Current.Pages + 1);
            AddImage(item);
            SetTool(Tool.Lasso);
            Changed();
        }

        void InsertImage()
        {
            var d = new OpenFileDialog { Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
            if (d.ShowDialog(this) != true) return;
            try { PlaceImage(File.ReadAllBytes(d.FileName)); }
            catch (Exception ex) { MessageBox.Show(this, "Não consegui abrir a imagem: " + ex.Message, "Caderno"); }
        }

        // ---------------- desfazer / salvar
        List<Item> CaptureItems()
        {
            var items = new List<Item>();
            foreach (FrameworkElement el in Ink.Children)
            {
                double x = InkCanvas.GetLeft(el), y = InkCanvas.GetTop(el);
                var box = el as TextBox;
                if (box != null)
                    items.Add(new Item { X = x, Y = y, W = box.Width, H = box.ActualHeight, FontSize = box.FontSize, Text = box.Text, Color = ((SolidColorBrush)box.Foreground).Color });
                else if (el is Image)
                    items.Add(new Item { IsImage = true, X = x, Y = y, W = el.Width, H = el.Height, Data = (byte[])el.Tag });
            }
            return items;
        }

        State Snapshot() { return new State { Strokes = Ink.Strokes.Clone(), Items = CaptureItems() }; }

        void Changed()
        {
            if (loading) return;
            pending = true;
            MarkDirty();
            LaterFlush();
        }

        void LaterFlush()
        {
            if (pending) Dispatcher.BeginInvoke(new Action(() => { if (Mouse.LeftButton != MouseButtonState.Pressed) Flush(); }), DispatcherPriority.Background);
        }

        public void Flush()
        {
            if (!pending) return;
            pending = false;
            history.RemoveRange(historyAt + 1, history.Count - historyAt - 1);
            history.Add(Snapshot());
            if (history.Count > 100) history.RemoveAt(0);
            historyAt = history.Count - 1;
        }

        void Restore(State st)
        {
            loading = true;
            Ink.Select(new StrokeCollection());
            Ink.Strokes.Clear();
            if (st.Strokes.Count > 0) Ink.Strokes.Add(st.Strokes.Clone());
            Ink.Children.Clear();
            foreach (var i in st.Items) if (i.IsImage) AddImage(i); else AddText(i);
            Apply(); // InkCanvas.Select muda o modo sozinho; volta para a ferramenta atual
            loading = false;
            MarkDirty();
        }

        public void Undo() { Flush(); if (historyAt > 0) Restore(history[--historyAt]); }
        public void Redo() { Flush(); if (historyAt < history.Count - 1) Restore(history[++historyAt]); }

        void MarkDirty()
        {
            dirty = true;
            status.Text = "Editando…";
            autosave.Stop(); autosave.Start();
        }

        public bool SaveNow()
        {
            autosave.Stop();
            if (!dirty || Current == null) return true;
            try
            {
                Current.Title = title.Text.Trim();
                Current.Folder = folder.Text.Trim();
                Current.Pinned = pin.IsChecked == true;
                Current.Modified = DateTime.Now;
                Current.Items = CaptureItems();
                using (var ms = new MemoryStream()) { Ink.Strokes.Save(ms, true); Current.Isf = ms.ToArray(); }
                Current.SearchText = string.Join("\n", Current.Items.Where(i => !i.IsImage).Select(i => i.Text).ToArray());
                Current.Thumb = Encode(new PngBitmapEncoder(), Render(Current, Ink.Strokes, 0, 1, 0.12));
                Current.Save();
                dirty = false;
                status.Text = "Salvo às " + DateTime.Now.ToString("HH:mm:ss") + "  •  " + dir;
                RefreshList();
                return true;
            }
            catch (Exception ex)
            {
                status.Text = "ERRO ao salvar: " + ex.Message;
                autosave.Start();
                return false;
            }
        }

        // ---------------- notas
        List<Note> Headers()
        {
            var notes = new List<Note>();
            foreach (var f in Directory.GetFiles(dir, "*.caderno"))
            {
                try { notes.Add(Note.Load(f, true)); }
                catch (Exception) { }
            }
            return notes.OrderByDescending(n => n.Pinned).ThenByDescending(n => n.Modified).ToList();
        }

        void RefreshList()
        {
            bool was = loading; loading = true;
            var notes = Headers();
            var folders = notes.Select(n => n.Folder).Where(f => f.Length > 0).Distinct().OrderBy(f => f).ToList();
            var chosen = folderFilter.SelectedIndex > 0 ? (string)folderFilter.SelectedItem : null;
            folderFilter.Items.Clear(); folderFilter.Items.Add("Todas as pastas");
            foreach (var f in folders) folderFilter.Items.Add(f);
            if (chosen != null && folders.Contains(chosen)) folderFilter.SelectedItem = chosen; else { folderFilter.SelectedIndex = 0; chosen = null; }
            // só recria a lista se mudou, para não mexer no cursor de quem está digitando
            if (!folders.SequenceEqual(folder.Items.Cast<string>()))
            {
                var typed = folder.Text;
                folder.Items.Clear();
                foreach (var f in folders) folder.Items.Add(f);
                folder.Text = typed;
            }

            var q = search.Text.Trim();
            var cmp = CultureInfo.CurrentCulture.CompareInfo;
            var opt = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
            list.Items.Clear();
            foreach (var n in notes)
            {
                if (chosen != null && n.Folder != chosen) continue;
                if (q.Length > 0 && cmp.IndexOf(n.Title + "\n" + n.Folder + "\n" + n.SearchText, q, opt) < 0) continue;
                var row = new DockPanel { Margin = new Thickness(2, 4, 2, 4) };
                var pic = new Border { Width = 56, Height = 78, BorderBrush = Brush(200, 204, 210), BorderThickness = new Thickness(1), Background = Brushes.White, Margin = new Thickness(0, 0, 8, 0) };
                if (n.Thumb.Length > 0) pic.Child = new Image { Source = Decode(n.Thumb), Stretch = Stretch.UniformToFill };
                row.Children.Add(pic);
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = (n.Pinned ? "★ " : "") + (n.Title.Length > 0 ? n.Title : "Sem título"), FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                text.Children.Add(new TextBlock { Text = n.Modified.ToString("dd/MM/yyyy HH:mm"), Foreground = Brushes.Gray, FontSize = 11 });
                if (n.Folder.Length > 0) text.Children.Add(new TextBlock { Text = n.Folder, Foreground = Brush(239, 108, 0), FontSize = 11 });
                row.Children.Add(text);
                var item = new ListBoxItem { Content = row, Tag = n.File };
                list.Items.Add(item);
                if (Current != null && n.File == Current.File) list.SelectedItem = item;
            }
            loading = was;
        }

        public void NewNote()
        {
            Keyboard.ClearFocus(); Flush();
            if (!SaveNow()) return;
            var n = new Note { File = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".caderno"), Paper = defaultPaper, PaperColor = defaultPaperColor };
            n.Title = "Nota " + DateTime.Now.ToString("dd/MM HH:mm");
            if (folderFilter.SelectedIndex > 0) n.Folder = (string)folderFilter.SelectedItem;
            search.Text = "";
            Show(n);
            dirty = true;
            SaveNow();
        }

        public void Open(string file)
        {
            try { Show(Note.Load(file, false)); }
            catch (Exception ex) { MessageBox.Show("Não consegui abrir a nota: " + ex.Message, "Caderno"); if (Current == null) NewNote(); }
        }

        void Show(Note n)
        {
            var strokes = new StrokeCollection();
            if (n.Isf.Length > 0) using (var ms = new MemoryStream(n.Isf)) strokes = new StrokeCollection(ms);
            Current = n;
            loading = true;
            title.Text = n.Title; folder.Text = n.Folder; pin.IsChecked = n.Pinned;
            paperStyle.SelectedIndex = n.Paper; paperColor.SelectedIndex = n.PaperColor;
            paper.Set(n.Paper, n.PaperColor);
            SetPages(n.Pages);
            if (n.PaperColor == 2 && penColor == Color.FromRgb(20, 20, 20)) penColor = Colors.White;
            if (n.PaperColor != 2 && penColor == Colors.White) penColor = Color.FromRgb(20, 20, 20);
            var st = new State { Strokes = strokes, Items = n.Items };
            Restore(st);
            loading = false;
            autosave.Stop(); dirty = false; pending = false;
            history.Clear(); history.Add(st); historyAt = 0;
            scroll.ScrollToTop();
            Apply();
            status.Text = dir;
            RefreshList();
        }

        void DeleteNote()
        {
            var name = title.Text.Trim().Length > 0 ? title.Text.Trim() : "Sem título";
            if (MessageBox.Show(this, "Enviar \"" + name + "\" para a Lixeira?", "Caderno", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Keyboard.ClearFocus(); Flush(); SaveNow();
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(Current.File,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            File.Delete(Current.File + ".bak");
            Current = null; dirty = false; search.Text = "";
            var notes = Headers();
            if (notes.Count > 0) Open(notes[0].File); else NewNote();
        }

        // ---------------- exportação
        static BitmapSource Render(Note n, StrokeCollection strokes, int first, int count, double scale)
        {
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen())
            {
                dc.PushTransform(new ScaleTransform(scale, scale));
                dc.PushTransform(new TranslateTransform(0, -first * PaperLayer.PageH));
                dc.PushClip(new RectangleGeometry(new Rect(0, first * PaperLayer.PageH, PaperLayer.PageW, count * PaperLayer.PageH)));
                PaperLayer.Draw(dc, n.Paper, n.PaperColor, first, count, false);
                foreach (var i in n.Items)
                {
                    if (i.IsImage) dc.DrawImage(Decode(i.Data), new Rect(i.X, i.Y, i.W, i.H));
                    else if (i.Text.Length > 0)
                    {
                        var ft = new FormattedText(i.Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), i.FontSize, new SolidColorBrush(i.Color), 1.0);
                        ft.MaxTextWidth = Math.Max(10, i.W - 6);
                        dc.DrawText(ft, new Point(i.X + 3, i.Y + 1));
                    }
                }
                strokes.Draw(dc);
            }
            var bmp = new RenderTargetBitmap((int)(PaperLayer.PageW * scale), (int)(PaperLayer.PageH * count * scale), 96, 96, PixelFormats.Pbgra32);
            bmp.Render(v);
            bmp.Freeze();
            return bmp;
        }

        int UsedPages()
        {
            double bottom = Ink.Strokes.Count > 0 ? Ink.Strokes.GetBounds().Bottom : 0;
            foreach (var i in CaptureItems()) bottom = Math.Max(bottom, i.Y + i.H);
            return Math.Max(1, Math.Min(Current.Pages, (int)Math.Ceiling(bottom / PaperLayer.PageH)));
        }

        void Export(bool pdf)
        {
            Keyboard.ClearFocus(); Flush(); SaveNow();
            var safe = string.Join("_", (title.Text.Trim().Length > 0 ? title.Text.Trim() : "nota").Split(Path.GetInvalidFileNameChars()));
            var d = new SaveFileDialog { FileName = safe, Filter = pdf ? "PDF|*.pdf" : "Imagem PNG|*.png" };
            if (d.ShowDialog(this) != true) return;
            try { ExportTo(d.FileName, pdf); status.Text = "Exportado: " + d.FileName; }
            catch (Exception ex) { MessageBox.Show(this, "Falha ao exportar: " + ex.Message, "Caderno"); }
        }

        public void ExportTo(string path, bool pdf)
        {
            Current.Items = CaptureItems();
            int pages = UsedPages();
            if (!pdf)
            {
                // imagens muito altas estouram a memória; limita a escala em notas longas
                File.WriteAllBytes(path, Encode(new PngBitmapEncoder(), Render(Current, Ink.Strokes, 0, pages, Math.Min(1.5, 16000 / (PaperLayer.PageH * pages)))));
                return;
            }
            var offsets = new List<long>();
            using (var f = File.Create(path))
            {
                Action<string> put = t => { var b = Encoding.ASCII.GetBytes(t); f.Write(b, 0, b.Length); };
                Action<string> obj = t => { offsets.Add(f.Position); put(offsets.Count + " 0 obj\n" + t + "\nendobj\n"); };
                put("%PDF-1.4\n");
                obj("<< /Type /Catalog /Pages 2 0 R >>");
                obj("<< /Type /Pages /Count " + pages + " /Kids [" + string.Join(" ", Enumerable.Range(0, pages).Select(p => (3 + p * 3) + " 0 R").ToArray()) + "] >>");
                for (int p = 0; p < pages; p++)
                {
                    int id = 3 + p * 3;
                    obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents " + (id + 1) + " 0 R /Resources << /XObject << /I " + (id + 2) + " 0 R >> >> >>");
                    const string draw = "q 595 0 0 842 0 0 cm /I Do Q";
                    obj("<< /Length " + draw.Length + " >>\nstream\n" + draw + "\nendstream");
                    var bmp = Render(Current, Ink.Strokes, p, 1, 1.6);
                    var jpg = Encode(new JpegBitmapEncoder { QualityLevel = 90 }, bmp);
                    offsets.Add(f.Position);
                    put(offsets.Count + " 0 obj\n<< /Type /XObject /Subtype /Image /Width " + bmp.PixelWidth + " /Height " + bmp.PixelHeight + " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length " + jpg.Length + " >>\nstream\n");
                    f.Write(jpg, 0, jpg.Length);
                    put("\nendstream\nendobj\n");
                }
                long xref = f.Position;
                put("xref\n0 " + (offsets.Count + 1) + "\n0000000000 65535 f \n");
                foreach (var o in offsets) put(o.ToString("0000000000") + " 00000 n \n");
                put("trailer\n<< /Size " + (offsets.Count + 1) + " /Root 1 0 R >>\nstartxref\n" + xref + "\n%%EOF\n");
            }
        }

        // ---------------- teclado
        void OnKey(object s, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (ctrl && e.Key == Key.N) { NewNote(); e.Handled = true; return; }
            if (ctrl && e.Key == Key.S) { Flush(); SaveNow(); e.Handled = true; return; }
            if (e.Key == Key.Escape && Keyboard.FocusedElement is TextBox) { Keyboard.ClearFocus(); e.Handled = true; return; }
            if (Keyboard.FocusedElement is TextBox) return;
            e.Handled = true;
            if (ctrl && e.Key == Key.Z) Undo();
            else if (ctrl && e.Key == Key.Y) Redo();
            else if (ctrl && e.Key == Key.V) Paste();
            else if (ctrl && (e.Key == Key.C || e.Key == Key.X))
            {
                var sel = Ink.GetSelectedStrokes();
                if (sel.Count == 0) return;
                Ink.Select(sel);
                if (e.Key == Key.C) Ink.CopySelection(); else Ink.CutSelection();
            }
            else if (ctrl && (e.Key == Key.D0 || e.Key == Key.NumPad0)) FitWidth();
            else if (ctrl && e.Key == Key.A) { SetTool(Tool.Lasso); Ink.Select(Ink.Strokes, Ink.Children.Cast<UIElement>().ToList()); }
            else if (e.Key == Key.Delete) DeleteSelection();
            else if (!ctrl && e.Key == Key.P) SetTool(Tool.Pen);
            else if (!ctrl && e.Key == Key.M) SetTool(Tool.Marker);
            else if (!ctrl && e.Key == Key.E) SetTool(Tool.Eraser);
            else if (!ctrl && e.Key == Key.S) SetTool(Tool.Lasso);
            else if (!ctrl && e.Key == Key.T) SetTool(Tool.Text);
            else e.Handled = false;
        }

        void DeleteSelection()
        {
            var sel = Ink.GetSelectedStrokes();
            var els = Ink.GetSelectedElements().ToList();
            if (sel.Count == 0 && els.Count == 0) return;
            Ink.Select(new StrokeCollection());
            if (sel.Count > 0) Ink.Strokes.Remove(sel);
            foreach (var el in els) Ink.Children.Remove(el);
            Changed();
        }

        void Paste()
        {
            try
            {
                if (Clipboard.ContainsImage()) PlaceImage(Encode(new PngBitmapEncoder(), Clipboard.GetImage()));
                else if (Ink.CanPaste()) { SetTool(Tool.Lasso); Ink.Paste(new Point(100, scroll.VerticalOffset / zoom.ScaleY + 60)); Changed(); }
            }
            catch (Exception ex) { status.Text = "Não consegui colar: " + ex.Message; }
        }

        // ---------------- preferências
        string SettingsFile { get { return Path.Combine(dir, "preferencias.txt"); } }

        void ReadSettings()
        {
            try
            {
                var v = File.ReadAllText(SettingsFile).Split(';');
                penColor = (Color)ColorConverter.ConvertFromString(v[0]);
                markerColor = (Color)ColorConverter.ConvertFromString(v[1]);
                sizes[Tool.Pen] = double.Parse(v[2], CultureInfo.InvariantCulture);
                sizes[Tool.Marker] = double.Parse(v[3], CultureInfo.InvariantCulture);
                defaultPaper = int.Parse(v[4]); defaultPaperColor = int.Parse(v[5]);
                shapes.IsChecked = v[6] == "1"; finger.IsChecked = v[7] == "1";
            }
            catch (Exception) { }
        }

        void WriteSettings()
        {
            try
            {
                File.WriteAllText(SettingsFile, string.Join(";", new[] { penColor.ToString(), markerColor.ToString(),
                    sizes[Tool.Pen].ToString(CultureInfo.InvariantCulture), sizes[Tool.Marker].ToString(CultureInfo.InvariantCulture),
                    defaultPaper.ToString(), defaultPaperColor.ToString(), shapes.IsChecked == true ? "1" : "0", finger.IsChecked == true ? "1" : "0" }));
            }
            catch (Exception) { }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool first;
            using (var mutex = new Mutex(true, "Caderno.InstanciaUnica", out first))
            {
                if (!first) { MessageBox.Show("O Caderno já está aberto.", "Caderno"); return; }
                var app = new Application();
                app.DispatcherUnhandledException += (s, e) =>
                {
                    MessageBox.Show("Algo deu errado: " + e.Exception.Message, "Caderno");
                    e.Handled = true;
                };
                // Caminho fixo no perfil: a pasta "Documentos" do Windows pode apontar para um lugar
                // inexistente (redirecionamento do OneDrive) e aí GetFolderPath devolve vazio.
                var dir = args.Length > 0 ? args[0] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents", "Caderno");
                app.Run(new MainWindow(dir));
            }
        }
    }
}
