using System;
using System.Drawing;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

namespace SecondTaskbarClock
{
    /// <summary>
    /// Orchestrates everything on the UI thread: resolves the target monitor and its taskbar,
    /// decides visibility, computes the position next to the Windows clock and redraws.
    /// A 200 ms tick keeps the seconds accurate and re-validates geometry, so resolution,
    /// DPI, monitor (dis)connection, taskbar auto-hide and Explorer restarts all self-heal.
    /// </summary>
    public sealed class ClockController : IDisposable
    {
        // Base font sizes at 100 % (96 DPI), in pixels.
        private const float BaseTimePx = 13.5f;
        private const float BaseDatePx = 12f;

        private readonly ClockOverlay _overlay;
        private readonly TrayAnchorProbe _probe;
        private readonly Timer _timer;
        private AppSettings _settings;
        private IntPtr _taskbar;
        private Color _autoColor;
        private DateTime _autoColorReadAt = DateTime.MinValue;

        public string Status { get; private set; }
        public string TargetDescription { get; private set; }

        public AppSettings Settings
        {
            get { return _settings; }
            set { _settings = value.Clone(); _overlay.Invalidate(); Tick(); }
        }

        public ClockController(AppSettings settings)
        {
            _settings = settings.Clone();
            _overlay = new ClockOverlay();
            _overlay.EnvironmentChanged += delegate { OnEnvironmentChanged(); };
            _overlay.TimeChanged += delegate { ZoneClock.Refresh(); Tick(); };
            _probe = new TrayAnchorProbe();

            SystemEvents.DisplaySettingsChanged += OnSystemEvent;
            SystemEvents.UserPreferenceChanged += OnSystemEvent;
            SystemEvents.TimeChanged += OnTimeChanged;

            _timer = new Timer { Interval = 200 };
            _timer.Tick += delegate { Tick(); };
            _timer.Start();
            Tick();
        }

        /// <summary>Re-detect everything now (tray menu "Reposition").</summary>
        public void ForceRefresh()
        {
            _taskbar = IntPtr.Zero;
            OnEnvironmentChanged();
        }

        private void OnSystemEvent(object sender, EventArgs e) { OnEnvironmentChanged(); }
        private void OnTimeChanged(object sender, EventArgs e) { ZoneClock.Refresh(); Tick(); }

        private void OnEnvironmentChanged()
        {
            _autoColorReadAt = DateTime.MinValue;
            _overlay.Invalidate();
            _probe.RequestRefresh();
            Tick();
        }

        private void Tick()
        {
            try { TickCore(); }
            catch (Exception ex)
            {
                Status = "خطا: " + ex.Message;
                Log.Write("Tick failed: " + ex);
            }
        }

