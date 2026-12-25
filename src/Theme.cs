using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ControllerScreenshot {
    // Neutral greys that follow the Windows light or dark setting. Only two colours carry meaning:
    // yellow = a button that is pressed or has a shortcut (like a camera's focus mark), red = recording.
    static class Theme {
        public static bool Dark; public static float Scale = 1;
        public static Color Back, Side, Line, Text, Muted, Control, Hover, Focus, Mark, Rec;

        public static void Load(bool? dark = null) {
            if (dark == null) using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) dark = k != null && (k.GetValue("AppsUseLightTheme") as int?) == 0;
            Dark = dark.Value;
            Back = Hex(Dark ? 0x1C1E20 : 0xF3F4F4); Side = Hex(Dark ? 0x242729 : 0xFFFFFF); Line = Hex(Dark ? 0x3A3F43 : 0xCDD1D3);
            Text = Hex(Dark ? 0xEDEFF0 : 0x1B1E20); Muted = Hex(Dark ? 0xA2A9AE : 0x5C6469);
            Control = Hex(Dark ? 0x33383B : 0xE6E8E9); Hover = Hex(Dark ? 0x3F4549 : 0xD9DCDE);
            Focus = Hex(Dark ? 0xEDEFF0 : 0x1B1E20); Mark = Hex(0xF5C32C); Rec = Hex(Dark ? 0xE24A42 : 0xC92F28);
        }
        public static Color Hex(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
        public static int Px(float v) { return (int)Math.Round(v * Scale); }
        public static Font Font(float px, bool strong = false) { return new Font(strong ? "Segoe UI Semibold" : "Segoe UI", px * Scale, GraphicsUnit.Pixel); }

        public static GraphicsPath Round(RectangleF r, float radius) {
            var p = new GraphicsPath(); float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        public static void Fill(Graphics g, Color c, RectangleF r, float radius) { using (var b = new SolidBrush(c)) using (var p = Round(r, radius)) g.FillPath(b, p); }
        public static void Stroke(Graphics g, Color c, RectangleF r, float radius, float width) { using (var pen = new Pen(c, width)) using (var p = Round(r, radius)) g.DrawPath(pen, p); }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
        public static void TitleBar(IntPtr h) { int on = Dark ? 1 : 0; DwmSetWindowAttribute(h, 20, ref on, 4); }
    }

    class MenuColors : ProfessionalColorTable {
        public override Color ToolStripDropDownBackground { get { return Theme.Side; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Side; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Side; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Side; } }
        public override Color MenuBorder { get { return Theme.Line; } }
        public override Color MenuItemBorder { get { return Theme.Hover; } }
        public override Color MenuItemSelected { get { return Theme.Hover; } }
        public override Color SeparatorDark { get { return Theme.Line; } }
        public override Color SeparatorLight { get { return Theme.Side; } }
    }
    class MenuPainter : ToolStripProfessionalRenderer {
        public MenuPainter() : base(new MenuColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Theme.Text; base.OnRenderItemText(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
            var r = e.ImageRectangle; e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Theme.Text)) e.Graphics.FillEllipse(b, r.X + r.Width / 2f - Theme.Px(3), r.Y + r.Height / 2f - Theme.Px(3), Theme.Px(6), Theme.Px(6));
        }
    }

    enum Look { Normal, Record, Quiet, Path }

    class FlatButton : Button {
        public Look Look; protected bool hot, pressed;
        public FlatButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected Color Ink { get { return !Enabled ? Theme.Muted : Look == Look.Quiet && !hot ? Theme.Muted : Theme.Text; } }
        protected void PaintBase(Graphics g) {
            g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            if (Look != Look.Quiet || hot) Theme.Fill(g, hot && Enabled && !pressed ? Theme.Hover : Theme.Control, r, Theme.Px(4));
            if (Focused && ShowFocusCues) Theme.Stroke(g, Theme.Focus, new RectangleF(1, 1, Width - 2, Height - 2), Theme.Px(4), Theme.Px(2));
        }
        protected override void OnPaint(PaintEventArgs e) {
            PaintBase(e.Graphics); var area = ClientRectangle; var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            if (Look == Look.Record) {
                int d = Theme.Px(10), w = TextRenderer.MeasureText(Text, Font).Width, x = (Width - w - d - Theme.Px(4)) / 2;
                using (var b = new SolidBrush(Theme.Rec)) if (Tag == null) e.Graphics.FillEllipse(b, x, (Height - d) / 2f, d, d); else e.Graphics.FillRectangle(b, x, (Height - d) / 2f, d, d);
                area = new Rectangle(x + d + Theme.Px(4), 0, w + 4, Height); flags &= ~TextFormatFlags.HorizontalCenter;
            }
            if (Look == Look.Path) { area = new Rectangle(Theme.Px(9), 0, Width - Theme.Px(18), Height); flags = TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding; }
            TextRenderer.DrawText(e.Graphics, Text, Font, area, Ink, flags);
        }
    }

    // A drop-down list drawn like the other buttons. Up and Down change it from the keyboard.
    class Picker : FlatButton {
        string[] items = new string[0]; int index;
        public event EventHandler Picked;
        public Picker() { AccessibleRole = AccessibleRole.ComboBox; }
        public int Index { get { return index; } set { index = value; Text = items[index]; Invalidate(); } }
        public void SetItems(int selected, params string[] list) { items = list; Index = selected; }
        void Pick(int i) { if (i == index || i < 0 || i >= items.Length) return; Index = i; if (Picked != null) Picked(this, EventArgs.Empty); }
        protected override void OnClick(EventArgs e) {
            base.OnClick(e);
            var m = new ContextMenuStrip { Renderer = new MenuPainter(), Font = Font, ShowImageMargin = false, ShowCheckMargin = true };
            for (int i = 0; i < items.Length; i++) { int n = i; m.Items.Add(new ToolStripMenuItem(items[i], null, (s, a) => Pick(n)) { Checked = i == index }); }
            m.MinimumSize = new Size(Width, 0); m.Closed += (s, a) => BeginInvoke((Action)m.Dispose);
            m.Show(this, 0, Height + 1);
        }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Up) Pick(index - 1); else if (e.KeyCode == Keys.Down) Pick(index + 1); else base.OnKeyDown(e); }
        protected override void OnPaint(PaintEventArgs e) {
            PaintBase(e.Graphics); int pad = Theme.Px(9);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(pad, 0, Width - pad * 3, Height), Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            float x = Width - pad - Theme.Px(8), y = Height / 2f - Theme.Px(2), s = Theme.Px(4);
            using (var p = new Pen(Theme.Muted, Theme.Px(1.5f))) e.Graphics.DrawLines(p, new[] { new PointF(x, y), new PointF(x + s, y + s), new PointF(x + 2 * s, y) });
        }
    }

    class Tick : CheckBox {
        bool hot;
        public Tick() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
            int s = Theme.Px(17); var r = new RectangleF(1, (Height - s) / 2f, s, s);
            if (Checked) {
                Theme.Fill(g, Theme.Text, r, Theme.Px(3));
                using (var p = new Pen(Parent.BackColor, Theme.Px(2))) g.DrawLines(p, new[] { new PointF(r.X + s * .24f, r.Y + s * .52f), new PointF(r.X + s * .43f, r.Y + s * .71f), new PointF(r.X + s * .77f, r.Y + s * .31f) });
            } else { if (hot) Theme.Fill(g, Theme.Control, r, Theme.Px(3)); Theme.Stroke(g, Theme.Muted, r, Theme.Px(3), Theme.Px(1.4f)); }
            var t = new Rectangle(s + Theme.Px(9), 0, Width - s - Theme.Px(9), Height);
            TextRenderer.DrawText(g, Text, Font, t, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues) Theme.Stroke(g, Theme.Focus, new RectangleF(1, 1, Width - 2, Height - 2), Theme.Px(3), Theme.Px(1.5f));
        }
    }

    class Slider : Control {
        int value; bool drag; public event EventHandler Moved, Released;
        public Slider() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true); TabStop = true; AccessibleRole = AccessibleRole.Slider; }
        public int Value { get { return value; } set { int v = Math.Max(0, Math.Min(100, value)); if (v == this.value) return; this.value = v; Invalidate(); if (Moved != null) Moved(this, EventArgs.Empty); } }
        void Done() { if (Released != null) Released(this, EventArgs.Empty); }
        int Knob { get { return Theme.Px(14); } }
        void At(int x) { Value = (int)Math.Round((x - Knob / 2f) * 100 / (Width - Knob)); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); drag = true; At(e.X); base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) At(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { if (drag) { drag = false; Done(); } base.OnMouseUp(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value -= 5; if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value += 5; base.OnKeyDown(e); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode >= Keys.Left && e.KeyCode <= Keys.Down) Done(); base.OnKeyUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = Knob, x = (Width - k) * value / 100f, y = Height / 2f, h = Theme.Px(4);
            Theme.Fill(g, Theme.Hover, new RectangleF(k / 2, y - h / 2, Width - k, h), h / 2);
            if (value > 0) Theme.Fill(g, Theme.Muted, new RectangleF(k / 2, y - h / 2, x, h), h / 2);
            using (var b = new SolidBrush(Theme.Text)) g.FillEllipse(b, x, y - k / 2, k - 1, k - 1);
            if (Focused && ShowFocusCues) using (var p = new Pen(Theme.Focus, Theme.Px(1.5f))) g.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
        }
    }
}
