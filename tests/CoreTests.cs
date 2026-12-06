using System;
using System.Globalization;
using SecondTaskbarClock;

// Console test runner for the calendar / time core. Built and run by build.ps1 -Test.
internal static class CoreTests
{
    private static int _failed;

    private static int Main()
    {
        // Known official dates (Iranian calendar centre / time.ir).
        Expect(2026, 12, 6, "1405/09/15");   // Sunday 15 Azar 1405
        Expect(2026, 3, 21, "1405/01/01");   // Nowruz 1405
        Expect(2026, 3, 20, "1404/12/29");
        Expect(2025, 3, 21, "1404/01/01");
        Expect(2025, 3, 20, "1403/12/30");   // 1403 is a leap year (30 Esfand exists)
        Expect(2024, 3, 20, "1403/01/01");
        Expect(2023, 3, 21, "1402/01/01");
        Expect(2022, 3, 21, "1401/01/01");
        Expect(2017, 3, 21, "1396/01/01");
        Expect(2000, 1, 1, "1378/10/11");
        Expect(2026, 9, 22, "1405/06/31");
        Expect(2026, 9, 23, "1405/07/01");
        Expect(2027, 3, 21, "1406/01/01");
        Check("1403 leap", Jalali.IsLeapYear(1403), true);
        Check("1404 leap", Jalali.IsLeapYear(1404), false);
        Check("1408 leap", Jalali.IsLeapYear(1408), true);

        // Day-to-day continuity over 1900..2100: every next day is exactly +1 in Jalali.
        var d = new DateTime(1900, 1, 1);
        var prev = Jalali.FromGregorian(d);
        int jumps = 0;
        for (d = d.AddDays(1); d.Year <= 2100; d = d.AddDays(1))
        {
            var cur = Jalali.FromGregorian(d);
            bool ok = (cur.Year == prev.Year && cur.Month == prev.Month && cur.Day == prev.Day + 1)
                      || (cur.Year == prev.Year && cur.Month == prev.Month + 1 && cur.Day == 1)
                      || (cur.Year == prev.Year + 1 && cur.Month == 1 && cur.Day == 1 && prev.Month == 12);
            if (!ok) { jumps++; if (jumps < 5) Console.WriteLine("  discontinuity at " + d.ToString("yyyy-MM-dd") + ": " + prev + " -> " + cur); }
            prev = cur;
        }
        Check("continuity 1900-2100", jumps, 0);

        // Informational: compare with .NET PersianCalendar (not used by the app).
        var pc = new PersianCalendar();
        int diffs = 0;
        for (d = new DateTime(1990, 1, 1); d.Year <= 2060; d = d.AddDays(1))
        {
            var j = Jalali.FromGregorian(d);
            if (pc.GetYear(d) != j.Year || pc.GetMonth(d) != j.Month || pc.GetDayOfMonth(d) != j.Day) diffs++;
        }
        Console.WriteLine("  info: days differing from System.Globalization.PersianCalendar (1990-2060): " + diffs);

        // Text formatting
        var sample = new DateTime(2026, 12, 6, 12, 45, 7);
        Check("time fa", ClockText.TimeLine(sample, false, true), "۱۲:۴۵");
        Check("time fa sec", ClockText.TimeLine(sample, true, true), "۱۲:۴۵:۰۷");
        Check("time en", ClockText.TimeLine(sample, false, false), "12:45");
        Check("date fa", ClockText.DateLine(sample, CalendarKind.Persian, true), "یکشنبه ۱۵ آذر ۱۴۰۵");
        Check("date fa latin digits", ClockText.DateLine(sample, CalendarKind.Persian, false), "یکشنبه 15 آذر 1405");
        Check("date gregorian", ClockText.DateLine(sample, CalendarKind.Gregorian, false), "Sunday 6 December 2026");

        // Any zone: real rules (DST included), independent of the local zone.
        var ny = ZoneClock.Get("Eastern Standard Time");
        Check("New York winter", TimeZoneInfo.ConvertTimeFromUtc(new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc), ny).ToString("HH:mm"), "07:00");
        Check("New York summer (DST)", TimeZoneInfo.ConvertTimeFromUtc(new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc), ny).ToString("HH:mm"), "08:00");
        Check("unknown zone falls back to local", ZoneClock.Get("No Such Zone").Id, TimeZoneInfo.Local.Id);

        var tz = ZoneClock.Get(ZoneClock.DefaultZoneId);
        Console.WriteLine("  info: Tehran zone id = " + tz.Id + ", local zone = " + TimeZoneInfo.Local.Id);
        var summerUtc = new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Utc);
        var winterUtc = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        Check("Tehran summer 2026 (no DST since 2022)", TimeZoneInfo.ConvertTimeFromUtc(summerUtc, tz).ToString("HH:mm"), "15:30");
        Check("Tehran winter 2026", TimeZoneInfo.ConvertTimeFromUtc(winterUtc, tz).ToString("HH:mm"), "15:30");
        var dst2021 = new DateTime(2021, 7, 1, 12, 0, 0, DateTimeKind.Utc);
        Check("Tehran summer 2021 (historical DST)", TimeZoneInfo.ConvertTimeFromUtc(dst2021, tz).ToString("HH:mm"), "16:30");

        Console.WriteLine(_failed == 0 ? "ALL TESTS PASSED" : (_failed + " TEST(S) FAILED"));
        return _failed == 0 ? 0 : 1;
    }

    private static void Expect(int y, int m, int day, string expected)
    {
        Check(string.Format("{0:0000}-{1:00}-{2:00}", y, m, day), Jalali.FromGregorian(new DateTime(y, m, day)).ToString(), expected);
    }

    private static void Check<T>(string name, T actual, T expected)
    {
        bool ok = Equals(actual, expected);
        if (!ok) _failed++;
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + name + (ok ? "" : "  expected=" + expected + " actual=" + actual));
    }
}
