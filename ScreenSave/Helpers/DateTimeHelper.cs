namespace ScreenSave.Helpers;

public static class DateTimeHelper
{
    public static DateTime ToUtc(DateTime value) => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
