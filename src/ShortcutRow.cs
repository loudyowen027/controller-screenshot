using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ControllerScreenshot {
    // One line: the buttons, how to press them, Change, and remove
    class ShortcutRow : Control {
        class Caps : Control {
            public ulong Set; public Family Family; public bool Listening;
            public Caps() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
            protected override void OnPaint(PaintEventArgs e) {
                var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                if (Listening) Theme.Stroke(g, Theme.Mark, new RectangleF(1, 1, Width - 3, Height - 3), Theme.Px(5), Theme.Px(2));
                float x = Listening ? Theme.Px(6) : 0, room = Width - 2 * x - 2;
                if (Set == 0) { TextRenderer.DrawText(g, "Press the buttons", Font, new Rectangle((int)x + Theme.Px(2), 0, Width, Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); return; }
                float h = Theme.Px(Listening ? 22 : 28), w = Art.Caps(g, Set, Family, 0, 0, h, false); if (w > room) h *= room / w; // long combinations shrink to fit
                Art.Caps(g, Set, Family, x, (Height - h) / 2, h, true);
            }
        }
        readonly Caps caps = new Caps(); public readonly Picker How = new Picker(); public readonly FlatButton Change = new FlatButton { Text = "Change" }, Remove = new FlatButton { Text = "\u00D7", Look = Look.Quiet, AccessibleName = "Remove shortcut" };

        public ShortcutRow() { SetStyle(ControlStyles.ContainerControl, true); How.SetItems(0, "Press once", "Press twice", "Hold"); How.AccessibleName = "How to press"; Controls.AddRange(new Control[] { caps, How, Change, Remove }); }
        public void Show(ulong set, How how, Family f, bool listening) {
            caps.Set = set; caps.Family = f; caps.Listening = listening; caps.AccessibleName = Buttons.Name(set, f); caps.Invalidate();
            How.Index = (int)how; How.Visible = Remove.Visible = !listening; Change.Text = listening ? "Cancel" : "Change";
        }
        public void Arrange() {
            int h = Height, gap = Theme.Px(8), x = Width; Remove.SetBounds(x -= Theme.Px(28), 0, Theme.Px(28), h); Change.SetBounds(x -= Theme.Px(76) + Theme.Px(2), 0, Theme.Px(76), h);
            How.SetBounds(x -= Theme.Px(116) + gap, 0, Theme.Px(116), h); caps.SetBounds(0, 0, x - gap, h);
        }
    }

    class Preview : Control {
        Image image; public Preview() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); AccessibleName = "Last screenshot"; }
        public Image Image { set { var old = image; image = value; if (old != null) old.Dispose(); Cursor = value == null ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e) {
            var g = e.Graphics; g.Clear(Theme.Back);
            if (image == null) { TextRenderer.DrawText(g, "Your latest screenshot appears here", Font, ClientRectangle, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
            float k = Math.Min((float)Width / image.Width, (float)Height / image.Height); int w = (int)Math.Round(image.Width * k), h = (int)Math.Round(image.Height * k);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(image, new Rectangle((Width - w) / 2, (Height - h) / 2, w, h));
        }
    }
}
