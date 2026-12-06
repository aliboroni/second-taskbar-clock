using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Automation;

namespace SecondTaskbarClock
{
    /// <summary>Finds the Explorer taskbar window that lives on a given monitor.</summary>
    public static class TaskbarLocator
    {
        public const string PrimaryClass = "Shell_TrayWnd";
        public const string SecondaryClass = "Shell_SecondaryTrayWnd";

        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.Ordinal)
        {
            PrimaryClass, SecondaryClass, "Progman", "WorkerW",
            "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland"
        };

        /// <summary>Returns IntPtr.Zero when that monitor has no taskbar
        /// (e.g. "Show my taskbar on all displays" is off).</summary>
        public static IntPtr FindForMonitor(MonitorInfo monitor)
        {
            IntPtr found = IntPtr.Zero;
            Native.EnumWindowsProc cb = delegate(IntPtr h, IntPtr l)
            {
                string cls = Native.ClassNameOf(h);
                if (cls != PrimaryClass && cls != SecondaryClass) return true;
                if (Native.MonitorFromWindow(h, Native.MONITOR_DEFAULTTONEAREST) == monitor.Handle)
                {
                    found = h;
                    return false;
                }
                return true;
            };
            Native.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return found;
        }

        public static bool IsStillValid(IntPtr taskbar, MonitorInfo monitor)
        {
            if (taskbar == IntPtr.Zero || !Native.IsWindow(taskbar)) return false;
            string cls = Native.ClassNameOf(taskbar);
            return (cls == PrimaryClass || cls == SecondaryClass)
                   && Native.MonitorFromWindow(taskbar, Native.MONITOR_DEFAULTTONEAREST) == monitor.Handle;
        }

        public static bool IsShellWindow(IntPtr hWnd)
        {
            return ShellClasses.Contains(Native.ClassNameOf(hWnd));
        }

        /// <summary>Win32-only estimate of the left edge of the tray/clock area,
        /// used until UI Automation has answered.</summary>
        public static int EstimateTrayLeft(IntPtr taskbar, RECT taskbarRect, double scale)
        {
            IntPtr notify = Native.FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
            RECT r;
            if (notify != IntPtr.Zero && Native.GetWindowRect(notify, out r) && !r.IsEmpty) return r.Left;
            // Secondary taskbar on Windows 11: clock button (~70 px) + show-desktop strip (~8 px).
            return taskbarRect.Right - (int)Math.Round(78 * scale);
        }

        /// <summary>Win32-only estimate of the Windows clock button (Windows 11 layout).</summary>
        public static void EstimateClock(RECT taskbarRect, double scale, out int left, out int right)
        {
            right = taskbarRect.Right - (int)Math.Round(8 * scale);
            left = right - (int)Math.Round(70 * scale);
        }
    }

    /// <summary>
    /// Locates the left edge of the system-tray / clock buttons of a taskbar through
    /// UI Automation (Windows 11 draws the taskbar with XAML, so those buttons are not HWNDs).
    /// Runs on its own MTA thread so a slow Explorer never stalls the clock.
    /// </summary>
    public sealed class TrayAnchorProbe : IDisposable
    {
        public sealed class Result
        {
            public IntPtr Taskbar;
            public RECT TaskbarRect;
            public bool HasTrayItems;  // false => no clock/tray on that taskbar: use its right edge
            public int TrayLeft;       // left edge of the whole tray group
            public int ClockLeft;      // the rightmost tray button (= the Windows clock)
            public int ClockRight;
        }

        private readonly object _sync = new object();
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly Thread _thread;
        private volatile bool _stop;
        private IntPtr _taskbar;
        private RECT _taskbarRect;
        private Result _result;

        public TrayAnchorProbe()
        {
            _thread = new Thread(Loop) { IsBackground = true, Name = "TrayAnchorProbe" };
            _thread.SetApartmentState(ApartmentState.MTA);
            _thread.Start();
        }

        /// <summary>Tell the probe which taskbar to watch; re-queries at once when it changed.</summary>
        public void SetTarget(IntPtr taskbar, RECT rect)
        {
            bool changed;
            lock (_sync)
            {
                changed = taskbar != _taskbar || !rect.Equals(_taskbarRect);
                _taskbar = taskbar;
                _taskbarRect = rect;
            }
            if (changed) _wake.Set();
        }

        public void RequestRefresh() { _wake.Set(); }

        /// <summary>Latest result, only if it belongs to the given taskbar geometry.</summary>
        public Result Get(IntPtr taskbar, RECT rect)
        {
            lock (_sync)
            {
                if (_result != null && _result.Taskbar == taskbar && _result.TaskbarRect.Equals(rect)) return _result;
                return null;
            }
        }

        private void Loop()
        {
            while (!_stop)
            {
                _wake.WaitOne(3000);   // periodic re-check catches tray icons appearing / clock width changes
                if (_stop) break;

                IntPtr tb; RECT rect;
                lock (_sync) { tb = _taskbar; rect = _taskbarRect; }
                if (tb == IntPtr.Zero) continue;

                Result r = Query(tb, rect);
                if (r == null) continue;

                // The UI thread polls Get() several times per second, so no cross-thread callback is needed.
                lock (_sync) { _result = r; }
            }
        }

        private static Result Query(IntPtr taskbar, RECT rect)
        {
            try
            {
                AutomationElement root = AutomationElement.FromHandle(taskbar);
                // Windows 11: every tray element (chevron, icons, clock, show-desktop) has AutomationId "SystemTrayIcon".
                AutomationElementCollection items = root.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "SystemTrayIcon"));

                int left = int.MaxValue;
                int clockLeft = rect.Right, clockRight = int.MinValue;
                foreach (AutomationElement e in items)
                {
                    var c = e.Current;
                    if (c.IsOffscreen) continue;
                    string cls = c.ClassName ?? "";
                    if (cls.IndexOf("ShowDesktop", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    System.Windows.Rect b = c.BoundingRectangle;
                    if (b.IsEmpty || b.Width < 1) continue;
                    // Only elements that are actually inside this taskbar strip.
                    if (b.Left < rect.Left || b.Right > rect.Right + 1) continue;
                    left = Math.Min(left, (int)Math.Floor(b.Left));
                    if ((int)Math.Ceiling(b.Right) > clockRight)
                    {
                        clockRight = (int)Math.Ceiling(b.Right);
                        clockLeft = (int)Math.Floor(b.Left);
                    }
                }

                bool any = left != int.MaxValue;
                return new Result
                {
                    Taskbar = taskbar,
                    TaskbarRect = rect,
                    HasTrayItems = any,
                    TrayLeft = any ? left : rect.Right,
                    ClockLeft = any ? clockLeft : rect.Right,
                    ClockRight = any ? clockRight : rect.Right
                };
            }
            catch (Exception ex)
            {
                Log.Write("UIA tray query failed: " + ex.Message);
                return null;
            }
        }

        public void Dispose()
        {
            _stop = true;
            _wake.Set();
        }
    }
}
