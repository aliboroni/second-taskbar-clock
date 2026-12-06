using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace SecondTaskbarClock
{
    public enum ColorMode { Auto, Custom }

    /// <summary>BesideClock = left of the Windows clock; OverClock = exactly on top of it (covers it).</summary>
    public enum Placement { BesideClock, OverClock }

    /// <summary>User settings, stored as key=value text in %APPDATA%\SecondTaskbarClock\settings.ini.</summary>
    public sealed class AppSettings
    {
        public string TimeZoneId = ZoneClock.DefaultZoneId;   // Windows time zone id
        public CalendarKind Calendar = CalendarKind.Persian;
        public string MonitorDevice = "";       // "" = automatic (first secondary monitor)
        public ColorMode ColorMode = ColorMode.Auto;
        public Color CustomColor = Color.White;
        public bool PersianDigits = true;
        public bool ShowSeconds = false;
        public bool AlignRight = false;         // false = centred
        public int ScalePercent = 100;          // 70..160
        public int GapPx = 6;                   // gap to the Windows clock, in 100 %-pixels
        public int OffsetXPx = 0;               // manual nudge, + = right, in 100 %-pixels
        public Placement Placement = Placement.BesideClock;
        public bool MatchTaskbarBackground = false;   // false = fully transparent

        public static string Folder
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SecondTaskbarClock"); }
        }

        public static string FilePath { get { return Path.Combine(Folder, "settings.ini"); } }

        /// <summary>Settings file of the 1.x/2.0 builds, when the app was called "Tehran Taskbar Clock".</summary>
        private static string LegacyFilePath
        {
            get
            {
                return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                                 "TehranTaskbarClock"), "settings.ini");
            }
        }

        public AppSettings Clone() { return (AppSettings)MemberwiseClone(); }

        public static AppSettings Load()
        {
            var s = new AppSettings();
            try
            {
                string path = File.Exists(FilePath) ? FilePath : File.Exists(LegacyFilePath) ? LegacyFilePath : null;
                if (path == null) return s;
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    int eq = line.IndexOf('=');
                    if (eq > 0) map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
                string v;
                if (map.TryGetValue("TimeZoneId", out v) && v.Length > 0) s.TimeZoneId = v;
                if (map.TryGetValue("Calendar", out v)) s.Calendar = v.Equals("Gregorian", StringComparison.OrdinalIgnoreCase) ? CalendarKind.Gregorian : CalendarKind.Persian;
                if (map.TryGetValue("MonitorDevice", out v)) s.MonitorDevice = v;
                if (map.TryGetValue("ColorMode", out v)) s.ColorMode = v.Equals("Custom", StringComparison.OrdinalIgnoreCase) ? ColorMode.Custom : ColorMode.Auto;
                if (map.TryGetValue("CustomColor", out v)) s.CustomColor = ParseColor(v, s.CustomColor);
                if (map.TryGetValue("PersianDigits", out v)) s.PersianDigits = ParseBool(v, s.PersianDigits);
                if (map.TryGetValue("ShowSeconds", out v)) s.ShowSeconds = ParseBool(v, s.ShowSeconds);
                if (map.TryGetValue("AlignRight", out v)) s.AlignRight = ParseBool(v, s.AlignRight);
                if (map.TryGetValue("ScalePercent", out v)) s.ScalePercent = Clamp(ParseInt(v, s.ScalePercent), 70, 160);
                if (map.TryGetValue("GapPx", out v)) s.GapPx = Clamp(ParseInt(v, s.GapPx), 0, 400);
                if (map.TryGetValue("OffsetXPx", out v)) s.OffsetXPx = Clamp(ParseInt(v, s.OffsetXPx), -2000, 2000);
                if (map.TryGetValue("Placement", out v)) s.Placement = v.Equals("OverClock", StringComparison.OrdinalIgnoreCase) ? Placement.OverClock : Placement.BesideClock;
                if (map.TryGetValue("MatchTaskbarBackground", out v)) s.MatchTaskbarBackground = ParseBool(v, s.MatchTaskbarBackground);
            }
            catch (Exception ex) { Log.Write("Settings load failed: " + ex.Message); }
            return s;
        }

        public void Save()
        {
            Directory.CreateDirectory(Folder);
            var sb = new StringBuilder();
            sb.AppendLine("# Second Taskbar Clock settings");
            sb.AppendLine("TimeZoneId=" + TimeZoneId);
            sb.AppendLine("Calendar=" + Calendar);
            sb.AppendLine("MonitorDevice=" + MonitorDevice);
            sb.AppendLine("ColorMode=" + ColorMode);
            sb.AppendLine("CustomColor=#" + (CustomColor.ToArgb() & 0xFFFFFF).ToString("X6"));
            sb.AppendLine("PersianDigits=" + PersianDigits);
            sb.AppendLine("ShowSeconds=" + ShowSeconds);
            sb.AppendLine("AlignRight=" + AlignRight);
            sb.AppendLine("ScalePercent=" + ScalePercent);
            sb.AppendLine("GapPx=" + GapPx);
            sb.AppendLine("OffsetXPx=" + OffsetXPx);
            sb.AppendLine("Placement=" + Placement);
            sb.AppendLine("MatchTaskbarBackground=" + MatchTaskbarBackground);
            File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
        }

        private static bool ParseBool(string v, bool d) { bool b; return bool.TryParse(v, out b) ? b : d; }
        private static int ParseInt(string v, int d) { int i; return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) ? i : d; }
        private static int Clamp(int v, int lo, int hi) { return Math.Max(lo, Math.Min(hi, v)); }

        private static Color ParseColor(string v, Color d)
        {
            v = v.TrimStart('#');
            int rgb;
            if (v.Length == 6 && int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb))
                return Color.FromArgb(255, Color.FromArgb(rgb));
            return d;
        }
    }

    /// <summary>Windows 11 taskbar text colour, following the system (taskbar) theme.</summary>
    public static class TaskbarTheme
    {
        // Windows 11 TextFillColorPrimary: light theme = black @ ~90 % opacity, dark theme = white.
        private static readonly Color LightThemeText = Color.FromArgb(0xE4, 0, 0, 0);
        private static readonly Color DarkThemeText = Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF);

        public static Color AutoTextColor()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k != null)
                    {
                        // An accent-coloured taskbar is always drawn in the dark style.
                        object prevalence = k.GetValue("ColorPrevalence");
                        if (prevalence is int && (int)prevalence == 1) return DarkThemeText;
                        object light = k.GetValue("SystemUsesLightTheme");
                        if (light is int && (int)light == 1) return LightThemeText;
                    }
                }
            }
            catch (Exception) { }
            return DarkThemeText;
        }
    }

    /// <summary>Start-with-Windows via HKCU\...\Run (no admin rights, no scheduled task).</summary>
    public static class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "SecondTaskbarClock";
        private const string LegacyValueName = "TehranTaskbarClock";

        /// <summary>
        /// Replaces a start-up entry left by the old "Tehran Taskbar Clock" build with one for this exe,
        /// and re-points our own entry if the exe was moved.
        /// </summary>
        public static void Migrate(string exePath)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    bool wanted = k.GetValue(ValueName) != null;
                    if (k.GetValue(LegacyValueName) != null)
                    {
                        k.DeleteValue(LegacyValueName);
                        wanted = true;
                    }
                    if (wanted) k.SetValue(ValueName, "\"" + exePath + "\"");
                }
            }
            catch (Exception ex) { Log.Write("Autostart migration failed: " + ex.Message); }
        }

        public static bool IsEnabled
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(ValueName) != null;
            }
        }

        public static void Set(bool enabled, string exePath)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) k.SetValue(ValueName, "\"" + exePath + "\"");
                else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName);
            }
        }
    }

    public static class Log
    {
        private static readonly object Sync = new object();

        public static void Write(string message)
        {
            try
            {
                lock (Sync)
                {
                    Directory.CreateDirectory(AppSettings.Folder);
                    string path = Path.Combine(AppSettings.Folder, "log.txt");
                    var fi = new FileInfo(path);
                    if (fi.Exists && fi.Length > 256 * 1024) fi.Delete();
                    File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + message + Environment.NewLine);
                }
            }
            catch (Exception) { }
        }
    }
}
