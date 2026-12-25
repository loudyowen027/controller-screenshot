using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

namespace ControllerScreenshot {
    class Pad {
        public string Name; public Family Family; public ulong State; public Gestures Gestures;
        public bool Used;                                     // a button was pressed at least once
        public bool Xbox; public int Slot;                    // read through XInput
        public ushort Vendor, Product;                        // read through Raw Input
        public IntPtr Descriptor; public int HatMin, HatMax = -1, HatLink, MaxUsages;
        public readonly Dictionary<byte, ulong> ByReport = new Dictionary<byte, ulong>();
    }

    // Reads every connected controller on one background thread: Xbox-type ones through XInput, all others through Raw Input.
    // Both keep working while a game is in front. Only controllers are registered, so keyboard and mouse input never arrives here.
    class Input : NativeWindow {
        [DllImport("xinput1_4.dll", EntryPoint = "#100")] static extern int XInputGetStateEx(int slot, out XState s); // same as XInputGetState, plus the Home button
        [StructLayout(LayoutKind.Sequential)] struct XState { public uint Packet; public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; public uint Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct RawDevice { public ushort Page, Usage; public int Flags; public IntPtr Window; }
        [StructLayout(LayoutKind.Sequential)] struct RawEntry { public IntPtr Device; public int Type; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RawDevice[] d, int n, int size);
        [DllImport("user32.dll")] static extern int GetRawInputDeviceList([Out] RawEntry[] list, ref int n, int size);
        [DllImport("user32.dll")] static extern int GetRawInputData(IntPtr raw, int command, byte[] data, ref int size, int headerSize);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetRawInputDeviceInfo(IntPtr device, int command, StringBuilder data, ref int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetRawInputDeviceInfo(IntPtr device, int command, byte[] data, ref int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetRawInputDeviceInfo(IntPtr device, int command, IntPtr data, ref int size);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr descriptor, [Out] ushort[] caps);
        [DllImport("hid.dll")] static extern int HidP_GetValueCaps(int type, byte[] caps, ref ushort n, IntPtr descriptor);
        [DllImport("hid.dll")] static extern int HidP_MaxUsageListLength(int type, ushort page, IntPtr descriptor);
        [DllImport("hid.dll")] static extern int HidP_GetUsagesEx(int type, ushort link, [Out] uint[] usages, ref int n, IntPtr descriptor, byte[] report, int length);
        [DllImport("hid.dll")] static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out int value, IntPtr descriptor, byte[] report, int length);
        [DllImport("hid.dll", CharSet = CharSet.Unicode)] static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder s, int bytes);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFile(string name, int access, int share, IntPtr security, int create, int flags, IntPtr template);
        const int HidOk = 0x110000;

        readonly Dictionary<IntPtr, Pad> hid = new Dictionary<IntPtr, Pad>();
        readonly Pad[] xbox = new Pad[4];
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Action<Action> post;
        readonly Control marshal = new Control();
        readonly int header = 8 + 2 * IntPtr.Size;
        byte[] buffer = new byte[1024], report = new byte[0];
        long nextScan;
        Pad active;
        Shortcut[] shortcuts = new Shortcut[0];
        bool learning; ulong best; readonly Dictionary<Pad, ulong> heldBefore = new Dictionary<Pad, ulong>();
        readonly long[] lastFire = { -10000, -10000 }; readonly Pad[] lastPad = new Pad[2];

        // All of these are raised through post, on the window's thread
        public Action<Act> Fired = a => { };
        public Action Prepare = () => { }, Drop = () => { }, Ignored = () => { };
        public Action<Pad, ulong> Changed = (p, state) => { };  // the controller to show and its buttons; null = none
        public Action<ulong, bool> Learned = (set, done) => { };

        Input(Action<Action> post) { this.post = post; }

        public static Input Start(Action<Action> post, Action<Input> setup) {
            Input input = null; var ready = new ManualResetEvent(false);
            var t = new Thread(() => {
                input = new Input(post); setup(input);
                input.CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // message-only window
                var force = input.marshal.Handle; ready.Set();
                input.Open(); Application.Run();
            }) { IsBackground = true, Name = "Controllers" };
            t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne();
            return input;
        }
        void Run(Action a) { marshal.BeginInvoke(a); }

        public void Use(IEnumerable<Shortcut> list) {
            var copy = list.ToArray();
            Run(() => { shortcuts = copy; foreach (var p in Pads()) Arm(p); });
        }
        // Reports the largest set of buttons held together once everything is released
        public void Learn() { Run(() => { learning = true; best = 0; heldBefore.Clear(); foreach (var p in Pads()) heldBefore[p] = p.State; }); }
        public void StopLearning() { Run(EndLearning); }
        void EndLearning() { learning = false; foreach (var p in Pads()) Arm(p); }

        IEnumerable<Pad> Pads() { return hid.Values.Concat(xbox).Where(p => p != null); }

