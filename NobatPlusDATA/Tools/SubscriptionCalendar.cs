using System.Globalization;

namespace NobatPlusDATA.Tools;

public static class SubscriptionCalendar
{
    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.TryFindSystemTimeZoneById("Asia/Tehran", out var tehran)
        ? tehran : TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");

    public static DateTime ToTehranTime(DateTime storedUtc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(storedUtc, DateTimeKind.Utc), Tehran);

    public static DateTime AddMonthsInTehran(DateTime startUtc, int months)
    {
        var localStart = ToTehranTime(startUtc);
        var localEnd = new PersianCalendar().AddMonths(localStart, months);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localEnd, DateTimeKind.Unspecified), Tehran);
    }

    public static DateTime? AsUtc(DateTime? storedUtc) =>
        storedUtc.HasValue ? DateTime.SpecifyKind(storedUtc.Value, DateTimeKind.Utc) : null;
}
