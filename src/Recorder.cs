using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace ControllerScreenshot {
    // Media Foundation keys and formats, named as in mfapi.h without the MF_ prefixes
    static class Mf {
        const string Tail = "-0000-0010-8000-00AA00389B71";
        public const string Video = "73646976" + Tail, Audio = "73647561" + Tail, H264 = "34363248" + Tail, Rgb32 = "00000015" + Tail, Aac = "00001610" + Tail, Pcm = "00000001" + Tail;
        public const string
            MajorType = "48eba18e-f8c9-4687-bf11-0a74c9f96a8f",
            Subtype = "f7e34c9a-42e8-4714-b74b-cb29d72c35e5",
            FrameSize = "1652c33d-d6b2-4012-b834-72030849a37d",
            FrameRate = "c459a2e8-3d2c-4e44-b132-fee5156c7bb0",
            PixelAspect = "c6376a1e-8d0a-4027-be45-6d9a0ad39bb6",
            Interlace = "e2724bb8-e676-4806-b4b2-a8d6efb44ccd",
            AvgBitrate = "20332624-fb0d-4d9e-bd0d-cbf6786c102e",
            Profile = "ad76a80b-2d5c-4e0b-b375-64e520137036",
            YuvMatrix = "3e23d450-2c75-4d25-a00e-b91670d12327",
            ColorPrimaries = "dbfbe4d7-0740-4ee0-8192-850ab0e21935",
            Transfer = "5fb0fce9-be5c-4935-a811-ec838f8eed93",
            NominalRange = "c21b8ee5-b956-4071-8daf-325edf5cab11",
            Channels = "37e48bf5-645e-4c5b-89de-ada9e29b696a",
            SampleRate = "5faeeae7-0290-4c31-9e8a-c534f68d9dba",
            BitsPerSample = "f2deb57f-40fa-4764-aa33-ed4f2d1ff669",
            AudioBytesPerSecond = "1aab75c8-cfef-451c-ab95-ac034b8e1731",
            BlockAlign = "322de230-9eeb-43bd-ab7a-ff412251541d",
            HardwareEncoder = "a634a91c-822b-41b9-a494-4de4643612b0",
            NoThrottling = "08b845d8-2b74-4afe-9d53-be16d2d5ae4f",
            DeviceManager = "ec822da2-e1e9-4b29-a0d8-563c719f5269",
            BindFlags = "eacf97ad-065c-4408-bee3-fdcbfd128be2";
    }

    // Calls COM methods by their position in the interface, so no extra libraries are needed
    static class Com {
        static class Cache<T> { public static readonly Dictionary<IntPtr, T> Map = new Dictionary<IntPtr, T>(); }
        public static T Fn<T>(IntPtr o, int slot) where T : class {
            IntPtr p = Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size); T d;
            lock (Cache<T>.Map) { if (!Cache<T>.Map.TryGetValue(p, out d)) Cache<T>.Map[p] = d = (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }
            return d;
        }
        public static void Ok(int hr, string step) { if (hr < 0) throw new Exception(step + " failed (0x" + hr.ToString("X8") + ")"); }
        public static IntPtr As(IntPtr o, string iid, string step) { var g = new Guid(iid); IntPtr r; Ok(Marshal.QueryInterface(o, ref g, out r), step); return r; }
        public static void Free(ref IntPtr o) { if (o != IntPtr.Zero) { Marshal.Release(o); o = IntPtr.Zero; } }
        public delegate int F0(IntPtr t);
        public delegate int FI(IntPtr t, int a);
        public delegate int FP(IntPtr t, IntPtr a);
        public delegate int FL(IntPtr t, long a);
        public delegate int FOut(IntPtr t, out IntPtr r);
        public delegate int FOutI(IntPtr t, out int r);
        public delegate int FIOut(IntPtr t, int i, out IntPtr r);
        public delegate int FPI(IntPtr t, IntPtr a, int i);
        public delegate int FPOutI(IntPtr t, IntPtr a, out int r);
        public delegate int FPOut(IntPtr t, IntPtr a, out IntPtr r);
        public delegate int FIPP(IntPtr t, int i, IntPtr a, IntPtr b);
        public delegate int FIP(IntPtr t, int i, IntPtr a);
        public delegate int FIIPP(IntPtr t, int i, int j, IntPtr a, IntPtr b);
        public delegate int FGOut(IntPtr t, ref Guid g, out IntPtr r);
        public delegate int SetI(IntPtr t, ref Guid k, int v);
        public delegate int SetL(IntPtr t, ref Guid k, long v);
        public delegate int SetG(IntPtr t, ref Guid k, ref Guid v);
        public delegate int SetU(IntPtr t, ref Guid k, IntPtr v);
        public delegate int LockF(IntPtr t, out IntPtr p, out int max, out int cur);
    }

    // Sound of the whole PC except this app's own beeps. The microphone is never opened.
    class GameAudio : IDisposable {
        [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IOperation { [PreserveSig] int GetActivateResult(out int hr, out IntPtr client); }
        [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IHandler { void ActivateCompleted(IOperation op); }
        [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IAgile { }
        [ComVisible(true), ClassInterface(ClassInterfaceType.None)] public class Handler : IHandler, IAgile {
            public readonly ManualResetEvent Done = new ManualResetEvent(false); public int Hr = -1; public IntPtr Client;
            public void ActivateCompleted(IOperation op) { int hr; IntPtr c; int r = op.GetActivateResult(out hr, out c); Hr = r < 0 ? r : hr; Client = c; Done.Set(); }
        }
        [DllImport("mmdevapi.dll", CharSet = CharSet.Unicode)] static extern int ActivateAudioInterfaceAsync(string path, ref Guid iid, IntPtr prop, IHandler h, out IOperation op);
        delegate int InitF(IntPtr t, int mode, uint flags, long duration, long period, IntPtr format, IntPtr session);
        delegate int GetBufferF(IntPtr t, out IntPtr data, out int frames, out int flags, out long position, out long time);
        public const int Rate = 48000;
        IntPtr client, capture;

        public GameAudio() {
            IntPtr par = Marshal.AllocHGlobal(12), prop = Marshal.AllocHGlobal(24), fmt = Marshal.AllocHGlobal(18);
            try {
                Marshal.WriteInt32(par, 0, 1); Marshal.WriteInt32(par, 4, Process.GetCurrentProcess().Id); Marshal.WriteInt32(par, 8, 1); // everything except this process
                for (int i = 0; i < 24; i += 4) Marshal.WriteInt32(prop, i, 0);
                Marshal.WriteInt16(prop, 0, 65); Marshal.WriteInt32(prop, 8, 12); Marshal.WriteIntPtr(prop, 8 + IntPtr.Size, par);
                var h = new Handler(); IOperation op; var iid = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                Com.Ok(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, prop, h, out op), "Sound capture");
                if (!h.Done.WaitOne(3000)) throw new Exception("Sound capture does not respond");
                GC.KeepAlive(op); Com.Ok(h.Hr, "Sound capture"); client = h.Client;
                Marshal.WriteInt16(fmt, 0, 1); Marshal.WriteInt16(fmt, 2, 2); Marshal.WriteInt32(fmt, 4, Rate); Marshal.WriteInt32(fmt, 8, Rate * 4);
                Marshal.WriteInt16(fmt, 12, 4); Marshal.WriteInt16(fmt, 14, 16); Marshal.WriteInt16(fmt, 16, 0);
                Com.Ok(Com.Fn<InitF>(client, 3)(client, 0, 0x80000000 | 0x20000, 10000000, 0, fmt, IntPtr.Zero), "Sound format");
                var cap = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
                Com.Ok(Com.Fn<Com.FGOut>(client, 14)(client, ref cap, out capture), "Sound capture");
                Com.Ok(Com.Fn<Com.F0>(client, 10)(client), "Starting sound capture");
            } catch { Dispose(); throw; }
            finally { Marshal.FreeHGlobal(par); Marshal.FreeHGlobal(prop); Marshal.FreeHGlobal(fmt); }
        }
        // Next packet as 16-bit stereo; time is in 100 ns units on the system clock. null = nothing waiting
        public byte[] Read(out long time) {
            int next, frames, flags; long pos; IntPtr data; time = 0;
            Com.Ok(Com.Fn<Com.FOutI>(capture, 5)(capture, out next), "Reading sound");
            if (next == 0) return null;
            int hr = Com.Fn<GetBufferF>(capture, 3)(capture, out data, out frames, out flags, out pos, out time);
            Com.Ok(hr, "Reading sound"); if (frames == 0) return null;
            var b = new byte[frames * 4]; if ((flags & 2) == 0) Marshal.Copy(data, b, 0, b.Length); // flag 2 = silence
            if ((flags & 4) != 0) time = 0; // flag 4 = time not reliable
            Com.Fn<Com.FI>(capture, 4)(capture, frames);
            return b;
        }
        public void Dispose() {
            if (client != IntPtr.Zero) Com.Fn<Com.F0>(client, 11)(client);
            Com.Free(ref capture); Com.Free(ref client);
        }
    }

    // Records one area of one monitor to MP4 with Windows' own Desktop Duplication and Media Foundation.
    // It reads the finished picture from the desktop, like a screenshot, and never opens the game process.
    class Recorder {
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid g, out IntPtr f);
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr sw, int flags, IntPtr levels, int n, int sdk, out IntPtr dev, out int level, out IntPtr ctx);
        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IntPtr a, int n);
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr t);
        [DllImport("mfplat.dll")] static extern int MFCreateSample(out IntPtr s);
        [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int n, out IntPtr b);
        [DllImport("mfplat.dll")] static extern int MFCreateDXGIDeviceManager(out int token, out IntPtr m);
        [DllImport("mfplat.dll")] static extern int MFCreateVideoSampleAllocatorEx(ref Guid iid, out IntPtr a);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string file, IntPtr stream, IntPtr attributes, out IntPtr w);
        [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
        [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);
        [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristics(string task, ref int index);
        [DllImport("avrt.dll")] static extern bool AvRevertMmThreadCharacteristics(IntPtr h);
        delegate int AcquireF(IntPtr t, int ms, IntPtr info, out IntPtr res);
        delegate void CopyRegionF(IntPtr t, IntPtr dst, int dstSub, int x, int y, int z, IntPtr src, int srcSub, IntPtr box);

        readonly int Fps, Bitrate;
        const string Texture = "6f15aaf2-d208-4e89-9ab4-489535d34f9c";
        const long MinFree = 5L << 30;
        public readonly string FileName; public string Error, AudioError, Note;
        public int Written, Late, Dropped, Lost; public double Seconds, Loudest;
        readonly Rectangle area; readonly Thread thread; volatile bool stop;
        IntPtr dev, ctx, output, dup, latest, manager, writer, alloc, frameInfo, box; int video, audio;

        public Recorder(Rectangle screenArea, string file, int fps, int mbps, Action<Recorder> finished) {
            Fps = fps; Bitrate = mbps * 1000000;
            area = new Rectangle(screenArea.X, screenArea.Y, screenArea.Width & ~1, screenArea.Height & ~1); FileName = file; // the encoder needs even sizes
            thread = new Thread(() => { try { Run(); } catch (Exception e) { Error = e.Message; } finished(this); }) { IsBackground = true, Priority = ThreadPriority.Highest };
            thread.SetApartmentState(ApartmentState.MTA); thread.Start();
        }
        public void Stop() { stop = true; }
        public bool Wait(int ms) { return thread.Join(ms); }
        static long Now() { return (long)(Stopwatch.GetTimestamp() * (10000000.0 / Stopwatch.Frequency)); }

        static void Set(IntPtr a, string key, int v) { var k = new Guid(key); Com.Ok(Com.Fn<Com.SetI>(a, 21)(a, ref k, v), "Video setup"); }
        static void Set(IntPtr a, string key, int hi, int lo) { var k = new Guid(key); Com.Ok(Com.Fn<Com.SetL>(a, 22)(a, ref k, ((long)hi << 32) | (uint)lo), "Video setup"); }
        static void Set(IntPtr a, string key, string v) { Guid k = new Guid(key), g = new Guid(v); Com.Ok(Com.Fn<Com.SetG>(a, 24)(a, ref k, ref g), "Video setup"); }
        static void Set(IntPtr a, string key, IntPtr v) { var k = new Guid(key); Com.Ok(Com.Fn<Com.SetU>(a, 27)(a, ref k, v), "Video setup"); }

        IntPtr VideoType(string subtype, bool encoded) {
            IntPtr t; Com.Ok(MFCreateMediaType(out t), "Video format");
            Set(t, Mf.MajorType, Mf.Video); Set(t, Mf.Subtype, subtype);
            Set(t, Mf.FrameSize, area.Width, area.Height); Set(t, Mf.FrameRate, Fps, 1);
            Set(t, Mf.PixelAspect, 1, 1); Set(t, Mf.Interlace, 2);
            if (encoded) { Set(t, Mf.AvgBitrate, Bitrate); Set(t, Mf.Profile, 100);
                // standard HD colours (BT.709, video range), so players do not have to guess
                Set(t, Mf.YuvMatrix, 1); Set(t, Mf.ColorPrimaries, 2); Set(t, Mf.Transfer, 5); Set(t, Mf.NominalRange, 2); }
            return t;
        }
        static IntPtr AudioType(string subtype, int bytesPerSecond, bool pcm) {
            IntPtr t; Com.Ok(MFCreateMediaType(out t), "Sound format");
            Set(t, Mf.MajorType, Mf.Audio); Set(t, Mf.Subtype, subtype);
            Set(t, Mf.Channels, 2); Set(t, Mf.SampleRate, GameAudio.Rate);
            Set(t, Mf.BitsPerSample, 16); Set(t, Mf.AudioBytesPerSecond, bytesPerSecond);
            if (pcm) Set(t, Mf.BlockAlign, 4);
            return t;
        }
        // Finds the monitor holding the area, on whichever graphics card drives it
        Rectangle OpenMonitor() {
            var id = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); IntPtr factory; Com.Ok(CreateDXGIFactory1(ref id, out factory), "Graphics device");
            IntPtr desc = Marshal.AllocHGlobal(96);
            try {
                IntPtr adapter;
                for (int i = 0; Com.Fn<Com.FIOut>(factory, 12)(factory, i, out adapter) >= 0; i++) {
                    try {
                        IntPtr o;
                        for (int j = 0; Com.Fn<Com.FIOut>(adapter, 7)(adapter, j, out o) >= 0; j++) {
                            try {
                                Com.Ok(Com.Fn<Com.FP>(o, 7)(o, desc), "Monitor");
                                var r = Rectangle.FromLTRB(Marshal.ReadInt32(desc, 64), Marshal.ReadInt32(desc, 68), Marshal.ReadInt32(desc, 72), Marshal.ReadInt32(desc, 76));
                                if (!r.Contains(area)) continue;
                                if (Marshal.ReadInt32(desc, 84) > 1) throw new Exception("Recording a rotated monitor is not supported yet");
                                int level; Com.Ok(D3D11CreateDevice(adapter, 0, IntPtr.Zero, 0x820, IntPtr.Zero, 0, 7, out dev, out level, out ctx), "Graphics device");
                                output = Com.As(o, "00cddea8-939b-4b83-a340-a685226666cc", "Monitor"); return r;
                            } finally { Marshal.Release(o); }
                        }
                    } finally { Marshal.Release(adapter); }
                }
            } finally { Marshal.FreeHGlobal(desc); Marshal.Release(factory); }
            throw new Exception("No monitor found for this area");
        }
        IntPtr NewTexture() {
            IntPtr d = Marshal.AllocHGlobal(44), t;
            int[] v = { area.Width, area.Height, 1, 1, 87, 1, 0, 0, 0x28, 0, 0 }; Marshal.Copy(v, 0, d, 11);
            try { Com.Ok(Com.Fn<CreateTexF>(dev, 5)(dev, d, IntPtr.Zero, out t), "Graphics texture"); } finally { Marshal.FreeHGlobal(d); }
            return t;
        }
        delegate int CreateTexF(IntPtr t, IntPtr desc, IntPtr data, out IntPtr tex);

        // Copies the newest desktop picture into "latest". false = nothing new
        bool Grab(int wait) {
            IntPtr res; int hr = Com.Fn<AcquireF>(dup, 8)(dup, wait, frameInfo, out res);
            if (hr == unchecked((int)0x887A0027)) return false; // timeout: picture unchanged
            if (hr < 0) { Com.Free(ref dup); Lost++; return false; } // resolution or fullscreen change: reopened by the main loop
            try {
                IntPtr tex = Com.As(res, Texture, "Screen picture");
                try { Com.Fn<CopyRegionF>(ctx, 46)(ctx, latest, 0, 0, 0, 0, tex, 0, box); } finally { Marshal.Release(tex); }
            } finally { Marshal.Release(res); Com.Fn<Com.F0>(dup, 14)(dup); }
            return true;
        }
        void WriteFrame(long n) {
            IntPtr s; int hr = Com.Fn<Com.FOut>(alloc, 6)(alloc, out s);
            if (hr < 0) { Dropped++; return; } // encoder is behind: skip rather than pile up memory
            try {
                IntPtr b, tex, d; int sub; Com.Ok(Com.Fn<Com.FIOut>(s, 40)(s, 0, out b), "Video frame");
                try {
                    d = Com.As(b, "e7174cfa-1c9e-48b1-8866-626226bfc258", "Video frame");
                    try {
                        var g = new Guid(Texture); Com.Ok(Com.Fn<Com.FGOut>(d, 3)(d, ref g, out tex), "Video frame");
                        try { Com.Fn<Com.FOutI>(d, 4)(d, out sub); Com.Fn<CopyRegionF>(ctx, 46)(ctx, tex, sub, 0, 0, 0, latest, 0, IntPtr.Zero); } finally { Marshal.Release(tex); }
                    } finally { Marshal.Release(d); }
                    Com.Ok(Com.Fn<Com.FI>(b, 6)(b, area.Width * area.Height * 4), "Video frame");
                } finally { Marshal.Release(b); }
                long t = n * 10000000 / Fps;
                Com.Fn<Com.FL>(s, 36)(s, t); Com.Fn<Com.FL>(s, 38)(s, (n + 1) * 10000000 / Fps - t);
                Com.Ok(Com.Fn<Com.FIP>(writer, 6)(writer, video, s), "Writing video"); Written++;
            } finally { Marshal.Release(s); }
        }
        long sound; // audio frames written so far
        void WriteSound(byte[] data, int offset, int count) {
            IntPtr b, s, p; int max, cur; Com.Ok(MFCreateMemoryBuffer(count, out b), "Writing sound");
            try {
                Com.Ok(Com.Fn<Com.LockF>(b, 3)(b, out p, out max, out cur), "Writing sound");
                Marshal.Copy(data, offset, p, count); Com.Fn<Com.F0>(b, 4)(b); Com.Fn<Com.FI>(b, 6)(b, count);
                Com.Ok(MFCreateSample(out s), "Writing sound");
                try {
                    Com.Ok(Com.Fn<Com.FP>(s, 42)(s, b), "Writing sound");
                    long t = sound * 10000000 / GameAudio.Rate; sound += count / 4;
                    Com.Fn<Com.FL>(s, 36)(s, t); Com.Fn<Com.FL>(s, 38)(s, sound * 10000000 / GameAudio.Rate - t);
                    Com.Ok(Com.Fn<Com.FIP>(writer, 6)(writer, audio, s), "Writing sound");
                } finally { Marshal.Release(s); }
            } finally { Marshal.Release(b); }
        }
        void Silence(long upTo) { while (sound < upTo) WriteSound(new byte[9600 * 4], 0, (int)Math.Min(9600, upTo - sound) * 4); }
        // Keeps the sound on the same clock as the picture: gaps become silence, overlaps are cut
        void PumpSound(GameAudio src, long start) {
            const int slack = GameAudio.Rate / 20; long time; byte[] b;
            while (src != null && (b = src.Read(out time)) != null) {
                int frames = b.Length / 4, skip = 0;
                if (time == 0) time = Now() - frames * 10000000L / GameAudio.Rate;
                long at = (time - start) * GameAudio.Rate / 10000000;
                if (at < 0 && sound == 0) skip = (int)Math.Min(frames, -at);
                else if (at - sound > slack) Silence(at);
                else if (sound - at > slack) skip = (int)Math.Min(frames, sound - at);
                for (int i = skip * 4; i + 1 < b.Length; i += 64) Loudest = Math.Max(Loudest, Math.Abs((int)BitConverter.ToInt16(b, i)) / 32768.0);
                if (skip < frames) WriteSound(b, skip * 4, (frames - skip) * 4);
            }
            long due = (Now() - start) * GameAudio.Rate / 10000000;
            if (due - sound > GameAudio.Rate / 2) Silence(due - GameAudio.Rate / 5); // nothing is playing
        }
        void Run() {
            GameAudio src = null; int task = 0; IntPtr mm = IntPtr.Zero; bool begun = false;
            Com.Ok(MFStartup(0x20070, 0), "Media Foundation"); timeBeginPeriod(1);
            try {
                mm = AvSetMmThreadCharacteristics("Capture", ref task);
                frameInfo = Marshal.AllocHGlobal(48); box = Marshal.AllocHGlobal(24);
                var mon = OpenMonitor(); int x = area.X - mon.X, y = area.Y - mon.Y;
                Marshal.Copy(new[] { x, y, 0, x + area.Width, y + area.Height, 1 }, 0, box, 6);
                IntPtr mt = Com.As(dev, "9B7E4E00-342C-4106-A19F-4F2704F689F0", "Graphics device"); Com.Fn<Com.FI>(mt, 5)(mt, 1); Marshal.Release(mt);
                latest = NewTexture();
                int token; Com.Ok(MFCreateDXGIDeviceManager(out token, out manager), "Video encoder"); Com.Ok(Com.Fn<Com.FPI>(manager, 7)(manager, dev, token), "Video encoder");

                IntPtr a; Com.Ok(MFCreateAttributes(out a, 4), "Video encoder");
                Set(a, Mf.HardwareEncoder, 1); Set(a, Mf.NoThrottling, 1); Set(a, Mf.DeviceManager, manager);
                int hr = MFCreateSinkWriterFromURL(FileName, IntPtr.Zero, a, out writer); Marshal.Release(a); Com.Ok(hr, "Creating the video file");
                IntPtr vo = VideoType(Mf.H264, true), vi = VideoType(Mf.Rgb32, false), ao = AudioType(Mf.Aac, 24000, false), ai = AudioType(Mf.Pcm, GameAudio.Rate * 4, true);
                Com.Ok(Com.Fn<Com.FPOutI>(writer, 3)(writer, vo, out video), "Video encoder"); Com.Ok(Com.Fn<Com.FIPP>(writer, 4)(writer, video, vi, IntPtr.Zero), "Video encoder");
                Com.Ok(Com.Fn<Com.FPOutI>(writer, 3)(writer, ao, out audio), "Sound encoder"); Com.Ok(Com.Fn<Com.FIPP>(writer, 4)(writer, audio, ai, IntPtr.Zero), "Sound encoder");

                var ga = new Guid("545b3a48-3283-4f62-866f-a62d8f598f9f"); Com.Ok(MFCreateVideoSampleAllocatorEx(ref ga, out alloc), "Video encoder");
                Com.Ok(Com.Fn<Com.FP>(alloc, 3)(alloc, manager), "Video encoder");
                IntPtr aa; Com.Ok(MFCreateAttributes(out aa, 1), "Video encoder"); Set(aa, Mf.BindFlags, 0x28);
                Com.Ok(Com.Fn<Com.FIIPP>(alloc, 7)(alloc, 4, 16, aa, vi), "Video encoder"); Marshal.Release(aa);
                Marshal.Release(vo); Marshal.Release(vi); Marshal.Release(ao); Marshal.Release(ai);

                Com.Ok(Com.Fn<Com.FPOut>(output, 22)(output, dev, out dup), "Screen recording");
                for (int i = 0; i < 10 && dup != IntPtr.Zero && !Grab(50); i++) { }
                try { src = new GameAudio(); } catch (Exception e) { AudioError = e.Message; }
                Com.Ok(Com.Fn<Com.F0>(writer, 5)(writer), "Starting the recording"); begun = true;

                long start = Now(), n = 0, retry = 0, disk = 0; string root = Path.GetPathRoot(FileName);
                while (!stop) {
                    long now = Now(), wait = start + n * 10000000 / Fps - now;
                    if (wait > 0) { Thread.Sleep((int)((wait + 9999) / 10000)); now = Now(); }
                    long due = (now - start) * Fps / 10000000; if (due > n) { Late += (int)(due - n); n = due; } // woke up late: keep real time
                    if (dup == IntPtr.Zero && now > retry) { retry = now + 2500000; if (Com.Fn<Com.FPOut>(output, 22)(output, dev, out dup) < 0) dup = IntPtr.Zero; }
                    if (dup != IntPtr.Zero) Grab(0);
                    WriteFrame(n++);
                    try { PumpSound(src, start); }
                    catch (Exception e) { if (src == null) throw; AudioError = e.Message; src.Dispose(); src = null; }
                    if (now > disk) { disk = now + 50000000; if (new DriveInfo(root).AvailableFreeSpace < MinFree) { Note = "The disk is almost full, so recording stopped."; break; } }
                }
                Seconds = (double)n / Fps; Silence(n * GameAudio.Rate / Fps);
            } finally {
                if (src != null) src.Dispose();
                try { if (begun) Com.Ok(Com.Fn<Com.F0>(writer, 11)(writer), "Closing the video file"); }
                finally {
                    Com.Free(ref dup); Com.Free(ref writer); Com.Free(ref alloc); Com.Free(ref latest); Com.Free(ref manager); Com.Free(ref output); Com.Free(ref ctx); Com.Free(ref dev);
                    Marshal.FreeHGlobal(frameInfo); Marshal.FreeHGlobal(box);
                    if (mm != IntPtr.Zero) AvRevertMmThreadCharacteristics(mm);
                    timeEndPeriod(1); MFShutdown();
                }
            }
        }
    }
}
