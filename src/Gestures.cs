using System;
using System.Collections.Generic;
using System.Linq;

namespace ControllerScreenshot {
    // Turns the buttons of one controller into actions. Knows nothing about Windows, so the tests can drive it with a fake clock.
    //
    // A shortcut fires at once when nothing else could still be meant. Otherwise it waits: for a second press when the same
    // buttons are also used twice, for the release when they are also held or are part of a bigger combination.
    // Presses faster than a thumb can manage are a turbo button and do nothing.
    class Gestures {
        public const int Gap = 350, Fastest = 115, HoldTime = 700;

        class Chord {
            public ulong Set; public Act?[] Acts = new Act?[3]; public bool Nested;
            public bool Down, Turbo; public int Count; public long Last = -100000;
            public bool Simple { get { return !Nested && Acts[(int)How.Twice] == null && Acts[(int)How.Hold] == null; } }
        }

        readonly List<Chord> chords = new List<Chord>();
        public Action<Act> Fire = a => { };
        public Action Prepare = () => { };  // a press that may become a screenshot: take the picture now, decide later
        public Action Drop = () => { };     // it did not become one
        public Action Ignored = () => { };  // turbo or too many presses

        public Gestures(IEnumerable<Shortcut> shortcuts) {
            foreach (var s in shortcuts) {
                var c = chords.FirstOrDefault(x => x.Set == s.Set);
                if (c == null) chords.Add(c = new Chord { Set = s.Set, Down = true }); // buttons already held do not count
                c.Acts[(int)s.How] = s.Act;
            }
            foreach (var c in chords) c.Nested = chords.Any(o => Inside(c, o));
            chords.Sort((a, b) => Buttons.Count(b.Set).CompareTo(Buttons.Count(a.Set))); // bigger combinations first
        }
        static bool Inside(Chord small, Chord big) { return small != big && (small.Set & big.Set) == small.Set; }

        public bool Waiting { get { return chords.Any(c => c.Count > 0); } }

        // Call on every change, and regularly while Waiting
        public void Update(ulong state, long ms) {
            foreach (var c in chords) {
                bool down = (state & c.Set) == c.Set;
                if (down && !c.Down) Pressed(c, ms);
                c.Down = down;
                if (c.Count > 0) Decide(c, ms);
            }
        }
        void Pressed(Chord c, long ms) {
            foreach (var s in chords) if (Inside(s, c)) { if (s.Count > 0) Drop(); s.Count = 0; s.Turbo = false; }
            if (chords.Any(o => Inside(c, o) && o.Down)) return;
            bool fast = ms - c.Last < Fastest; c.Last = ms;
            if (c.Simple) { if (!fast) Fire(c.Acts[0].Value); return; }
            if (c.Count > 0 && fast) c.Turbo = true;
            if (++c.Count == 1 && c.Acts[0] == Act.Screenshot) Prepare();
        }
        void Decide(Chord c, long ms) {
            if (c.Down && c.Count == 1 && c.Acts[(int)How.Hold] != null) {
                if (ms - c.Last >= HoldTime) { c.Count = 0; Drop(); Fire(c.Acts[(int)How.Hold].Value); }
                return;
            }
            if (c.Down && c.Nested) return;
            if (c.Acts[(int)How.Twice] != null && ms - c.Last < Gap) return;
            int n = c.Count; bool turbo = c.Turbo; c.Count = 0; c.Turbo = false;
            if (turbo || n > 2) { Drop(); Ignored(); return; }
            var act = c.Acts[n - 1];
            if (n != 1 || act != Act.Screenshot) Drop();
            if (act != null) Fire(act.Value);
        }
    }
}