        void Arm(Pad p) {
            var g = new Gestures(shortcuts);
            g.Fire = a => {
                // Steam and similar tools show one controller to Windows twice, so the same action from a second one is an echo
                long now = clock.ElapsedMilliseconds; int i = (int)a;
                if (lastPad[i] != p && now - lastFire[i] < 500) return;
                lastFire[i] = now; lastPad[i] = p; post(() => Fired(a));
            };
            g.Prepare = () => post(Prepare); g.Drop = () => post(Drop); g.Ignored = () => post(Ignored);
            p.Gestures = g; g.Update(p.State, clock.ElapsedMilliseconds);
        }

        void Open() {
            var d = new[] { 4, 5, 8 }.Select(u => new RawDevice { Page = 1, Usage = (ushort)u, Flags = 0x100 | 0x2000, Window = Handle }).ToArray(); // joystick, gamepad, multi-axis; background + plug events
            RegisterRawInputDevices(d, d.Length, Marshal.SizeOf(typeof(RawDevice)));
            int n = 0, size = Marshal.SizeOf(typeof(RawEntry)); GetRawInputDeviceList(null, ref n, size);
            var list = new RawEntry[n + 8]; n = list.Length; n = GetRawInputDeviceList(list, ref n, size);
            for (int i = 0; i < n; i++) if (list[i].Type == 2) Add(list[i].Device);
            timer.Tick += (s, e) => Tick(); Tick(); timer.Start(); ShowActive(null);
        }

        // ---- XInput: has no events, so it is polled. Empty slots are slow to ask, so they are only checked every 3 seconds.
        void Tick() {
            long now = clock.ElapsedMilliseconds; bool scan = now >= nextScan; if (scan) nextScan = now + 3000;
            for (int i = 0; i < 4; i++) {
                if (xbox[i] == null && !scan) continue;
                XState s;
                if (XInputGetStateEx(i, out s) != 0) { if (xbox[i] != null) { var gone = xbox[i]; xbox[i] = null; Removed(gone); } continue; }
                if (xbox[i] == null) { xbox[i] = new Pad { Name = "Xbox controller", Family = Family.Xbox, Xbox = true, Slot = i }; Added(xbox[i]); }
                SetState(xbox[i], Reports.XInput(s.Buttons, s.LT, s.RT));
            }
            foreach (var p in hid.Values) if (p.Gestures.Waiting) p.Gestures.Update(p.State, now);
            Pace();
        }
        void Pace() {
            int want = xbox.Any(p => p != null) || hid.Values.Any(p => p.Gestures.Waiting) ? 15 : 3000;
            if (timer.Interval != want) timer.Interval = want;
        }

