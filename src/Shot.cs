using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ControllerScreenshot {
    // Takes the picture the same way Print Screen does: from the desktop, never from the game.
    static class Shot {
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref PT p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

        // The inside of the window in front, or the main monitor when there is none
        public static Rectangle Area(out string title) {
            IntPtr h = GetForegroundWindow(); var sb = new StringBuilder(200); GetWindowText(h, sb, 200); title = sb.ToString().Trim();
            Rectangle area = Rectangle.Empty; RECT r; var p = new PT();
            if (h != IntPtr.Zero && title != "" && !IsIconic(h) && GetClientRect(h, out r) && ClientToScreen(h, ref p))
                area = Rectangle.Intersect(new Rectangle(p.X, p.Y, r.R, r.B), SystemInformation.VirtualScreen);
            if (area.Width < 50 || area.Height < 50) { area = Screen.PrimaryScreen.Bounds; title = "Desktop"; }
            return area;
        }
        // A video stays on one monitor, so cut the window to the monitor that holds most of it
        public static Rectangle VideoArea(out string title) {
            var a = Area(out title); var m = Screen.FromRectangle(a).Bounds; a.Intersect(m);
            if (title == Program.AppName || a.Width < 200 || a.Height < 200) { a = m; title = "Desktop"; }
            return a;
        }
        public static string FileFor(string title, string folder, string ext) {
            Directory.CreateDirectory(folder);
            foreach (char c in Path.GetInvalidFileNameChars()) title = title.Replace(c, ' ');
            title = title.Trim(' ', '.'); if (title.Length > 80) title = title.Substring(0, 80).Trim();
            return Path.Combine(folder, title + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff", System.Globalization.CultureInfo.InvariantCulture) + ext);
        }
        public static Bitmap Take(out string title) {
            var area = Area(out title);
            var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb);
            try { using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy); }
            catch { bmp.Dispose(); throw; }
            return bmp;
        }
        public static bool IsBlack(Bitmap b) {
            for (int y = 0; y < 40; y++) for (int x = 0; x < 40; x++) {
                var c = b.GetPixel(x * (b.Width - 1) / 39, y * (b.Height - 1) / 39);
                if (c.R + c.G + c.B > 12) return false;
            }
            return true;
        }
        public static string Save(Bitmap b, string title, string folder) {
            string f = FileFor(title, folder, ".png");
            b.Save(f, ImageFormat.Png);
            if (new FileInfo(f).Length == 0) throw new IOException("The file is empty");
            return f;
        }
    }
}
