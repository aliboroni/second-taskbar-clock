using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SecondTaskbarClock
{
    public sealed class MonitorInfo
    {
        public IntPtr Handle;
        public string DeviceName;     // e.g. \\.\DISPLAY2 (stable while the topology is unchanged)
        public string FriendlyName;   // adapter-reported monitor name
        public RECT Bounds;           // physical pixels, virtual-screen coordinates
        public RECT WorkArea;
        public bool IsPrimary;
        public int Dpi;               // effective DPI (96 = 100 %)

        public double Scale { get { return Dpi / 96.0; } }

        public string ShortName
        {
            get { return DeviceName != null && DeviceName.StartsWith(@"\\.\") ? DeviceName.Substring(4) : DeviceName; }
        }

        /// <summary>
        /// "ثانویه: DISPLAY2 · 1920×1080 · 100% · Dell P2722H (DP)". The Latin part is one
        /// left-to-right run closed with an LRM so it does not get reordered in RTL controls.
        /// </summary>
        public string Describe()
        {
            return (IsPrimary ? "اصلی" : "ثانویه") + ": "
                   + ShortName + " · " + Bounds.Width + "×" + Bounds.Height
                   + " · " + (int)Math.Round(Scale * 100) + "%"
                   + (string.IsNullOrEmpty(FriendlyName) ? "" : " · " + FriendlyName)
                   + "‎";
        }
    }

    /// <summary>Enumerates displays (physical pixels; the process is Per-Monitor-V2 DPI aware).</summary>
    public static class Monitors
    {
        public static List<MonitorInfo> GetAll()
        {
            var list = new List<MonitorInfo>();
            Native.MonitorEnumProc cb = delegate(IntPtr h, IntPtr hdc, ref RECT rc, IntPtr data)
            {
                var mi = FromHandle(h);
                if (mi != null) list.Add(mi);
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            // Deterministic order: primary first, then left-to-right.
            list.Sort(delegate(MonitorInfo a, MonitorInfo b)
            {
                if (a.IsPrimary != b.IsPrimary) return a.IsPrimary ? -1 : 1;
                int c = a.Bounds.Left.CompareTo(b.Bounds.Left);
                return c != 0 ? c : a.Bounds.Top.CompareTo(b.Bounds.Top);
            });
            return list;
        }

        public static MonitorInfo FromHandle(IntPtr hMonitor)
        {
            var info = new MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(MONITORINFOEX)) };
            if (!Native.GetMonitorInfo(hMonitor, ref info)) return null;

            uint dx, dy;
            int dpi = Native.GetDpiForMonitor(hMonitor, 0 /*MDT_EFFECTIVE_DPI*/, out dx, out dy) == 0 ? (int)dx : 96;

            return new MonitorInfo
            {
                Handle = hMonitor,
                DeviceName = info.szDevice,
                FriendlyName = FriendlyNameOf(info.szDevice),
                Bounds = info.rcMonitor,
                WorkArea = info.rcWork,
                IsPrimary = (info.dwFlags & Native.MONITORINFOF_PRIMARY) != 0,
                Dpi = dpi
            };
        }

        /// <summary>
        /// Resolves the configured target. Empty setting = automatic: the first secondary monitor.
        /// Returns null when the target is not connected (the clock is then hidden).
        /// </summary>
        public static MonitorInfo ResolveTarget(List<MonitorInfo> all, string configuredDevice)
        {
            if (!string.IsNullOrEmpty(configuredDevice))
            {
                foreach (var m in all)
                    if (string.Equals(m.DeviceName, configuredDevice, StringComparison.OrdinalIgnoreCase)) return m;
                return null;
            }
            foreach (var m in all)
                if (!m.IsPrimary) return m;
            return null;
        }

        private static string FriendlyNameOf(string adapterDevice)
        {
            try
            {
                var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE)) };
                if (Native.EnumDisplayDevices(adapterDevice, 0, ref dd, 0)) return dd.DeviceString;
            }
            catch (Exception) { }
            return null;
        }
    }
}