        // ---- Raw Input
        protected override void WndProc(ref Message m) {
            if (m.Msg == 0xFF) try { Read(m.LParam); } catch (Exception e) { Debug.WriteLine(e); }
            if (m.Msg == 0xFE) {
                if (m.WParam.ToInt64() == 1) Add(m.LParam);
                else { Pad p; if (hid.TryGetValue(m.LParam, out p)) { hid.Remove(m.LParam); Removed(p); Marshal.FreeHGlobal(p.Descriptor); } }
                nextScan = 0; Tick(); // an Xbox controller may have come or gone as well
            }
            base.WndProc(ref m);
        }
        void Add(IntPtr device) {
            if (hid.ContainsKey(device)) return;
            var info = new byte[32]; info[0] = 32; int size = 32;
            if (GetRawInputDeviceInfo(device, 0x2000000B, info, ref size) <= 0 || BitConverter.ToInt32(info, 4) != 2) return;
            int page = BitConverter.ToUInt16(info, 20), usage = BitConverter.ToUInt16(info, 22);
            if (page != 1 || (usage != 4 && usage != 5 && usage != 8)) return;
            var sb = new StringBuilder(512); size = sb.Capacity; GetRawInputDeviceInfo(device, 0x20000007, sb, ref size); string path = sb.ToString();
            if (path.IndexOf("IG_", StringComparison.OrdinalIgnoreCase) >= 0) return; // the same controller is read through XInput

            var p = new Pad { Vendor = (ushort)BitConverter.ToInt32(info, 8), Product = (ushort)BitConverter.ToInt32(info, 12), Family = Family.Generic };
            size = 0; GetRawInputDeviceInfo(device, 0x20000005, IntPtr.Zero, ref size); if (size <= 0) return;
            p.Descriptor = Marshal.AllocHGlobal(size);
            if (GetRawInputDeviceInfo(device, 0x20000005, p.Descriptor, ref size) <= 0) { Marshal.FreeHGlobal(p.Descriptor); return; }
            p.MaxUsages = HidP_MaxUsageListLength(0, 0, p.Descriptor); FindHat(p);

            if (p.Vendor == 0x054C && new[] { 0x05C4, 0x09CC, 0x0BA0, 0x0CE6, 0x0DF2 }.Contains(p.Product)) {
                p.Family = Family.PlayStation; p.Name = DualSense(p) ? "DualSense" : "DualShock 4";
            } else if (p.Vendor == 0x057E && new[] { 0x2006, 0x2007, 0x2009 }.Contains(p.Product)) {
                p.Family = Family.Nintendo; p.Name = p.Product == 0x2009 ? "Switch Pro Controller" : "Joy-Con";
            } else {
                using (var h = CreateFile(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) { // no read or write access: only asks for the name
                    var name = new StringBuilder(128); if (!h.IsInvalid && HidD_GetProductString(h, name, 250)) p.Name = name.ToString().Trim();
                }
                if (string.IsNullOrEmpty(p.Name)) p.Name = "Game controller";
            }
            hid[device] = p; Added(p);
        }
        static bool DualSense(Pad p) { return p.Product == 0x0CE6 || p.Product == 0x0DF2; }

        static void FindHat(Pad p) {
            var caps = new ushort[32]; if (HidP_GetCaps(p.Descriptor, caps) != HidOk || caps[24] == 0) return;
            const int Size = 72; ushort n = caps[24]; var v = new byte[n * Size];
            if (HidP_GetValueCaps(0, v, ref n, p.Descriptor) != HidOk) return;
            for (int i = 0; i < n * Size; i += Size) {
                if (BitConverter.ToUInt16(v, i) != 1 || BitConverter.ToUInt16(v, i + 56) != 0x39) continue; // Generic Desktop, Hat switch
                p.HatLink = BitConverter.ToUInt16(v, i + 6); p.HatMin = BitConverter.ToInt32(v, i + 40); p.HatMax = BitConverter.ToInt32(v, i + 44); return;
            }
        }
        void Read(IntPtr raw) {
            int size = 0; GetRawInputData(raw, 0x10000003, null, ref size, header);
            if (size <= header + 8) return;
            if (buffer.Length < size) buffer = new byte[size];
            size = buffer.Length; if (GetRawInputData(raw, 0x10000003, buffer, ref size, header) <= 0) return;
            IntPtr device = new IntPtr(IntPtr.Size == 8 ? BitConverter.ToInt64(buffer, 8) : BitConverter.ToInt32(buffer, 8));
            Pad p; if (!hid.TryGetValue(device, out p)) return;
            int length = BitConverter.ToInt32(buffer, header), count = BitConverter.ToInt32(buffer, header + 4);
            if (report.Length != length) report = new byte[length];
            for (int i = 0; i < count; i++) {
                Buffer.BlockCopy(buffer, header + 8 + i * length, report, 0, length);
                ulong state;
                bool ok = p.Family == Family.Nintendo ? Reports.Switch(report, out state) : p.Family == Family.PlayStation ? Reports.PlayStation(report, DualSense(p), out state) : Described(p, out state);
                if (ok) SetState(p, state);
            }
        }
        // Any other controller: Windows decodes the report with the controller's own description
        bool Described(Pad p, out ulong state) {
            state = 0; if (report.Length == 0) return false;
            ulong now = 0; int n = p.MaxUsages; var list = new uint[Math.Max(1, n)];
            if (HidP_GetUsagesEx(0, 0, list, ref n, p.Descriptor, report, report.Length) != HidOk) n = 0;
            for (int i = 0; i < n; i++) now |= Reports.Usage((int)(list[i] >> 16), (int)(list[i] & 0xFFFF));
            int d;
            if (p.HatMax > p.HatMin && HidP_GetUsageValue(0, 1, (ushort)p.HatLink, 0x39, out d, p.Descriptor, report, report.Length) == HidOk && d >= p.HatMin && d <= p.HatMax)
                now |= Reports.Hat((d - p.HatMin) * (p.HatMax - p.HatMin == 3 ? 2 : 1));
            p.ByReport[report[0]] = now; // some controllers send Home in a report of its own
            foreach (ulong v in p.ByReport.Values) state |= v;
            return true;
        }

        // ---- both
        void Added(Pad p) { Arm(p); ShowActive(null); }
        void Removed(Pad p) {
            if (active == p) active = null;
            heldBefore.Remove(p);
            if (p.Gestures.Waiting) post(Drop);
            ShowActive(null);
        }
        void SetState(Pad p, ulong state) {
            bool changed = state != p.State; p.State = state;
            if (changed && state != 0) p.Used = true;
            if (learning) { if (changed) LearnFrom(p); }
            else if (changed || p.Gestures.Waiting) p.Gestures.Update(state, clock.ElapsedMilliseconds);
            if (changed) { ShowActive(state != 0 ? p : null); if (!p.Xbox) Pace(); }
        }
        void LearnFrom(Pad p) {
            ulong before; heldBefore.TryGetValue(p, out before); heldBefore[p] = before &= p.State; // stuck or already held buttons do not count
            ulong now = p.State & ~before;
            if (now != 0 && Buttons.Count(now) >= Buttons.Count(best)) { best = now; ulong b = best; post(() => Learned(b, false)); }
            if (now == 0 && best != 0) { ulong b = best; EndLearning(); post(() => Learned(b, true)); }
        }
        void ShowActive(Pad pressed) {
            if (pressed != null) active = pressed;
            // before the first press, prefer a controller that is certainly one: some keyboards and receivers call themselves a joystick
            if (active == null) active = Pads().OrderByDescending(p => p.Used).ThenBy(p => p.Family == Family.Generic).FirstOrDefault();
            Pad a = active; ulong s = a == null ? 0 : a.State; post(() => Changed(a, s));
        }
    }
}
