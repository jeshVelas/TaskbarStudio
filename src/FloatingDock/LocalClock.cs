using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace FloatingDock;

internal sealed record ClockFace(DateTime Day, string Time, string ShortDate, string FullDate, string CompactTime, string MonthDay);

// Read the wall clock and user overrides afresh, including after missed broadcasts.
internal sealed class LocalClock(Func<DateTime>? localTime = null, Func<string?>? localeName = null)
{
    internal (ClockFace Face, int DelayMilliseconds) Read()
    {
        var now = localTime?.Invoke() ?? ReadWindowsTime();
        string? locale = localeName?.Invoke(); // null is LOCALE_NAME_USER_DEFAULT
        var time = new SystemTime(now);
        var buffer = new StringBuilder(256);
        const uint shortTime = 0x79; // LOCALE_SSHORTTIME
        uint defaults = locale == null ? 0 : 0x80000000u; // explicit locale in a fixture
        string? LocaleValue(uint type) => GetLocaleInfoEx(locale, type | defaults, buffer, buffer.Capacity) > 0
            ? buffer.ToString() : null;
        string? pattern = LocaleValue(shortTime);
        string hour = GetTimeFormatEx(locale, pattern == null ? 2u : 0u, in time, pattern, buffer, buffer.Capacity) > 0
            ? buffer.ToString() : now.ToString("t", CultureInfo.CurrentCulture);
        string Date(uint flags, string fallback) =>
            GetDateFormatEx(locale, flags | defaults, in time, null, buffer, buffer.Capacity, null) > 0
                ? buffer.ToString() : now.ToString(fallback, CultureInfo.CurrentCulture);
        string compactTime = hour;
        string? am = LocaleValue(0x28), pm = LocaleValue(0x29); // LOCALE_S1159, LOCALE_S2359
        if (!string.IsNullOrEmpty(am) && !string.IsNullOrEmpty(pm) &&
            StringInfo.GetNextTextElement(am) != StringInfo.GetNextTextElement(pm))
        {
            string marker = now.Hour < 12 ? am : pm;
            compactTime = hour.Replace(marker, StringInfo.GetNextTextElement(marker), StringComparison.Ordinal);
        }
        compactTime = string.Concat(compactTime.Where(c => !char.IsWhiteSpace(c)));
        string Part(string format) => GetDateFormatEx(locale, 0, in time, format, buffer, buffer.Capacity, null) > 0
            ? buffer.ToString() : now.ToString("%" + format, CultureInfo.CurrentCulture);
        string day = Part("d"), month = Part("M");
        string separator = LocaleValue(0x1d) ?? "/"; // LOCALE_SDATE
        bool dayFirst = LocaleValue(0x21) == "1"; // LOCALE_IDATE: DMY, versus MDY or YMD
        string monthDay = dayFirst ? day + separator + month : month + separator + day;
        var face = new ClockFace(now.Date, hour, Date(1, "d"), Date(2, "D"), compactTime, monthDay);
        return (face, 60000 - (now.Second * 1000 + now.Millisecond));
    }

    private static DateTime ReadWindowsTime()
    {
        GetLocalTime(out var local);
        return new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second, local.Millisecond);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemTime(DateTime value)
    {
        public ushort Year = (ushort)value.Year, Month = (ushort)value.Month, Weekday = (ushort)value.DayOfWeek,
            Day = (ushort)value.Day, Hour = (ushort)value.Hour, Minute = (ushort)value.Minute,
            Second = (ushort)value.Second, Millisecond = (ushort)value.Millisecond;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern void GetLocalTime(out SystemTime time);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetLocaleInfoEx(string? locale, uint type, StringBuilder result, int length);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetTimeFormatEx(string? locale, uint flags, in SystemTime time,
        string? format, StringBuilder result, int length);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetDateFormatEx(string? locale, uint flags, in SystemTime time,
        string? format, StringBuilder result, int length, string? reserved);
}
