using System;
using System.Text;

namespace SecondTaskbarClock
{
    /// <summary>A date in the Persian (Jalali / Solar Hijri) calendar.</summary>
    public struct JalaliDate
    {
        public readonly int Year;
        public readonly int Month;  // 1..12
        public readonly int Day;    // 1..31

        public JalaliDate(int year, int month, int day)
        {
            Year = year; Month = month; Day = day;
        }

        public override string ToString()
        {
            return Year.ToString("0000") + "/" + Month.ToString("00") + "/" + Day.ToString("00");
        }
    }

    /// <summary>
    /// Gregorian -> Jalali conversion based on the astronomical-break-table algorithm
    /// used by jalaali-js (Borkowski). Exact for Jalali years -61..3177, which includes
    /// every date this clock will ever show. It deliberately does NOT use
    /// System.Globalization.PersianCalendar, whose arithmetic leap rule has disagreed
    /// with the official Iranian calendar in some years on older frameworks.
    /// </summary>
    public static class Jalali
    {
        private static readonly int[] Breaks =
        {
            -61, 9, 38, 199, 426, 686, 756, 818, 1111, 1181, 1210,
            1635, 2060, 2097, 2192, 2262, 2324, 2394, 2456, 3178
        };

        public static JalaliDate FromGregorian(DateTime date)
        {
            return FromJulianDay(GregorianToJdn(date.Year, date.Month, date.Day));
        }

        public static bool IsLeapYear(int jy)
        {
            int leap, gy, march;
            JalCal(jy, out leap, out gy, out march);
            return leap == 0;
        }

        public static int GregorianToJdn(int gy, int gm, int gd)
        {
            int d = ((gy + (gm - 8) / 6 + 100100) * 1461) / 4
                    + (153 * ((gm + 9) % 12) + 2) / 5
                    + gd - 34840408;
            d = d - ((gy + 100100 + (gm - 8) / 6) / 100 * 3) / 4 + 752;
            return d;
        }

        public static void JdnToGregorian(int jdn, out int gy, out int gm, out int gd)
        {
            int j = 4 * jdn + 139361631;
            j = j + (4 * jdn + 183187720) / 146097 * 3 / 4 * 4 - 3908;
            int i = (j % 1461) / 4 * 5 + 308;
            gd = (i % 153) / 5 + 1;
            gm = (i / 153) % 12 + 1;
            gy = j / 1461 - 100100 + (8 - gm) / 6;
        }

        private static JalaliDate FromJulianDay(int jdn)
        {
            int gy, gm, gd;
            JdnToGregorian(jdn, out gy, out gm, out gd);

            int jy = gy - 621;
            int leap, gyy, march;
            JalCal(jy, out leap, out gyy, out march);

            int firstDayOfYear = GregorianToJdn(gy, 3, march);   // 1 Farvardin
            int k = jdn - firstDayOfYear;
            if (k >= 0)
            {
                if (k <= 185)
                    return new JalaliDate(jy, 1 + k / 31, k % 31 + 1);
                k -= 186;
            }
            else
            {
                jy -= 1;
                k += 179;
                if (leap == 1) k += 1;
            }
            return new JalaliDate(jy, 7 + k / 30, k % 30 + 1);
        }

        /// <summary>
        /// leap: number of years since the last leap year (0 = this year is leap).
        /// march: the March day of the Gregorian year (jy+621) on which Farvardin 1 falls.
        /// </summary>
        private static void JalCal(int jy, out int leap, out int gy, out int march)
        {
            int bl = Breaks.Length;
            gy = jy + 621;
            int leapJ = -14;
            int jp = Breaks[0];
            int jump = 0;

            if (jy < jp || jy >= Breaks[bl - 1])
                throw new ArgumentOutOfRangeException("jy", "Jalali year out of supported range: " + jy);

            for (int i = 1; i < bl; i++)
            {
                int jm = Breaks[i];
                jump = jm - jp;
                if (jy < jm) break;
                leapJ = leapJ + jump / 33 * 8 + (jump % 33) / 4;
                jp = jm;
            }

            int n = jy - jp;
            leapJ = leapJ + n / 33 * 8 + ((n % 33) + 3) / 4;
            if (jump % 33 == 4 && jump - n == 4) leapJ += 1;

            int leapG = gy / 4 - (gy / 100 + 1) * 3 / 4 - 150;
            march = 20 + leapJ - leapG;

            if (jump - n < 6) n = n - jump + (jump + 4) / 33 * 33;
            leap = (((n + 1) % 33) - 1) % 4;
            if (leap == -1) leap = 4;
        }
    }

    /// <summary>Persian names and digit shaping.</summary>
    public static class PersianText
    {
        private const string Zwnj = "‌";

        // Indexed by System.DayOfWeek (Sunday = 0).
        private static readonly string[] WeekDays =
        {
            "یکشنبه", "دوشنبه", "سه" + Zwnj + "شنبه", "چهارشنبه", "پنجشنبه", "جمعه", "شنبه"
        };

        private static readonly string[] Months =
        {
            "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور",
            "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"
        };

        public static string WeekDayName(DayOfWeek day) { return WeekDays[(int)day]; }

        public static string MonthName(int month) { return Months[month - 1]; }

        /// <summary>Replaces ASCII digits with Extended Arabic-Indic (Persian) digits U+06F0..U+06F9.</summary>
        public static string ToPersianDigits(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
                sb.Append(c >= '0' && c <= '9' ? (char)('۰' + (c - '0')) : c);
            return sb.ToString();
        }

        public static string Digits(string s, bool persian)
        {
            return persian ? ToPersianDigits(s) : s;
        }
    }
}
