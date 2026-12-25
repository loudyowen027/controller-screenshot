using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace ControllerScreenshot {
    class MainForm : Form {
        [DllImport("user32.dll")] static extern int GetDpiForWindow(IntPtr h);
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "ControllerScreenshot";
        static readonly string[] HowText = { "pressed once", "pressed twice", "held" };
        const int W = 880, H = 640, Split = 500, M = 24;

        readonly Settings settings; readonly Input input;
        readonly NotifyIcon tray = new NotifyIcon(); readonly ToolStripMenuItem trayRecord;
        readonly Label title = new Label(), status = new Label(), note = new Label(), caption = new Label(), soundValue = new Label(), closing = new Label();
        readonly Label lblFolder = new Label(), lblQuality = new Label(), lblRate = new Label(), lblSound = new Label();
        readonly Label[] heads = { new Label { Text = "Take a screenshot" }, new Label { Text = "Start or stop recording" } };
        readonly FlatButton[] adds = { new FlatButton { Text = "Add shortcut", Look = Look.Quiet }, new FlatButton { Text = "Add shortcut", Look = Look.Quiet } };
        readonly ShortcutRow[][] rows = new ShortcutRow[2][];
        readonly Panel side = new Panel();
        readonly ControllerView view = new ControllerView(); readonly Preview preview = new Preview();
        readonly FlatButton record = new FlatButton { Look = Look.Record }, test = new FlatButton(), open = new FlatButton { Text = "Open folder" }, folder = new FlatButton { Look = Look.Path };
        readonly Picker quality = new Picker(), rate = new Picker(); readonly Slider volume = new Slider();
        readonly Tick notify = new Tick { Text = "Show a notification after each capture" }, showDot = new Tick { Text = "Show a small red dot while recording" }, auto = new Tick { Text = "Start with Windows" };
        readonly Timer second = new Timer { Interval = 1000 }, noteTimer = new Timer { Interval = 7000 };
        readonly Stopwatch recTime = new Stopwatch();
        readonly Icon idle, ready, recording;

        Pad pad; ulong state; Recorder rec; Rectangle recArea; Dot dot; Bitmap held; string heldTitle, lastFile, message;
        int pending, countdown; bool quitting; int editAct = -1, editRow; ulong editSet;

        public MainForm(Settings s, bool readControllers = true) {
            settings = s; Theme.Load();
            Text = Program.AppName; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; DoubleBuffered = true;
            idle = Art.TrayIcon(Theme.Hex(0x8E969B)); ready = Art.TrayIcon(Theme.Hex(0xF5C32C)); recording = Art.TrayIcon(Theme.Hex(0xE24A42));
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            for (int a = 0; a < 2; a++) {
                int act = a; rows[a] = new ShortcutRow[Settings.MaxPerAct];
                adds[a].AccessibleName = "Add shortcut: " + heads[a].Text; adds[a].Click += (o, e) => Edit(act, List(act).Count);
                for (int i = 0; i < Settings.MaxPerAct; i++) {
                    int n = i; var r = rows[a][i] = new ShortcutRow { Visible = false };
                    r.Change.Click += (o, e) => { if (editAct == act && editRow == n) StopEdit(); else Edit(act, n); };
                    r.Remove.Click += (o, e) => { StopEdit(); settings.Shortcuts.Remove(List(act)[n]); Commit(); };
                    r.How.Picked += (o, e) => { var c = List(act)[n]; Replace((Act)act, n, c.Set, (How)r.How.Index); };
                }
            }
            lblFolder.Text = "Save to"; lblQuality.Text = "Video quality"; lblRate.Text = "Frame rate"; lblSound.Text = "Sound"; closing.Text = "Closing this window keeps the app running in the tray.";
            quality.AccessibleName = lblQuality.Text; rate.AccessibleName = lblRate.Text; volume.AccessibleName = "Sound volume"; test.Text = "Test in 3 s";
            quality.SetItems(Array.IndexOf(Settings.Bitrates, s.Mbps), "Small: 110 MB per minute", "Good: 225 MB per minute", "High: 375 MB per minute", "Best: 600 MB per minute");
            rate.SetItems(Array.IndexOf(Settings.Rates, s.Fps), "30 fps", "60 fps");
            volume.Value = s.Volume; notify.Checked = s.Notify; showDot.Checked = s.Dot;
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) auto.Checked = k != null && k.GetValue(RunName) != null;

            quality.Picked += (o, e) => { s.Mbps = Settings.Bitrates[quality.Index]; Save(); }; rate.Picked += (o, e) => { s.Fps = Settings.Rates[rate.Index]; Save(); };
            volume.Moved += (o, e) => { s.Volume = volume.Value; ShowSettings(); }; volume.Released += (o, e) => { Save(); Cue.Play(s.Volume, true); };
            notify.CheckedChanged += (o, e) => { s.Notify = notify.Checked; Save(); }; showDot.CheckedChanged += (o, e) => { s.Dot = showDot.Checked; Save(); UpdateDot(); };
            auto.CheckedChanged += (o, e) => { using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) if (auto.Checked) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\" --tray"); else k.DeleteValue(RunName, false); };
            record.Click += (o, e) => ToggleVideo(); open.Click += (o, e) => OpenFolder(); test.Click += (o, e) => { if (countdown == 0) { countdown = 3; ShowSettings(); second.Start(); } };
            folder.Click += (o, e) => { using (var d = new FolderBrowserDialog { SelectedPath = s.Folder, Description = "Where to save screenshots and videos" }) if (d.ShowDialog(this) == DialogResult.OK) { s.Folder = d.SelectedPath; Save(); ShowSettings(); } };
            preview.Click += (o, e) => { if (lastFile != null && File.Exists(lastFile)) Process.Start(lastFile); };
            second.Tick += (o, e) => { if (countdown > 0 && --countdown == 0) TakeShot(null, null); if (countdown == 0 && rec == null) second.Stop(); ShowSettings(); ShowStatus(); };
            noteTimer.Tick += (o, e) => { noteTimer.Stop(); message = null; ShowNote(); };

            side.Controls.AddRange(new Control[] { preview, caption, record, test, open, lblFolder, folder, lblQuality, quality, lblRate, rate, lblSound, volume, soundValue, notify, showDot, auto, closing });
            Controls.AddRange(new Control[] { title, status, view, heads[0], adds[0] }); Controls.AddRange(rows[0]); Controls.AddRange(new Control[] { heads[1], adds[1] }); Controls.AddRange(rows[1]); Controls.AddRange(new Control[] { note, side });
            foreach (var l in AllLabels()) { l.UseMnemonic = false; l.AutoEllipsis = true; }

            var menu = new ContextMenuStrip { Renderer = new MenuPainter(), ShowImageMargin = false };
            menu.Items.Add("Open", null, (o, e) => ShowMe()); menu.Items.Add("Open folder", null, (o, e) => OpenFolder());
            menu.Items.Add(trayRecord = new ToolStripMenuItem("Start recording", null, (o, e) => ToggleVideo())); menu.Items.Add(new ToolStripSeparator()); menu.Items.Add("Exit", null, (o, e) => Quit());
            tray.ContextMenuStrip = menu; tray.DoubleClick += (o, e) => ShowMe(); tray.BalloonTipClicked += (o, e) => ShowMe();

            var force = Handle; // create the window even when starting in the tray
            try { Theme.Scale = GetDpiForWindow(Handle) / 96f; } catch (EntryPointNotFoundException) { }
            Arrange(); Colour(); ShowRows(); ShowSettings(); ShowStatus(); caption.Text = ""; tray.Visible = true;
            SystemEvents.UserPreferenceChanged += ThemeChanged;
            ThreadPool.QueueUserWorkItem(x => LoadLast());
            if (readControllers) {
                input = Input.Start(Post, i => { i.Fired = Fired; i.Prepare = Prepare; i.Drop = DropHeld; i.Ignored = () => Say("Pressed too fast or too often, so nothing happened. Check the controller's turbo setting."); i.Changed = ShowPad; i.Learned = Learned; });
                input.Use(settings.Shortcuts);
            }
        }
        void Post(Action a) { try { BeginInvoke(a); } catch (InvalidOperationException) { } } // the window is closing

        // ---- Layout and colours
        IEnumerable<Label> AllLabels() { return Controls.OfType<Label>().Concat(side.Controls.OfType<Label>()); }
        static void Put(Control c, int x, int y, int w, int h) { c.SetBounds(Theme.Px(x), Theme.Px(y), Theme.Px(w), Theme.Px(h)); }
        void Arrange() {
            SuspendLayout(); Font = Theme.Font(13.5f); ClientSize = new Size(Theme.Px(W), Theme.Px(H)); int cw = Split - 2 * M;
            title.Font = Theme.Font(21, true); foreach (var h in heads) h.Font = Theme.Font(14.5f, true); note.Font = closing.Font = Theme.Font(12.5f);
            Put(title, M - 3, 18, cw, 30); Put(status, M - 2, 48, cw, 22); Put(view, M, 78, cw, 222); Put(note, M - 2, 594, cw, 36);
            int r = W - Split - 2 * M; Put(side, Split, 0, W - Split, H);
            Put(preview, M, 24, r, 187); Put(caption, M - 2, 216, r, 38);
            Put(record, M, 262, 128, 32); Put(test, M + 136, 262, 92, 32); Put(open, M + 236, 262, r - 236, 32);
            int y = 316; const int c = 96;
            Put(lblFolder, M - 2, y, c, 30); Put(folder, M + c, y, r - c, 30); y += 38;
            Put(lblQuality, M - 2, y, c, 30); Put(quality, M + c, y, r - c, 30); y += 38;
            Put(lblRate, M - 2, y, c, 30); Put(rate, M + c, y, r - c, 30); y += 38;
            Put(lblSound, M - 2, y, c, 30); Put(volume, M + c - 4, y, r - c - 44, 30); Put(soundValue, M + r - 44, y, 46, 30); y += 42;
            Put(notify, M, y, r, 26); Put(showDot, M, y + 29, r, 26); Put(auto, M, y + 58, r, 26); Put(closing, M - 2, 596, r, 20);
            foreach (var l in new[] { lblFolder, lblQuality, lblRate, lblSound, soundValue }) l.TextAlign = ContentAlignment.MiddleLeft; soundValue.TextAlign = ContentAlignment.MiddleRight;
            ArrangeRows(); ResumeLayout();
        }
        void ArrangeRows() {
            int y = 312, cw = Split - 2 * M;
            for (int a = 0; a < 2; a++) {
                Put(heads[a], M - 2, y, cw - 110, 24); Put(adds[a], M + cw - 104, y - 2, 104, 26); y += 28;
                foreach (var r in rows[a]) if (r.Tag != null) { Put(r, M, y, cw, 32); r.Arrange(); y += 37; }
                y += 11;
            }
        }
        void Colour() {
            BackColor = Theme.Back; side.BackColor = Theme.Side; foreach (var a in rows) foreach (var r in a) r.BackColor = Theme.Back;
            foreach (var l in AllLabels()) l.ForeColor = Theme.Text; note.ForeColor = caption.ForeColor = closing.ForeColor = soundValue.ForeColor = Theme.Muted;
            Theme.TitleBar(Handle); ShowStatus(); Invalidate(true);
        }
        void ThemeChanged(object s, UserPreferenceChangedEventArgs e) { if (e.Category == UserPreferenceCategory.General) Post(() => { bool was = Theme.Dark; Theme.Load(); if (was != Theme.Dark) Colour(); }); }
        protected override void WndProc(ref Message m) {
            base.WndProc(ref m);
            if (m.Msg == 0x02E0) { // moved to a monitor with another scale
                Theme.Scale = (m.WParam.ToInt64() & 0xFFFF) / 96f; Location = new Point(Marshal.ReadInt32(m.LParam), Marshal.ReadInt32(m.LParam, 4)); Arrange(); Invalidate(true);
            }
        }

        // ---- Shortcuts
        List<Shortcut> List(int act) { return settings.Shortcuts.Where(c => c.Act == (Act)act).ToList(); }
        Family PadFamily { get { return pad == null ? Family.Xbox : pad.Family; } }
        void ShowRows() {
            for (int a = 0; a < 2; a++) {
                var list = List(a);
                for (int i = 0; i < rows[a].Length; i++) {
                    bool edit = editAct == a && editRow == i, on = i < list.Count || edit; var r = rows[a][i];
                    if (on) r.Show(edit ? editSet : list[i].Set, i < list.Count ? list[i].How : How.Once, PadFamily, edit);
                    r.Tag = on ? "" : null; r.Visible = on;
                }
                adds[a].Visible = list.Count < Settings.MaxPerAct && editAct != a;
            }
            ArrangeRows(); ShowView(); ShowNote();
        }
        void Edit(int act, int row) {
            if (pad == null) { Say("Connect a controller first."); return; }
            editAct = act; editRow = row; editSet = 0; message = null; if (input != null) input.Learn(); ShowRows();
        }
        void StopEdit() { if (editAct < 0) return; editAct = -1; if (input != null) input.StopLearning(); ShowRows(); }
        public void Learned(ulong set, bool done) {
            if (editAct < 0) return;
            editSet = set; if (!done) { ShowRows(); return; }
            int a = editAct, i = editRow; editAct = -1; var list = List(a);
            // a new shortcut takes the first way of pressing that is still free, so Home can go straight to "Press twice"
            var how = i < list.Count ? list[i].How : new[] { How.Once, How.Twice, How.Hold }.FirstOrDefault(h => !settings.Shortcuts.Any(c => c.Set == set && c.How == h));
            Replace((Act)a, i, set, how);
        }
        void Replace(Act act, int row, ulong set, How how) {
            var list = List((int)act); var next = new Shortcut(act, set, how);
            for (int a = 0; a < 2; a++) { var l = List(a); for (int i = 0; i < l.Count; i++) if (l[i].Set == set && l[i].How == how && !(a == (int)act && i == row)) {
                Say(Buttons.Name(set, PadFamily) + " (" + HowText[(int)how] + ") is already used to " + heads[a].Text.ToLowerInvariant() + "."); ShowRows(); return; } }
            if (row < list.Count) settings.Shortcuts[settings.Shortcuts.IndexOf(list[row])] = next; else settings.Shortcuts.Add(next);
            const ulong game = (1UL << Buttons.Home) - 1; // everything games use themselves
            if (Buttons.Count(set) == 1 && (set & game) != 0 && how != How.Hold) Say("Games use " + Buttons.Name(set, PadFamily) + " too, so normal play will also trigger this.");
            Commit();
        }
        void Commit() { Save(); if (input != null) input.Use(settings.Shortcuts); ShowRows(); }
        void Save() { try { settings.Save(); } catch (Exception e) { Say("Settings could not be saved: " + e.Message); } }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k == Keys.Escape && editAct >= 0) { StopEdit(); return true; } return base.ProcessCmdKey(ref m, k); }

        // ---- What the window says
        void Say(string text) { message = text; noteTimer.Stop(); noteTimer.Start(); ShowNote(); }
        void ShowNote() {
            string t = "Buttons with a shortcut are outlined in yellow.";
            if (pad != null && pad.Family == Family.Generic && !settings.Shortcuts.Any(c => c.Set >> (Buttons.Numbered + 1) != 0)) t = "This controller only reports numbered buttons. Choose Change, then press the button you want.";
            if (editAct >= 0) t = "Press one button, or hold several together, then let go. Esc cancels.";
            note.Text = message ?? t;
        }
        public void ShowPad(Pad p, ulong now) {
            bool other = p != pad; pad = p; state = now;
            if (other) { if (p == null) StopEdit(); ShowStatus(); ShowRows(); } else ShowView();
        }
        void ShowView() { ulong bound = 0; foreach (var c in settings.Shortcuts) bound |= c.Set; view.Show(PadFamily, pad != null, state, bound); }
        void ShowSettings() { folder.Text = Settings.Short(settings.Folder); folder.AccessibleName = "Save to " + folder.Text + ". Change folder"; soundValue.Text = settings.Volume == 0 ? "Off" : settings.Volume + "%"; test.Text = countdown > 0 ? "In " + countdown + "..." : "Test in 3 s"; }
        void ShowStatus() {
            title.Text = pad == null ? "No controller connected" : pad.Name;
            status.ForeColor = rec != null ? (Theme.Dark ? Theme.Hex(0xF0817A) : Theme.Rec) : Theme.Muted;
            status.Text = rec != null ? "Recording " + TimeSpan.FromSeconds((int)recTime.Elapsed.TotalSeconds) : pad == null ? "Connect one with a cable, Bluetooth or its USB receiver." : "Connected. Press any button to test it.";
            string word = rec != null ? "Stop recording" : "Record video"; if (record.Text != word) { record.Text = word; record.Tag = rec != null ? "" : null; record.Invalidate(); trayRecord.Text = rec != null ? "Stop recording" : "Start recording"; }
            tray.Icon = rec != null ? recording : pad != null ? ready : idle; tray.Text = Program.AppName + (rec != null ? ": recording" : pad != null ? ": ready" : ": no controller");
        }
        void Fail(string what, string why) {
            caption.Text = what + " failed at " + DateTime.Now.ToString("HH:mm:ss") + "\n" + why; Cue.Play(settings.Volume, false);
            if (settings.Notify) Toast.Show(tray, what + " failed", why, true);
        }
        public void ShowMe() { Show(); WindowState = FormWindowState.Normal; Activate(); }
        void OpenFolder() { try { Process.Start(settings.UsableFolder()); } catch (Exception e) { Fail("Opening the folder", e.Message); } }

        // ---- Screenshots
        void Fired(Act a) { if (a == Act.Record) { ToggleVideo(); return; } var b = held; held = null; TakeShot(b, heldTitle); }
        void Prepare() { DropHeld(); try { held = Shot.Take(out heldTitle); } catch { } } // when this fails, TakeShot tries again and reports it
        void DropHeld() { if (held != null) held.Dispose(); held = null; }
        void TakeShot(Bitmap b, string name) {
            if (pending >= 3) { if (b != null) b.Dispose(); return; } // still writing earlier ones: keep memory use small
            if (b == null) try { b = Shot.Take(out name); } catch (Exception e) { Fail("Screenshot", e.Message); return; }
            pending++; string dir = settings.Folder;
            ThreadPool.QueueUserWorkItem(x => {
                string f = null, err = null; Bitmap thumb = null; bool black = false;
                try { black = Shot.IsBlack(b); f = Shot.Save(b, name, settings.UsableFolder()); thumb = Thumb(b); } catch (Exception e) { err = e.Message; } finally { b.Dispose(); }
                Post(() => {
                    pending--; if (err != null) { Fail("Screenshot", err); return; }
                    lastFile = f; preview.Image = thumb;
                    if (black) { Fail("Screenshot", "The picture is black. Set the game to borderless mode."); return; }
                    caption.Text = Path.GetFileNameWithoutExtension(f) + "\nSaved at " + DateTime.Now.ToString("HH:mm:ss"); Cue.Play(settings.Volume, true);
                    if (settings.Notify && (rec == null || settings.Volume == 0)) Toast.Show(tray, "Screenshot saved", Path.GetFileName(f), false); // while recording it would end up in the video
                });
            });
        }
        static Bitmap Thumb(Image b) { float k = Math.Min(1, 664f / b.Width); return new Bitmap(b, Math.Max(1, (int)(b.Width * k)), Math.Max(1, (int)(b.Height * k))); }
        void LoadLast() {
            try {
                var f = new DirectoryInfo(settings.Folder).GetFiles("*.png").OrderByDescending(i => i.LastWriteTime).FirstOrDefault(); if (f == null) return; Bitmap t;
                using (var i = Image.FromFile(f.FullName)) t = Thumb(i);
                Post(() => { if (lastFile != null) { t.Dispose(); return; } lastFile = f.FullName; preview.Image = t; caption.Text = Path.GetFileNameWithoutExtension(f.Name) + "\nSaved " + f.LastWriteTime.ToString("d MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture); });
            } catch { } // no folder yet
        }

        // ---- Video
        void ToggleVideo() {
            if (rec != null) { rec.Stop(); record.Enabled = false; return; }
            try {
                string name; var area = Shot.VideoArea(out name); string file = Shot.FileFor(name, settings.UsableFolder(), ".mp4");
                Cue.Video(settings.Volume, true); // no notification here: it would end up in the video
                recArea = area; rec = new Recorder(area, file, settings.Fps, settings.Mbps, r => Post(() => VideoDone(r)));
            } catch (Exception e) { Fail("Recording", e.Message); return; }
            recTime.Restart(); second.Start(); ShowStatus(); quality.Enabled = rate.Enabled = false;
            try { UpdateDot(); } catch { } // the recording matters more than the dot
        }
        void VideoDone(Recorder r) {
            rec = null; record.Enabled = quality.Enabled = rate.Enabled = true; UpdateDot(); ShowStatus();
            if (r.Error != null) { Fail("Recording", r.Error); return; }
            string head = r.Note ?? (r.AudioError != null ? "Video saved, but without sound" : "Video saved"), name = Path.GetFileName(r.FileName);
            caption.Text = Path.GetFileNameWithoutExtension(name) + "\n" + head + " (" + TimeSpan.FromSeconds((int)r.Seconds) + ")"; Cue.Video(settings.Volume, false);
            if (settings.Notify) Toast.Show(tray, head, name, false);
        }
        void UpdateDot() {
            if (dot != null) { dot.Close(); dot.Dispose(); dot = null; }
            if (rec != null && settings.Dot) { dot = new Dot(recArea); dot.Show(); }
        }

        // ---- Closing
        void Finish() { var r = rec; if (r != null) { r.Stop(); r.Wait(15000); } tray.Visible = false; SystemEvents.UserPreferenceChanged -= ThemeChanged; } // an unfinished MP4 cannot be played
        void Quit() { quitting = true; Finish(); if (dot != null) dot.Close(); Application.Exit(); }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if (!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; StopEdit(); Hide(); } else Finish();
            base.OnFormClosing(e);
        }
    }
}
