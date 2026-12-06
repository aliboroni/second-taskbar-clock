using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Second Taskbar Clock")]
[assembly: System.Reflection.AssemblyProduct("Second Taskbar Clock")]
[assembly: System.Reflection.AssemblyVersion("3.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.0.0.0")]

namespace SecondTaskbarClock
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Physical-pixel coordinates everywhere (also declared in app.manifest).
            try { Native.SetProcessDpiAwarenessContext(Native.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2); }
            catch (Exception) { }

            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\SecondTaskbarClock.SingleInstance", out createdNew))
            {
                if (!createdNew) return 0;   // already running

                Autostart.Migrate(Application.ExecutablePath);

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Log.Write("UI exception: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("Fatal: " + e.ExceptionObject);

                bool openSettings = args.Length > 0 && args[0].Equals("--settings", StringComparison.OrdinalIgnoreCase);
                Application.Run(new TrayApp(openSettings));
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }

    /// <summary>Owns the clock and the notification-area icon (right-click menu: settings / reposition / exit).</summary>
    internal sealed class TrayApp : ApplicationContext
    {
        private readonly ClockController _controller;
        private readonly NotifyIcon _tray;
        private readonly Icon _icon;
        private SettingsForm _settingsForm;

        public TrayApp(bool openSettings)
        {
            _controller = new ClockController(AppSettings.Load());

            var menu = new ContextMenuStrip { RightToLeft = RightToLeft.Yes };
            menu.Items.Add("تنظیمات…", null, delegate { ShowSettings(); });
            menu.Items.Add("جای‌گذاری مجدد", null, delegate { _controller.ForceRefresh(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("خروج", null, delegate { ExitThread(); });

            _icon = MakeIcon();
            _tray = new NotifyIcon
            {
                Icon = _icon,
                Text = "ساعت دوم — Second Taskbar Clock",
                ContextMenuStrip = menu,
                Visible = true
            };
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };

            if (openSettings) ShowSettings();
        }

        private void ShowSettings()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Activate();
                return;
            }
            // System-aware DPI context for the dialog: Windows scales it correctly on any monitor.
            IntPtr previous = IntPtr.Zero;
            try { previous = Native.SetThreadDpiAwarenessContext(Native.DPI_AWARENESS_CONTEXT_SYSTEM_AWARE); } catch (Exception) { }
            try
            {
                _settingsForm = new SettingsForm(_controller, Application.ExecutablePath);
                _settingsForm.FormClosed += delegate { _settingsForm = null; };
                _settingsForm.Show();
                _settingsForm.Activate();
            }
            finally
            {
                if (previous != IntPtr.Zero) try { Native.SetThreadDpiAwarenessContext(previous); } catch (Exception) { }
            }
        }

        /// <summary>Simple clock glyph, generated at runtime (no resource files needed).</summary>
        private static Icon MakeIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var fill = new SolidBrush(Color.FromArgb(255, 0, 120, 212)))
                    g.FillEllipse(fill, 2, 2, 28, 28);
                using (var pen = new Pen(Color.White, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawLine(pen, 16, 16, 16, 7);
                    g.DrawLine(pen, 16, 16, 23, 19);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        protected override void ExitThreadCore()
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed) _settingsForm.Close();
            _tray.Visible = false;
            _tray.Dispose();
            _controller.Dispose();
            base.ExitThreadCore();
        }
    }
}
