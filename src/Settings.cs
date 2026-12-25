using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ControllerScreenshot {
    class Settings {
        public static readonly int[] Rates = { 30, 60 }, Bitrates = { 15, 30, 50, 80 };
        public const int MaxPerAct = 3;

        public string Folder = DefaultFolder; public int Volume = 30, Mbps = 30, Fps = 60; public bool Notify = true, Dot = true;
        public List<Shortcut> Shortcuts = Defaults();
        string path;

        public static string DefaultFolder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), Program.AppName); } }
        public static string DefaultPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ControllerScreenshot", "settings.ini"); } }
        public static List<Shortcut> Defaults() {
            return new List<Shortcut> {
                new Shortcut(Act.Screenshot, Buttons.Bit(Buttons.Home), How.Once),
                new Shortcut(Act.Screenshot, Buttons.Bit(Buttons.Capture), How.Once),
                new Shortcut(Act.Record, Buttons.Bit(Buttons.Home), How.Twice) };
        }

        public static Settings Load(string path) {
            var s = new Settings { path = path }; string[] lines;
            try { lines = File.ReadAllLines(path); } catch { return s; } // first run
            var found = new List<Shortcut>();
            foreach (string line in lines) {
                int eq = line.IndexOf('='); if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim(); int n; bool number = int.TryParse(value, out n);
                Shortcut c;
                if (key == "Folder" && Path.IsPathRooted(value)) s.Folder = value;
                else if (key == "Volume" && number) s.Volume = Math.Max(0, Math.Min(100, n));
                else if (key == "Mbps" && Bitrates.Contains(n)) s.Mbps = n;
                else if (key == "Fps" && Rates.Contains(n)) s.Fps = n;
                else if (key == "Notify") s.Notify = value != "0";
                else if (key == "Dot") s.Dot = value != "0";
                else if (Shortcut.TryParse(line, out c) && !found.Any(f => f.Set == c.Set && f.How == c.How) && found.Count(f => f.Act == c.Act) < MaxPerAct) found.Add(c);
            }
            if (lines.Contains("Shortcuts=1")) s.Shortcuts = found; // an empty list is a choice too
            return s;
        }
        public void Save() {
            var lines = new List<string> { "Folder=" + Folder, "Volume=" + Volume, "Mbps=" + Mbps, "Fps=" + Fps, "Notify=" + (Notify ? 1 : 0), "Dot=" + (Dot ? 1 : 0), "Shortcuts=1" };
            lines.AddRange(Shortcuts.Select(c => c.ToString()));
            Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllLines(path, lines);
        }

        // The chosen folder, or the default one while its drive is missing: a capture is never lost
        public string UsableFolder() {
            try { Directory.CreateDirectory(Folder); return Folder; }
            catch { Directory.CreateDirectory(DefaultFolder); return DefaultFolder; }
        }
        // Path as shown in the window, without the user name
        public static string Short(string folder) {
            foreach (var place in new[] { new { P = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), N = "Videos" }, new { P = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), N = "Pictures" },
                new { P = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), N = "Home" } })
                if (place.P != "" && (folder + "\\").StartsWith(place.P + "\\", StringComparison.OrdinalIgnoreCase)) return place.N + folder.Substring(place.P.Length);
            return folder;
        }
    }
}
