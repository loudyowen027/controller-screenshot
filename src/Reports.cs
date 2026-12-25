using System;
using B = ControllerScreenshot.Buttons;

namespace ControllerScreenshot {
    // Button bits of controllers whose own HID description is incomplete or changes once a game talks to them.
    // Every method returns false for a report that carries no buttons.
    static class Reports {
        static ulong If(int value, int bit, int button) { return (value & bit) != 0 ? B.Bit(button) : 0; }

        // 0 = up, then clockwise in eighths. Anything else is centred.
        public static ulong Hat(int d) {
            ulong r = 0;
            if (d == 7 || d == 0 || d == 1) r |= B.Bit(B.Up);
            if (d >= 1 && d <= 3) r |= B.Bit(B.Right);
            if (d >= 3 && d <= 5) r |= B.Bit(B.Down);
            if (d >= 5 && d <= 7) r |= B.Bit(B.Left);
            return r;
        }

        // XInput, including the Home bit that the documented call leaves out
        public static ulong XInput(int b, int leftTrigger, int rightTrigger) {
            return If(b, 0x1, B.Up) | If(b, 0x2, B.Down) | If(b, 0x4, B.Left) | If(b, 0x8, B.Right) | If(b, 0x10, B.Start) | If(b, 0x20, B.Back)
                | If(b, 0x40, B.L3) | If(b, 0x80, B.R3) | If(b, 0x100, B.L1) | If(b, 0x200, B.R1) | If(b, 0x400, B.Home)
                | If(b, 0x1000, B.South) | If(b, 0x2000, B.East) | If(b, 0x4000, B.West) | If(b, 0x8000, B.North)
                | (leftTrigger > 100 ? B.Bit(B.L2) : 0) | (rightTrigger > 100 ? B.Bit(B.R2) : 0);
        }

        // Switch Pro Controller, Joy-Con, and the many controllers that imitate them
        public static bool Switch(byte[] r, out ulong b) {
            b = 0;
            if (r.Length > 3 && r[0] == 0x3F) { // before a game or Steam sets it up
                int f = r[1], s = r[2];
                b = If(f, 0x01, B.South) | If(f, 0x02, B.East) | If(f, 0x04, B.West) | If(f, 0x08, B.North)
                    | If(f, 0x10, B.L1) | If(f, 0x20, B.R1) | If(f, 0x40, B.L2) | If(f, 0x80, B.R2)
                    | If(s, 0x01, B.Back) | If(s, 0x02, B.Start) | If(s, 0x04, B.L3) | If(s, 0x08, B.R3) | If(s, 0x10, B.Home) | If(s, 0x20, B.Capture)
                    | Hat(r[3]);
                return true;
            }
            if (r.Length > 5 && r[0] == 0x30) { // afterwards
                int x = r[3], s = r[4], l = r[5];
                b = If(x, 0x01, B.West) | If(x, 0x02, B.North) | If(x, 0x04, B.South) | If(x, 0x08, B.East) | If(x, 0x40, B.R1) | If(x, 0x80, B.R2)
                    | If(s, 0x01, B.Back) | If(s, 0x02, B.Start) | If(s, 0x04, B.R3) | If(s, 0x08, B.L3) | If(s, 0x10, B.Home) | If(s, 0x20, B.Capture)
                    | If(l, 0x01, B.Down) | If(l, 0x02, B.Up) | If(l, 0x04, B.Right) | If(l, 0x08, B.Left) | If(l, 0x40, B.L1) | If(l, 0x80, B.L2);
                return true;
            }
            return false;
        }

        // DualShock 4 (dualSense = false) and DualSense. Each has a basic and an extended report; the extended one
        // starts over Bluetooth when a game asks for it.
        public static bool PlayStation(byte[] r, bool dualSense, out ulong b) {
            b = 0; int at;
            if (r.Length < 10) return false;
            if (!dualSense) { if (r[0] == 0x01) at = 5; else if (r[0] == 0x11) at = 7; else return false; }
            else if (r[0] == 0x01) at = r.Length == 64 ? 8 : 5; // 64 bytes = USB
            else if (r[0] == 0x31) at = 9; else return false;
            if (r.Length < at + 3) return false;
            int f = r[at], s = r[at + 1], e = r[at + 2];
            b = Hat(f & 15) | If(f, 0x10, B.West) | If(f, 0x20, B.South) | If(f, 0x40, B.East) | If(f, 0x80, B.North)
                | If(s, 0x01, B.L1) | If(s, 0x02, B.R1) | If(s, 0x04, B.L2) | If(s, 0x08, B.R2) | If(s, 0x10, B.Back) | If(s, 0x20, B.Start)
                | If(s, 0x40, B.L3) | If(s, 0x80, B.R3) | If(e, 0x01, B.Home) | If(e, 0x02, B.Touchpad);
            // on the other reports these bits are a counter
            if (dualSense && at != 5) b |= If(e, 0x04, B.Mute) | If(e, 0x40, B.Paddle1) | If(e, 0x80, B.Paddle2);
            return true;
        }

        // One pressed usage from a controller described by its own HID descriptor
        public static ulong Usage(int page, int usage) {
            if (page == 9) return B.Number(usage);
            if (page == 1) switch (usage) {
                case 0x85: return B.Bit(B.Home);
                case 0x90: return B.Bit(B.Up); case 0x91: return B.Bit(B.Down); case 0x92: return B.Bit(B.Right); case 0x93: return B.Bit(B.Left);
            }
            if (page == 0x0C) switch (usage) {
                case 0x223: return B.Bit(B.Home); case 0x224: return B.Bit(B.Back); case 0xB2: return B.Bit(B.Capture);
            }
            return 0;
        }
    }
}
