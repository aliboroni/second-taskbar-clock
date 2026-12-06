using System;
using System.Globalization;

namespace SecondTaskbarClock
{
    public enum CalendarKind
    {
        Persian,    // یکشنبه ۱۵ آذر ۱۴۰۵
        Gregorian   // Sunday 6 December 2026
    }

    /// <summary>
    /// Current time in any time zone, independent of the Windows time zone. Uses the real
    /// zone rules from the Windows time zone database (daylight saving, historical changes),
    /// never a hard-coded offset. Ids are Windows ids, e.g. "Iran Standard Time" (= IANA Asia/Tehran).
    /// </summary>
    public static class ZoneClock
    {
        public const string DefaultZoneId = "Iran Standard Time";

        private static readonly object Sync = new object();
        private static string _id;
        private static TimeZoneInfo _zone;

        public static TimeZoneInfo Get(string id)
        {
            lock (Sync)
            {
                if (_zone == null || _id != id)
                {
                    _zone = Resolve(id);
                    _id = id;
                }
                return _zone;
            }
        }

        public static DateTime Now(string id)
        {
            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Get(id));
        }

        /// <summary>Call when Windows reports a time / time-zone data change.</summary>
        public static void Refresh()
        {
            TimeZoneInfo.ClearCachedData();
            lock (Sync) { _zone = null; }
        }

        private static TimeZoneInfo Resolve(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            Log.Write("Time zone '" + id + "' not found; falling back to the local zone.");
            return TimeZoneInfo.Local;
        }
    }

    /// <summary>Builds the two display lines.</summary>
    public static class ClockText
    {
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

        public static string TimeLine(DateTime now, bool showSeconds, bool persianDigits)
        {
            string s = now.ToString(showSeconds ? "HH:mm:ss" : "HH:mm", CultureInfo.InvariantCulture);
            return PersianText.Digits(s, persianDigits);
        }

        public static string DateLine(DateTime now, CalendarKind calendar, bool persianDigits)
        {
            string s;
            if (calendar == CalendarKind.Gregorian)
            {
                s = now.ToString("dddd d MMMM yyyy", English);                 // Sunday 6 December 2026
            }
            else
            {
                JalaliDate j = Jalali.FromGregorian(now);                         // یکشنبه ۱۵ آذر ۱۴۰۵
                s = PersianText.WeekDayName(now.DayOfWeek) + " " + j.Day + " " + PersianText.MonthName(j.Month) + " " + j.Year;
            }
            return PersianText.Digits(s, persianDigits);
        }

        public static bool IsRightToLeft(CalendarKind calendar) { return calendar == CalendarKind.Persian; }
    }
}
