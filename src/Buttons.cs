using System;
using System.Collections.Generic;
using System.Linq;

namespace ControllerScreenshot {
    enum Family { Xbox, PlayStation, Nintendo, Generic }

    // Every controller is translated to one 64-bit set. Known buttons are named by position, so a shortcut
    // made on one controller also works on another. Unknown controllers use Numbered + button number.
    static class Buttons {
        public const int South = 0, East = 1, West = 2, North = 3, L1 = 4, R1 = 5, L2 = 6, R2 = 7, Back = 8, Start = 9,
            L3 = 10, R3 = 11, Up = 12, Down = 13, Left = 14, Right = 15, Home = 16, Capture = 17, Touchpad = 18, Mute = 19,
            Paddle1 = 20, Paddle2 = 21, Numbered = 21, MaxNumber = 42;

        static readonly string[] Ids = { "South", "East", "West", "North", "L1", "R1", "L2", "R2", "Back", "Start", "L3", "R3",
            "Up", "Down", "Left", "Right", "Home", "Capture", "Touchpad", "Mute", "Paddle1", "Paddle2" };
        static readonly string[] Xbox = { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "View", "Menu", "LS", "RS" };
        static readonly string[] Sony = { "Cross", "Circle", "Square", "Triangle", "L1", "R1", "L2", "R2", "Share", "Options", "L3", "R3" };
        static readonly string[] Nintendo = { "B", "A", "Y", "X", "L", "R", "ZL", "ZR", "\u2212", "+", "LS", "RS" };

        public static ulong Bit(int button) { return 1UL << button; }
        public static ulong Number(int n) { return n >= 1 && n <= MaxNumber ? 1UL << (Numbered + n) : 0; }

        public static List<int> List(ulong set) {
            var r = new List<int>();
            // Home and Capture first, then the shoulder buttons: the order people say a combination in
            foreach (int b in new[] { Home, Capture, L1, R1, L2, R2 }) if ((set & Bit(b)) != 0) r.Add(b);
            for (int b = 0; b < 64; b++) if ((set & Bit(b)) != 0 && !r.Contains(b)) r.Add(b);
            return r;
        }
        public static int Count(ulong set) { int n = 0; for (; set != 0; set &= set - 1) n++; return n; }

        public static string Name(int b, Family f) {
            if (b > Numbered) return "Button " + (b - Numbered);
            if (b == Home) return f == Family.PlayStation ? "PS" : "Home";
            if (b <= R3) return (f == Family.PlayStation ? Sony : f == Family.Nintendo ? Nintendo : Xbox)[b];
            if (b >= Paddle1) return "Paddle " + (b - Paddle1 + 1);
            return Ids[b];
        }
        public static string Name(ulong set, Family f) { return string.Join(" + ", List(set).Select(b => Name(b, f))); }

        public static string Id(int b) { return b > Numbered ? "Button" + (b - Numbered) : Ids[b]; }
        public static ulong Parse(string id) {
            int i = Array.IndexOf(Ids, id), n; if (i >= 0) return Bit(i);
            return id.StartsWith("Button") && int.TryParse(id.Substring(6), out n) ? Number(n) : 0;
        }
    }

    enum Act { Screenshot, Record }
    enum How { Once, Twice, Hold }

    struct Shortcut {
        public Act Act; public ulong Set; public How How;
        public Shortcut(Act act, ulong set, How how) { Act = act; Set = set; How = how; }
        public override string ToString() { return Act + "=" + string.Join("+", Buttons.List(Set).Select(b => Buttons.Id(b))) + ":" + How; }
        public static bool TryParse(string line, out Shortcut s) {
            s = new Shortcut();
            string[] kv = line.Trim().Split('='); if (kv.Length != 2) return false;
            string[] v = kv[1].Split(':'); if (v.Length != 2) return false;
            if (!Enum.TryParse(kv[0], out s.Act) || !Enum.IsDefined(typeof(Act), s.Act)) return false;
            if (!Enum.TryParse(v[1], out s.How) || !Enum.IsDefined(typeof(How), s.How)) return false;
            foreach (string id in v[0].Split('+')) { ulong b = Buttons.Parse(id); if (b == 0) return false; s.Set |= b; }
            return true;
        }
    }
}
