namespace LeadTrack.Data;

public static class WorkTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Karachi");
    public static DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
    public static DateTime Utc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);
    public static DateTime Today => Utc(Local(DateTime.UtcNow).Date);
    public static string Money(decimal? amount) => amount is null ? "—" : "$" + amount.Value.ToString("N0");
}
