// Controller Screenshot: takes a screenshot or records a video when a controller button is pressed.
// Reads controllers only. No keyboard reading, no simulated input, no admin rights, no network, and it never opens a game's process.
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Load Windows DLLs from System32 only, so a fake DLL placed next to the exe is ignored
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: AssemblyTitle("Controller Screenshot")]
[assembly: AssemblyProduct("Controller Screenshot")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace ControllerScreenshot {
    static class Program {
        public const string AppName = "Controller Screenshot";

        [STAThread] static void Main(string[] args) {
            bool first; var show = new EventWaitHandle(false, EventResetMode.AutoReset, "ControllerScreenshot.Show", out first);
            if (!first) { show.Set(); return; } // already running: bring that window up instead
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { } // the game comes first
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            var form = new MainForm(Settings.Load(Settings.DefaultPath));
            ThreadPool.RegisterWaitForSingleObject(show, (s, timedOut) => { try { form.BeginInvoke((Action)form.ShowMe); } catch (InvalidOperationException) { } }, null, -1, false);
            if (!args.Contains("--tray")) form.Show();
            Application.Run(); GC.KeepAlive(show);
        }
    }
}