        private void TickCore()
        {
            var monitors = Monitors.GetAll();
            MonitorInfo target = Monitors.ResolveTarget(monitors, _settings.MonitorDevice);
            if (target == null)
            {
                TargetDescription = null;
                Hide(string.IsNullOrEmpty(_settings.MonitorDevice)
                    ? "مانیتور ثانویه‌ای متصل نیست."
                    : "مانیتور انتخاب‌شده (" + _settings.MonitorDevice + ") متصل نیست.");
                return;
            }
            TargetDescription = target.Describe();

            if (!TaskbarLocator.IsStillValid(_taskbar, target))
                _taskbar = TaskbarLocator.FindForMonitor(target);
            if (_taskbar == IntPtr.Zero)
            {
                Hide("روی " + target.ShortName + " هیچ Taskbarی پیدا نشد. در تنظیمات Taskbar ویندوز گزینه‌ی "
                     + "«Show my taskbar on all displays» را روشن کنید.");
                return;
            }

            RECT tb;
            if (!Native.GetWindowRect(_taskbar, out tb)) { _taskbar = IntPtr.Zero; Hide("Taskbar در دسترس نیست."); return; }
            _probe.SetTarget(_taskbar, tb);

            if (tb.Width < tb.Height) { Hide("Taskbar عمودی پشتیبانی نمی‌شود."); return; }
            if (!IsTaskbarShown(tb, target)) { Hide("Taskbar پنهان است (Auto-hide)."); return; }
            if (IsFullscreenAppOn(target)) { Hide("یک برنامه‌ی تمام‌صفحه روی این مانیتور باز است."); return; }

            double monitorScale = target.Scale;
            double fontScale = monitorScale * _settings.ScalePercent / 100.0;

            TrayAnchorProbe.Result anchor = _probe.Get(_taskbar, tb);
            int offset = (int)Math.Round(_settings.OffsetXPx * monitorScale);
            int anchorRight, minWidth = 0;
            bool over = _settings.Placement == Placement.OverClock;
            if (over)
            {
                // Sit exactly on the Windows clock button and be at least as wide, so it is fully covered.
                int clockLeft, clockRight;
                if (anchor != null && anchor.HasTrayItems) { clockLeft = anchor.ClockLeft; clockRight = anchor.ClockRight; }
                else TaskbarLocator.EstimateClock(tb, monitorScale, out clockLeft, out clockRight);
                anchorRight = clockRight + offset;
                minWidth = clockRight - clockLeft;
            }
            else
            {
                int trayLeft = anchor != null ? anchor.TrayLeft : TaskbarLocator.EstimateTrayLeft(_taskbar, tb, monitorScale);
                anchorRight = trayLeft - (int)Math.Round(_settings.GapPx * monitorScale) + offset;
            }

            DateTime now = ZoneClock.Now(_settings.TimeZoneId);
            var frame = new OverlayFrame
            {
                TimeText = ClockText.TimeLine(now, _settings.ShowSeconds, _settings.PersianDigits),
                DateText = ClockText.DateLine(now, _settings.Calendar, _settings.PersianDigits),
                DateRightToLeft = ClockText.IsRightToLeft(_settings.Calendar),
                TextColor = CurrentTextColor(),
                TimeFontPx = (float)Math.Round(BaseTimePx * fontScale, 1),
                DateFontPx = (float)Math.Round(BaseDatePx * fontScale, 1),
                AlignRight = _settings.AlignRight,
                AnchorRight = anchorRight,
                MinWidth = minWidth,
                Top = tb.Top,
                Height = tb.Height,
                // Covering the Windows clock only works with an opaque, taskbar-coloured background.
                MatchTaskbarBackground = over || _settings.MatchTaskbarBackground,
                TaskbarLeft = tb.Left,
                TaskbarRight = tb.Right
            };
            _overlay.Present(frame);
            _overlay.EnsureAbove(_taskbar);

            Status = "در حال نمایش روی مانیتور " + target.ShortName + "‏، "
                     + (anchor != null
                         ? (!anchor.HasTrayItems ? "در لبه‌ی راست Taskbar."
                            : over ? "روی ساعت ویندوز." : "کنار ساعت ویندوز.")
                         : "در حال شناسایی محل ساعت ویندوز…");
        }

        private void Hide(string reason)
        {
            _overlay.Hide();
            Status = reason;
        }

        private Color CurrentTextColor()
        {
            if (_settings.ColorMode == ColorMode.Custom) return _settings.CustomColor;
            if ((DateTime.UtcNow - _autoColorReadAt).TotalSeconds > 5)
            {
                _autoColor = TaskbarTheme.AutoTextColor();
                _autoColorReadAt = DateTime.UtcNow;
            }
            return _autoColor;
        }

        /// <summary>False while the taskbar is hidden or slid off-screen by auto-hide.</summary>
        private bool IsTaskbarShown(RECT tb, MonitorInfo monitor)
        {
            if (!Native.IsWindowVisible(_taskbar)) return false;
            RECT onScreen = RECT.Intersect(tb, monitor.Bounds);
            return onScreen.Height >= tb.Height * 0.6;
        }

        private bool IsFullscreenAppOn(MonitorInfo monitor)
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == _overlay.Handle || TaskbarLocator.IsShellWindow(fg)) return false;
            if (Native.MonitorFromWindow(fg, Native.MONITOR_DEFAULTTONEAREST) != monitor.Handle) return false;
            RECT r;
            if (!Native.GetWindowRect(fg, out r)) return false;
            RECT m = monitor.Bounds;
            return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
        }

        public void Dispose()
        {
            SystemEvents.DisplaySettingsChanged -= OnSystemEvent;
            SystemEvents.UserPreferenceChanged -= OnSystemEvent;
            SystemEvents.TimeChanged -= OnTimeChanged;
            _timer.Stop();
            _timer.Dispose();
            _probe.Dispose();
            _overlay.Dispose();
        }
    }
}
