namespace Lucene.Tests.Util;

public sealed class TimeUnits
{
    private TimeUnits()
    {
    }

    /// <summary>
    /// 1 second in milliseconds
    /// </summary>
    public const int Second = 1000;
    /// <summary>
    /// 1 minute in milliseconds
    /// </summary>
    public const int Minute = 60 * Second;
    /// <summary>
    /// 1 hour in milliseconds
    /// </summary>
    public const int Hour = 60 * Minute;
}
