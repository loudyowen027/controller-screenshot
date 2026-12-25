using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ControllerScreenshot {
    static class Cue {
        static SoundPlayer player; // kept so the sound is not collected while playing
        // Short fading tones built in memory, so the loudness is ours and not the Windows sound scheme's
        public static byte[] Wav(int volume, bool ok) { return Wav(volume, ok ? 130 : 260, ok ? new[] { 880, 880, 1320, 1320, 1320 } : new[] { 330, 220 }); }
        public static byte[] Wav(int volume, int ms, int[] tones) {
            const int rate = 44100; int n = rate * ms / 1000;
            var m = new MemoryStream(); var w = new BinaryWriter(m);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
            double peak = 32767 * 0.5 * Math.Pow(Math.Max(0, Math.Min(100, volume)) / 100.0, 2), phase = 0;
            for (int i = 0; i < n; i++) {
                double t = (double)i / n, hz = tones[i * tones.Length / n];
                phase += 2 * Math.PI * hz / rate;
                w.Write((short)(peak * Math.Sin(phase) * Math.Min(1, i / 200.0) * (1 - t) * (1 - t)));
            }
            return m.ToArray();
        }
        public static void Play(int volume, bool ok) { Play(volume, Wav(volume, ok)); }
        public static void Video(int volume, bool start) { Play(volume, Wav(volume, 420, start ? new[] { 660, 880, 1320 } : new[] { 1320, 880, 660 })); }
        static void Play(int volume, byte[] wav) {
            if (volume <= 0) return;
            try { player = new SoundPlayer(new MemoryStream(wav)); player.Play(); } catch { } // no audio device: the shot still counts
        }
    }

    // Small red dot that fades in and out while recording. Clicks pass through it, and Windows leaves it out of photos and videos.
    class Dot : Form {
        [StructLayout(LayoutKind.Sequential)] struct XY { public int X, Y; }
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint mode);
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, ref XY pos, ref XY size, IntPtr dc, ref XY src, int key, ref int blend, int flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        const int Side = 18; const double Period = 2.6;
        readonly Timer timer = new Timer { Interval = 50 }; readonly Stopwatch time = Stopwatch.StartNew();
        IntPtr dc, bitmap, old; public readonly bool Hidden;
        protected override bool ShowWithoutActivation { get { return true; } }
        // topmost, click-through, no taskbar or Alt+Tab entry, never takes focus from the game
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08080000 | 0x20 | 0x80 | 0x8; return c; } }
        public static int Alpha(double seconds) { return (int)(140 - 115 * Math.Cos(2 * Math.PI * seconds / Period)); }
        public Dot(Rectangle area) {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Bounds = new Rectangle(area.X + 14, area.Y + 14, Side, Side);
            using (var b = new Bitmap(Side, Side, PixelFormat.Format32bppPArgb)) {
                using (var g = Graphics.FromImage(b)) using (var edge = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) using (var fill = new SolidBrush(Color.FromArgb(235, 35, 35))) {
                    g.SmoothingMode = SmoothingMode.AntiAlias; g.FillEllipse(edge, 0.5f, 0.5f, Side - 2, Side - 2); g.FillEllipse(fill, 2.5f, 2.5f, Side - 6, Side - 6);
                }
                bitmap = b.GetHbitmap(Color.FromArgb(0));
            }
            dc = CreateCompatibleDC(IntPtr.Zero); old = SelectObject(dc, bitmap);
            Hidden = SetWindowDisplayAffinity(Handle, 0x11); // WDA_EXCLUDEFROMCAPTURE
            Draw(); timer.Tick += (s, e) => Draw(); timer.Start();
        }
        void Draw() {
            var pos = new XY { X = Left, Y = Top }; var size = new XY { X = Side, Y = Side }; var src = new XY(); int blend = (Alpha(time.Elapsed.TotalSeconds) << 16) | (1 << 24);
            UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, dc, ref src, 0, ref blend, 2);
        }
        protected override void Dispose(bool all) {
            timer.Dispose();
            if (dc != IntPtr.Zero) { SelectObject(dc, old); DeleteObject(bitmap); DeleteDC(dc); dc = IntPtr.Zero; }
            base.Dispose(all);
        }
    }

    static class Toast {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] class Data {
            public int Size = Marshal.SizeOf(typeof(Data)); public IntPtr Window; public int Id, Flags = 0x10, Message; public IntPtr Icon; // 0x10 = NIF_INFO
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip = "";
            public int State, StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info = "";
            public int Timeout;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title = "";
            public int InfoFlags; public Guid Item; public IntPtr BalloonIcon;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int message, [In] Data d);
        // NotifyIcon.ShowBalloonTip cannot turn the Windows sound off, so send the same request with NIIF_NOSOUND (0x10)
        public static bool Show(NotifyIcon icon, string title, string text, bool error) {
            try {
                var f = BindingFlags.NonPublic | BindingFlags.Instance; var type = typeof(NotifyIcon);
                var d = new Data { Window = ((NativeWindow)type.GetField("window", f).GetValue(icon)).Handle, Id = (int)type.GetField("id", f).GetValue(icon),
                    Title = title.Length > 63 ? title.Substring(0, 63) : title, Info = text.Length > 255 ? text.Substring(0, 255) : text, InfoFlags = 0x10 | (error ? 3 : 0) };
                return Shell_NotifyIcon(1, d);
            } catch { return false; }
        }
    }
}
