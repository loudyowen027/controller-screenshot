using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ControllerScreenshot {
    // Everything drawn by hand: button caps, the controller and the app icon
    static class Art {
        static readonly StringFormat Middle = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        public static void Letter(Graphics g, string s, float px, bool strong, Color c, RectangleF r) {
            using (var f = new Font(strong ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, Middle);
        }
        static Color FaceColor(int b, Family f, Color plain) {
            if (f == Family.Xbox) return Theme.Hex((Theme.Dark ? new[] { 0x7CC46B, 0xF0736A, 0x6FA8F0, 0xE8C04A } : new[] { 0x2E7D32, 0xB3261E, 0x1D5FB8, 0x7A5C00 })[b]);
            if (f == Family.PlayStation) return Theme.Hex((Theme.Dark ? new[] { 0x8FB4F0, 0xF0817A, 0xE39CCB, 0x6CCBB0 } : new[] { 0x2A5CAA, 0xB3261E, 0x9C3F7E, 0x0F766E })[b]);
            return plain;
        }
        // The letter or shape printed on one of the four face buttons
        public static void Face(Graphics g, int b, Family f, float cx, float cy, float size, Color plain, bool colour) {
            Color c = colour ? FaceColor(b, f, plain) : plain;
            if (f != Family.PlayStation) { Letter(g, Buttons.Name(b, f), size * .56f, true, c, new RectangleF(cx - size / 2, cy - size / 2, size, size)); return; }
            float s = size * .23f;
            using (var p = new Pen(c, Math.Max(1.3f, size * .075f))) {
                if (b == Buttons.South) { g.DrawLine(p, cx - s, cy - s, cx + s, cy + s); g.DrawLine(p, cx - s, cy + s, cx + s, cy - s); }
                if (b == Buttons.East) g.DrawEllipse(p, cx - s * 1.1f, cy - s * 1.1f, s * 2.2f, s * 2.2f);
                if (b == Buttons.West) g.DrawRectangle(p, cx - s, cy - s, s * 2, s * 2);
                if (b == Buttons.North) g.DrawPolygon(p, new[] { new PointF(cx, cy - s * 1.15f), new PointF(cx + s * 1.15f, cy + s * .8f), new PointF(cx - s * 1.15f, cy + s * .8f) });
            }
        }
        public static void House(Graphics g, float cx, float cy, float size, Color c) {
            float s = size / 2;
            using (var b = new SolidBrush(c)) g.FillPolygon(b, new[] { new PointF(cx, cy - s), new PointF(cx + s, cy - s * .05f), new PointF(cx + s * .68f, cy - s * .05f), new PointF(cx + s * .68f, cy + s * .85f),
                new PointF(cx + s * .2f, cy + s * .85f), new PointF(cx + s * .2f, cy + s * .25f), new PointF(cx - s * .2f, cy + s * .25f), new PointF(cx - s * .2f, cy + s * .85f),
                new PointF(cx - s * .68f, cy + s * .85f), new PointF(cx - s * .68f, cy - s * .05f), new PointF(cx - s, cy - s * .05f) });
        }

        // One button as a key cap. Returns the space it takes.
        public static float Cap(Graphics g, int b, Family f, float x, float y, float h, bool draw) {
            if (b <= Buttons.North) {
                if (draw) { using (var br = new SolidBrush(Theme.Control)) g.FillEllipse(br, x, y, h, h); Face(g, b, f, x + h / 2, y + h / 2, h, Theme.Text, true); }
                return h;
            }
            string s = b >= Buttons.Up && b <= Buttons.Right ? "D-pad " + Buttons.Name(b, f).ToLowerInvariant() : Buttons.Name(b, f);
            bool house = b == Buttons.Home && f != Family.PlayStation; float px = h * .48f, w;
            using (var font = new Font("Segoe UI Semibold", px, GraphicsUnit.Pixel)) w = g.MeasureString(s, font, 1000, StringFormat.GenericTypographic).Width;
            float icon = house ? h * .62f : 0, total = Math.Max(h * 1.25f, w + icon + h * .7f);
            if (draw) {
                Theme.Fill(g, Theme.Control, new RectangleF(x, y, total, h), h * .2f);
                if (house) House(g, x + h * .35f + h * .22f, y + h * .49f, h * .46f, Theme.Text);
                Letter(g, s, px, true, Theme.Text, new RectangleF(x + icon, y, total - (house ? icon * .75f : 0), h));
            }
            return total;
        }
        public static float Caps(Graphics g, ulong set, Family f, float x, float y, float h, bool draw) {
            float at = x; bool first = true;
            foreach (int b in Buttons.List(set)) {
                if (!first) { if (draw) Letter(g, "+", h * .5f, false, Theme.Muted, new RectangleF(at, y, h * .6f, h)); at += h * .6f; }
                at += Cap(g, b, f, at, y, h, draw); first = false;
            }
            return at - x;
        }

        // ---- App and tray icon: a controller inside the corner marks of a camera viewfinder
        public static Bitmap Icon(int size, Color pad, bool plate) {
            var bmp = new Bitmap(size, size); float u = size / 32f;
            using (var g = Graphics.FromImage(bmp)) {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                if (plate) Theme.Fill(g, Theme.Hex(0x24282B), new RectangleF(0, 0, size, size), 6 * u);
                float a = plate ? 5 * u : 1.6f * u, z = size - a, l = 6.5f * u;
                using (var p = new Pen(Theme.Hex(plate ? 0xEDEFF0 : 0x8E969B), Math.Max(1.3f, 2.2f * u))) {
                    g.DrawLines(p, new[] { new PointF(a, a + l), new PointF(a, a), new PointF(a + l, a) }); g.DrawLines(p, new[] { new PointF(z - l, a), new PointF(z, a), new PointF(z, a + l) });
                    g.DrawLines(p, new[] { new PointF(a, z - l), new PointF(a, z), new PointF(a + l, z) }); g.DrawLines(p, new[] { new PointF(z - l, z), new PointF(z, z), new PointF(z, z - l) });
                }
                float w = (plate ? 17 : 21) * u; var s = g.Save(); g.TranslateTransform(size / 2f, size / 2f + .3f * u); g.ScaleTransform(w / 380, w / 380); g.TranslateTransform(-230, -157);
                using (var body = Body()) using (var b = new SolidBrush(pad)) g.FillPath(b, body); g.Restore(s);
            }
            return bmp;
        }
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        public static Icon TrayIcon(Color pad) {
            using (var b = Icon(SystemInformation.SmallIconSize.Width, pad, false)) { IntPtr h = b.GetHicon(); try { using (var i = System.Drawing.Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); } }
        }

        // ---- Controller outline, in a 460 x 270 space
        public static GraphicsPath Body() {
            var p = new GraphicsPath();
            PointF[] left = { new PointF(230, 60), new PointF(205, 60), new PointF(190, 60), new PointF(172, 60), new PointF(158, 60), new PointF(152, 50), new PointF(132, 50),
                new PointF(98, 50), new PointF(80, 62), new PointF(68, 96), new PointF(52, 142), new PointF(40, 190), new PointF(42, 222), new PointF(44, 256), new PointF(74, 262), new PointF(96, 238),
                new PointF(114, 218), new PointF(126, 200), new PointF(152, 196), new PointF(178, 194), new PointF(204, 194), new PointF(230, 194) };
            p.AddBeziers(left);
            p.AddBeziers(left.Reverse().Select(q => new PointF(460 - q.X, q.Y)).ToArray());
            p.CloseFigure(); return p;
        }
    }

    // Shows the connected controller. Pressed buttons light up; buttons with a shortcut have a yellow outline.
    class ControllerView : Control {
        Family family; bool connected; ulong state, bound;
        public ControllerView() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); AccessibleRole = AccessibleRole.Graphic; AccessibleName = "Controller buttons"; }
        public void Show(Family f, bool on, ulong now, ulong shortcuts) {
            if (f == family && on == connected && now == state && shortcuts == bound) return;
            family = f; connected = on; state = now; bound = shortcuts; Invalidate();
        }
        Color FillOf(int b) { return On(b) ? Theme.Mark : Theme.Control; }
        bool On(int b) { return (state & Buttons.Bit(b)) != 0; }
        bool Bound(int b) { return (bound & Buttons.Bit(b)) != 0; }
        Color Ink(int b) { return On(b) ? Theme.Hex(0x1B1E20) : connected ? Theme.Text : Theme.Muted; }

        void Box(Graphics g, int b, float x, float y, float w, float h, float r, string label, float px = 12) {
            var a = new RectangleF(x, y, w, h); Theme.Fill(g, FillOf(b), a, r); Theme.Stroke(g, Bound(b) ? Theme.Mark : Theme.Line, a, r, Bound(b) ? 2.4f : 1.2f);
            if (label != null) Art.Letter(g, label, px, true, Ink(b), a);
        }
        void Round(Graphics g, int b, float cx, float cy, float d) {
            using (var br = new SolidBrush(FillOf(b))) g.FillEllipse(br, cx - d / 2, cy - d / 2, d, d);
            using (var p = new Pen(Bound(b) ? Theme.Mark : Theme.Line, Bound(b) ? 2.4f : 1.2f)) g.DrawEllipse(p, cx - d / 2, cy - d / 2, d, d);
        }
        void Stick(Graphics g, int b, float cx, float cy) { Round(g, b, cx, cy, 46); using (var p = new Pen(On(b) ? Theme.Hex(0x1B1E20) : Theme.Line, 1.2f)) g.DrawEllipse(p, cx - 15, cy - 15, 30, 30); }
        void DPad(Graphics g, float cx, float cy) {
            float a = 8, l = 23; // half width of an arm, its length
            using (var p = new GraphicsPath()) {
                p.AddPolygon(new[] { new PointF(cx - a, cy - l), new PointF(cx + a, cy - l), new PointF(cx + a, cy - a), new PointF(cx + l, cy - a), new PointF(cx + l, cy + a), new PointF(cx + a, cy + a),
                    new PointF(cx + a, cy + l), new PointF(cx - a, cy + l), new PointF(cx - a, cy + a), new PointF(cx - l, cy + a), new PointF(cx - l, cy - a), new PointF(cx - a, cy - a) });
                using (var b = new SolidBrush(Theme.Control)) g.FillPath(b, p);
                Action<int, float, float, float, float> arm = (b, x, y, w, h) => {
                    if (On(b)) using (var br = new SolidBrush(Theme.Mark)) g.FillRectangle(br, x, y, w, h);
                    if (Bound(b)) using (var pen = new Pen(Theme.Mark, 2.4f)) g.DrawRectangle(pen, x, y, w, h); };
                using (var pen = new Pen(Theme.Line, 1.2f)) g.DrawPath(pen, p);
                arm(Buttons.Up, cx - a, cy - l, 2 * a, l - a); arm(Buttons.Down, cx - a, cy + a, 2 * a, l - a); arm(Buttons.Left, cx - l, cy - a, l - a, 2 * a); arm(Buttons.Right, cx + a, cy - a, l - a, 2 * a);
            }
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float k = Math.Min(Width / 460f, Height / 270f); g.TranslateTransform((Width - 460 * k) / 2, (Height - 270 * k) / 2); g.ScaleTransform(k, k);
            if (connected && family == Family.Generic) { Grid(g); return; }
            var f = family;
            Box(g, Buttons.L2, 94, 4, 62, 20, 6, Buttons.Name(Buttons.L2, f)); Box(g, Buttons.R2, 304, 4, 62, 20, 6, Buttons.Name(Buttons.R2, f));
            Box(g, Buttons.L1, 84, 28, 82, 17, 6, Buttons.Name(Buttons.L1, f)); Box(g, Buttons.R1, 294, 28, 82, 17, 6, Buttons.Name(Buttons.R1, f));
            using (var body = Art.Body()) using (var b = new SolidBrush(Theme.Side)) using (var p = new Pen(Theme.Line, 1.6f)) { g.FillPath(b, body); g.DrawPath(p, body); }

            bool sony = f == Family.PlayStation;
            if (sony) { DPad(g, 124, 104); Stick(g, Buttons.L3, 178, 158); } else { Stick(g, Buttons.L3, 124, 104); DPad(g, 178, 156); }
            Stick(g, Buttons.R3, 282, 158);
            foreach (var q in new[] { new { B = Buttons.South, X = 336, Y = 128 }, new { B = Buttons.East, X = 361, Y = 103 }, new { B = Buttons.West, X = 311, Y = 103 }, new { B = Buttons.North, X = 336, Y = 78 } }) {
                Round(g, q.B, q.X, q.Y, 25); Art.Face(g, q.B, f, q.X, q.Y, 25, Ink(q.B), connected && !On(q.B));
            }
            if (sony) {
                Box(g, Buttons.Touchpad, 180, 68, 100, 48, 6, null); Box(g, Buttons.Back, 160, 72, 10, 20, 5, null); Box(g, Buttons.Start, 290, 72, 10, 20, 5, null);
                Round(g, Buttons.Home, 230, 134, 22); Art.Letter(g, "PS", 10, true, Ink(Buttons.Home), new RectangleF(218, 123, 24, 22));
                Box(g, Buttons.Mute, 220, 152, 20, 7, 3.5f, null);
            } else {
                Round(g, Buttons.Home, 230, 84, 28); Art.House(g, 230, 83, 13, Ink(Buttons.Home));
                Box(g, Buttons.Back, 186, 97, 24, 14, 7, f == Family.Nintendo ? "\u2212" : null, 13); Box(g, Buttons.Start, 250, 97, 24, 14, 7, f == Family.Nintendo ? "+" : null, 13);
                Box(g, Buttons.Capture, 222, 112, 16, 13, 3, null);
            }
        }
        // Controllers without a known layout: numbered buttons, plus the D-pad if it has one
        void Grid(Graphics g) {
            ulong seen = state | bound; int max = 16; foreach (int b in Buttons.List(seen)) if (b > Buttons.Numbered) max = Math.Max(max, b - Buttons.Numbered);
            int columns = max <= 16 ? 8 : max <= 24 ? 8 : 11, rows = (max + columns - 1) / columns; float d = Math.Min(38, Math.Min(330f / columns - 6, 200f / rows - 6)), step = d + 7;
            float x0 = 460 - columns * step, y0 = (270 - rows * step) / 2 + 3;
            DPad(g, 60, 135);
            for (int i = 0; i < max; i++) { int b = Buttons.Numbered + 1 + i; float cx = x0 + i % columns * step + d / 2, cy = y0 + i / columns * step + d / 2; Round(g, b, cx, cy, d); Art.Letter(g, (i + 1).ToString(), d * .38f, true, Ink(b), new RectangleF(cx - d / 2, cy - d / 2, d, d)); }
        }
    }
}
