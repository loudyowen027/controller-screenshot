using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ControllerScreenshot {
    static class Tests {
        static int failed;
        static void Check(string name, bool ok) { if (!ok) failed++; Console.WriteLine((ok ? "ok    " : "FAIL  ") + name); }
        static ulong B(params int[] b) { return b.Aggregate(0UL, (a, x) => a | Buttons.Bit(x)); }

        // Plays "time:buttons" steps against a fake clock and returns what happened, e.g. "Prepare Screenshot"
        static string Play(Shortcut[] shortcuts, params object[] steps) {
            var log = new List<string>(); var g = new Gestures(shortcuts);
            g.Fire = a => log.Add(a.ToString()); g.Prepare = () => log.Add("Prepare"); g.Drop = () => log.Add("Drop"); g.Ignored = () => log.Add("Ignored");
            ulong state = 0; int next = 0; g.Update(0, 0);
            for (int t = 5; t < 20000; t += 5) {
                while (next < steps.Length && (int)steps[next] <= t) { state = (ulong)steps[next + 1]; next += 2; g.Update(state, t); }
                g.Update(state, t);
                if (next >= steps.Length && !g.Waiting && state == 0) break;
            }
            return string.Join(" ", log);
        }
        static object[] Taps(ulong set, int every, int count) { var r = new List<object>(); for (int i = 0; i < count; i++) { r.Add(100 + i * every); r.Add(set); r.Add(100 + i * every + every / 2); r.Add(0UL); } return r.ToArray(); }

        static void GestureTests() {
            ulong home = B(Buttons.Home), cap = B(Buttons.Capture), start = B(Buttons.Start), lb = B(Buttons.L1), a = B(Buttons.South);
            var normal = Settings.Defaults().ToArray();
            Check("Home once = screenshot", Play(normal, Taps(home, 200, 1)) == "Prepare Screenshot");
            Check("Home twice = record, for gaps of 130, 200 and 330 ms", new[] { 130, 200, 330 }.All(ms => Play(normal, Taps(home, ms, 2)) == "Prepare Drop Record"));
            Check("Home twice slowly = two screenshots", Play(normal, Taps(home, 600, 2)) == "Prepare Screenshot Prepare Screenshot");
            Check("Capture fires at once, without waiting", Play(normal, 100, cap) == "Screenshot");
            Check("Other buttons do nothing", Play(normal, Taps(a | lb, 300, 3)) == "");
            Check("Home works while other buttons are held", Play(normal, 50, lb, 100, lb | home, 200, lb, 900, 0UL) == "Prepare Screenshot");
            bool turbo = true; foreach (int hz in new[] { 4, 5, 8, 10, 12, 15, 20, 30 }) for (int n = hz < 10 ? 3 : 2; n < 40; n++) { string r = Play(normal, Taps(home, 1000 / hz, n)); turbo &= r == "Prepare Drop Ignored"; }
            Check("A turbo button at 4 to 30 presses per second is ignored", turbo);
            Check("Turbo on a simple shortcut fires once", Play(normal, Taps(cap, 60, 20)) == "Screenshot");

            var hold = new[] { new Shortcut(Act.Screenshot, home, How.Once), new Shortcut(Act.Record, home, How.Hold) };
            Check("Hold = record", Play(hold, 100, home, 1500, 0UL) == "Prepare Drop Record");
            Check("Short press with a hold shortcut = screenshot", Play(hold, 100, home, 300, 0UL) == "Prepare Screenshot");
            var all = hold.Concat(new[] { new Shortcut(Act.Screenshot, home, How.Twice) }).ToArray();
            Check("Hold still works next to once and twice", Play(all, 100, home, 1500, 0UL) == "Prepare Drop Record" && Play(all, Taps(home, 200, 2)) == "Prepare Drop Screenshot");

            var combo = new[] { new Shortcut(Act.Screenshot, home, How.Once), new Shortcut(Act.Record, home | start, How.Once) };
            Check("A combination wins over its own buttons", Play(combo, 100, home, 160, home | start, 260, home, 320, 0UL) == "Prepare Drop Record");
            Check("... in the other order too", Play(combo, 100, start, 160, home | start, 260, home, 320, 0UL) == "Record");
            Check("... and one button alone still works", Play(combo, 100, home, 200, 0UL) == "Prepare Screenshot");
            var three = new[] { new Shortcut(Act.Record, lb | start | a, How.Once) };
            Check("All buttons of a combination are needed", Play(three, 100, lb | start, 300, 0UL) == "" && Play(three, 100, lb, 150, lb | a, 180, lb | a | start, 300, 0UL) == "Record");

            var held = new Gestures(normal); int fired = 0; held.Fire = x => fired++; held.Update(cap, 10); held.Update(cap, 20); int whileHeld = fired; held.Update(0, 200); held.Update(cap, 400);
            Check("A button already held when shortcuts change does not fire", whileHeld == 0 && fired == 1);
        }
        static byte[] Report(int size, params int[] pairs) { var r = new byte[size]; for (int i = 0; i < pairs.Length; i += 2) r[pairs[i]] = (byte)pairs[i + 1]; return r; }
        static bool Is(Func<byte[], ulong?> read, byte[] r, params int[] buttons) { return read(r) == B(buttons); }

        static void ReportTests() {
            Func<byte[], ulong?> sw = r => { ulong b; return Reports.Switch(r, out b) ? b : (ulong?)null; };
            Check("Switch basic report", Is(sw, Report(12, 0, 0x3F, 2, 0x20, 3, 0x0F), Buttons.Capture) && Is(sw, Report(12, 0, 0x3F, 2, 0x10, 3, 8), Buttons.Home) && Is(sw, Report(12, 0, 0x3F, 1, 0x02, 3, 8), Buttons.East) && Is(sw, Report(12, 0, 0x3F, 3, 2), Buttons.Right));
            Check("Switch full report", Is(sw, Report(49, 0, 0x30, 1, 1, 2, 0x8E, 4, 0x20), Buttons.Capture) && Is(sw, Report(49, 0, 0x30, 3, 0x08, 4, 0x10, 5, 0x41), Buttons.East, Buttons.Home, Buttons.L1, Buttons.Down));
            Check("Switch reports without buttons are skipped", sw(Report(49, 0, 0x21, 2, 0x20, 4, 0x20)) == null);
            Func<byte[], ulong?> ds4 = r => { ulong b; return Reports.PlayStation(r, false, out b) ? b : (ulong?)null; }, ds5 = r => { ulong b; return Reports.PlayStation(r, true, out b) ? b : (ulong?)null; };
            Check("DualShock 4, USB and Bluetooth", Is(ds4, Report(64, 0, 1, 5, 0x28, 6, 0x10, 7, 0x01), Buttons.South, Buttons.Back, Buttons.Home) && Is(ds4, Report(547, 0, 0x11, 7, 0x08, 8, 0, 9, 0x02), Buttons.Touchpad));
            Check("DualShock 4 counter bits are not buttons", Is(ds4, Report(64, 0, 1, 5, 8, 7, 0xFC)));
            Check("DualSense, USB and both Bluetooth reports", Is(ds5, Report(64, 0, 1, 8, 0x08, 9, 0x20, 10, 0x05), Buttons.Start, Buttons.Home, Buttons.Mute) && Is(ds5, Report(78, 0, 0x31, 9, 0x82, 11, 0x01), Buttons.North, Buttons.Right, Buttons.Home) && Is(ds5, Report(78, 0, 1, 5, 0x18, 7, 0x01), Buttons.West, Buttons.Home));
            Check("XInput", Reports.XInput(0x0400, 0, 0) == B(Buttons.Home) && Reports.XInput(0x1001, 255, 20) == B(Buttons.South, Buttons.Up, Buttons.L2));
            Check("Described controllers", Reports.Usage(9, 1) == Buttons.Number(1) && Reports.Usage(9, 42) == 1UL << 63 && Reports.Usage(9, 43) == 0 && Reports.Usage(0x0C, 0x223) == B(Buttons.Home) && Reports.Usage(1, 0x30) == 0);
            Check("D-pad", Reports.Hat(1) == B(Buttons.Up, Buttons.Right) && Reports.Hat(7) == B(Buttons.Up, Buttons.Left) && Reports.Hat(8) == 0 && Reports.Hat(15) == 0);
        }
        static void SettingsTests() {
            string dir = Path.Combine(Path.GetTempPath(), "ControllerScreenshotTest" + Process.GetCurrentProcess().Id), file = Path.Combine(dir, "settings.ini");
            try {
                var s = Settings.Load(file); Check("First run uses the defaults", s.Shortcuts.Count == 3 && s.Volume == 30);
                s.Volume = 55; s.Folder = @"D:\My = Captures"; s.Shortcuts = new List<Shortcut> { new Shortcut(Act.Record, B(Buttons.L1, Buttons.South) | Buttons.Number(12), How.Hold) }; s.Save();
                var t = Settings.Load(file); Check("Settings survive a restart", t.Volume == 55 && t.Folder == s.Folder && t.Shortcuts.Count == 1 && t.Shortcuts[0].Equals(s.Shortcuts[0]));
                s.Shortcuts.Clear(); s.Save(); Check("Having no shortcuts is remembered", Settings.Load(file).Shortcuts.Count == 0);
                File.WriteAllLines(file, new[] { "Volume=9999", "Fps=7", "Folder=relative", "Record=Nonsense:Once", "Record=Home:7", "=", "Screenshot=Home:Once", "Record=Home:Once" });
                var bad = Settings.Load(file); Check("A damaged file is harmless", bad.Volume == 100 && bad.Fps == 60 && bad.Folder == Settings.DefaultFolder && bad.Shortcuts.Count == 3);
                using (var b = new Bitmap(100, 100)) { string f = Shot.Save(b, "Game: test/1", dir); Check("File names are cleaned", File.Exists(f) && Path.GetFileName(f).StartsWith("Game  test 1 ")); Check("A black picture is noticed", Shot.IsBlack(b)); }
            } finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            for (int b = 0; b < 64; b++) if (Buttons.Parse(Buttons.Id(b)) != Buttons.Bit(b)) Check("Button name " + b, false);
            Check("The user name is not shown in paths", Settings.Short(Settings.DefaultFolder) == @"Videos\Controller Screenshot");
            Func<byte[], int> peak = w => { int m = 0; for (int i = 44; i + 1 < w.Length; i += 2) m = Math.Max(m, Math.Abs((int)BitConverter.ToInt16(w, i))); return m; };
            Check("Volume 0 is silent and louder settings are louder", peak(Cue.Wav(0, true)) == 0 && peak(Cue.Wav(30, true)) > 0 && peak(Cue.Wav(30, true)) < peak(Cue.Wav(100, true)));
        }
        // Tests.exe record file.mp4 seconds fps Mbps: records the main monitor and reports how it went
        static int Record(string[] a) {
            var w = Stopwatch.StartNew(); var r = new Recorder(Screen.PrimaryScreen.Bounds, a[1], int.Parse(a[3]), int.Parse(a[4]), x => { }); r.Wait(int.Parse(a[2]) * 1000); r.Stop(); bool done = r.Wait(20000);
            Console.WriteLine("done={0} error={1} sound error={2} note={3} seconds={4} frames={5} late={6} dropped={7} lost={8} loudest={9:0.000}", done, r.Error, r.AudioError, r.Note, r.Seconds, r.Written, r.Late, r.Dropped, r.Lost, r.Loudest);
            return done && r.Error == null ? 0 : 1;
        }
        [STAThread] static int Main(string[] a) {
            if (a.Length == 5 && a[0] == "record") return Record(a);
            GestureTests(); ReportTests(); SettingsTests();
            Console.WriteLine(failed == 0 ? "All tests passed" : failed + " failed"); return failed == 0 ? 0 : 1;
        }
    }
}
