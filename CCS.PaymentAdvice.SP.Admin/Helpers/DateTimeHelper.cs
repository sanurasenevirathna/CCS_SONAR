namespace CCS.PaymentAdvice.SP.Admin.Helpers;

public static class DateTimeHelper
{
    private static readonly TimeZoneInfo SriLankaTimeZone = GetSriLankaTimeZone();

    private static TimeZoneInfo GetSriLankaTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Sri Lanka Standard Time"); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Colombo"); }
    }

    public static DateTime ToSriLankaTime(this DateTime utcDateTime)
    {
        if (utcDateTime.Kind == DateTimeKind.Unspecified)
            utcDateTime = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utcDateTime, SriLankaTimeZone);
    }

    public static string ToSriLankaString(this DateTime utcDateTime, string format = "MMM dd, yyyy HH:mm")
    {
        return ToSriLankaTime(utcDateTime).ToString(format);
    }

    public static string ToSriLankaString(this DateTime? utcDateTime, string format = "MMM dd, yyyy HH:mm", string fallback = "N/A")
    {
        return utcDateTime.HasValue ? utcDateTime.Value.ToSriLankaString(format) : fallback;
    }

    public static string TimeZoneLabel => "Sri Lanka (UTC+5:30)";
}
