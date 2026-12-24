namespace Lucene.Documents;

/// <summary>
/// <para>
/// Provides support for converting dates to strings and vice-versa. The strings are structured so
/// that lexicographic sorting orders them by date, which makes them suitable for use as field values
/// and search terms.
/// </para>
/// <para>
/// This class also helps you to limit the resolution of your dates. Do not save dates with a
/// finer resolution than you really need, as then <see cref="Lucene.Search.TermRangeQuery"/> and <see cref="Lucene.Search.PrefixQuery"/>
/// will require more memory and become slower.
/// </para>
/// <para>
/// Another approach is <see cref="LongPoint"/>, which indexes the values in sorted order. For indexing
/// a <c>Date</c> or <see cref="Calendar"/>, just get the unix timestamp as <c>long</c> using <c>Date.GetTime</c> or <c>Calendar.GetTimeInMillis</c> and index this as a numeric value with <see cref="LongPoint"/> and use <c>Lucene.Search.PointRangeQuery</c> to query it.
/// </para>
/// </summary>
public class DateTools
{
    internal static readonly TimeZoneInfo GMT = TimeZoneInfo.FindSystemTimeZoneById("GMT");
    private static readonly ThreadLocal<Calendar> TL_CAL = new ThreadLocal<Calendar>(() => Calendar.GetInstance(GMT, Locale.ROOT));

    // indexed by format length
    private static readonly ThreadLocal<SimpleDateFormat[]> TL_FORMATS = new ThreadLocal<SimpleDateFormat[]>(() =>
    {
        SimpleDateFormat[] arr = new SimpleDateFormat[((int)Resolution.MILLISECOND) + 1];
        foreach (Resolution resolution in Enum.GetValues<Resolution>())
        {
            arr[(int)resolution] = (SimpleDateFormat)resolution.Format().Clone();
        }

        return arr;
    });

    // cannot create, the class has static methods only
    private DateTools()
    {
    }

    /// <summary>
    /// Converts a Date to a string suitable for indexing.
    /// </summary>
    /// <param name="date">the date to be converted</param>
    /// <param name="resolution">the desired resolution, see <c>Round(long, Resolution)</c></param>
    /// <returns>a string in format <c>yyyyMMddHHmmssSSS</c> or shorter, depending on <c>resolution</c>; using GMT as timezone</returns>
    public static string DateToString(DateTime date, Resolution? resolution)
    {
        return TimeToString(date.GetTime(), resolution);
    }

    /// <summary>
    /// Converts a millisecond time to a string suitable for indexing.
    /// </summary>
    /// <param name="time">the date expressed as milliseconds since January 1, 1970, 00:00:00 GMT</param>
    /// <param name="resolution">the desired resolution, see <c>Round(long, Resolution)</c></param>
    /// <returns>a string in format <c>yyyyMMddHHmmssSSS</c> or shorter, depending on <c>resolution</c>; using GMT as timezone</returns>
    public static string TimeToString(long time, Resolution? resolution)
    {
        DateTime date = Round(time, resolution).AsMsDateTime();
        return TL_FORMATS.Value[(int)resolution].Format(date);
    }

    /// <summary>
    /// Converts a string produced by <c>timeToString</c> or <c>dateToString</c> back to a
    /// time, represented as the number of milliseconds since January 1, 1970, 00:00:00 GMT.
    /// </summary>
    /// <param name="dateString">the date string to be converted</param>
    /// <returns>the number of milliseconds since January 1, 1970, 00:00:00 GMT</returns>
    /// <exception cref="FormatException">if <c>dateString</c> is not in the expected format</exception>
    public static long StringToTime(string dateString)
    {
        return StringToDate(dateString).GetTime();
    }

    /// <summary>
    /// Converts a string produced by <c>timeToString</c> or <c>dateToString</c> back to a
    /// time, represented as a Date object.
    /// </summary>
    /// <param name="dateString">the date string to be converted</param>
    /// <returns>the parsed time as a Date object</returns>
    /// <exception cref="FormatException">if <c>dateString</c> is not in the expected format</exception>
    public static DateTime StringToDate(string dateString)
    {
        try
        {
            return TL_FORMATS.Value[dateString.Length].Parse(dateString);
        }
        catch (Exception e)
        {
            ParseException ex = new ParseException("Input is not a valid date string: " + dateString, 0, e);
            throw ex;
        }
    }

    /// <summary>
    /// Limit a date's resolution. For example, the date <c>2004-09-21 13:50:11</c> will be
    /// changed to <c>2004-09-01 00:00:00</c> when using <c>Resolution.MONTH</c>.
    /// </summary>
    /// <param name="resolution">The desired resolution of the date to be returned</param>
    /// <returns>the date with all values more precise than <c>resolution</c> set to 0 or 1</returns>
    public static DateTime Round(DateTime date, Resolution? resolution)
    {
        return Round(date.GetTime(), resolution).AsMsDateTime();
    }

    /// <summary>
    /// Limit a date's resolution. For example, the date <c>1095767411000</c> (which represents
    /// 2004-09-21 13:50:11) will be changed to <c>1093989600000</c> (2004-09-01 00:00:00) when
    /// using <c>Resolution.MONTH</c>.
    /// </summary>
    /// <param name="resolution">The desired resolution of the date to be returned</param>
    /// <returns>the date with all values more precise than <c>resolution</c> set to 0 or 1,
    ///     expressed as milliseconds since January 1, 1970, 00:00:00 GMT</returns>
    public static long Round(long time, Resolution? resolution)
    {
        Calendar calInstance = TL_CAL.Value;
        calInstance.SetTimeInMillis(time);
        switch (resolution)
        {
            case Resolution.YEAR:
                calInstance[Calendar.MONTH] = 0;
                calInstance[Calendar.DAY_OF_MONTH] = 1;
                calInstance[Calendar.HOUR_OF_DAY] = 0;
                calInstance[Calendar.MINUTE] = 0;
                calInstance[Calendar.SECOND] = 0;
                calInstance[Calendar.MILLISECOND] = 0;
                break;
            case Resolution.MONTH:
                calInstance[Calendar.DAY_OF_MONTH] = 1;
                calInstance[Calendar.HOUR_OF_DAY] = 0;
                calInstance[Calendar.MINUTE] = 0;
                calInstance[Calendar.SECOND] = 0;
                calInstance[Calendar.MILLISECOND] = 0;
                break;
            case Resolution.DAY:
                calInstance[Calendar.HOUR_OF_DAY] = 0;
                calInstance[Calendar.MINUTE] = 0;
                calInstance[Calendar.SECOND] = 0;
                calInstance[Calendar.MILLISECOND] = 0;
                break;
            case Resolution.HOUR:
                calInstance[Calendar.MINUTE] = 0;
                calInstance[Calendar.SECOND] = 0;
                calInstance[Calendar.MILLISECOND] = 0;
                break;
            case Resolution.MINUTE:
                calInstance[Calendar.SECOND] = 0;
                calInstance[Calendar.MILLISECOND] = 0;
                break;
            case Resolution.SECOND:
                calInstance[Calendar.MILLISECOND] = 0;
                break;
            case Resolution.MILLISECOND:
                // don't cut off anything
                break;
            default:
                throw new ArgumentException("unknown resolution " + resolution);
        }

        return calInstance.GetTimeInMillis();
    }

    /// <summary>
    /// Specifies the time granularity.
    /// </summary>
    public enum Resolution
    {
        // /**
        //  * Limit a date's resolution to year granularity.
        //  */
        // YEAR(4)
        /// <summary>
        /// Limit a date's resolution to year granularity.
        /// </summary>
        YEAR = 4,
        // /**
        //  * Limit a date's resolution to month granularity.
        //  */
        // MONTH(6)
        /// <summary>
        /// Limit a date's resolution to month granularity.
        /// </summary>
        MONTH = 6,
        // /**
        //  * Limit a date's resolution to day granularity.
        //  */
        // DAY(8)
        /// <summary>
        /// Limit a date's resolution to day granularity.
        /// </summary>
        DAY = 8,
        // /**
        //  * Limit a date's resolution to hour granularity.
        //  */
        // HOUR(10)
        /// <summary>
        /// Limit a date's resolution to hour granularity.
        /// </summary>
        HOUR = 10,
        // /**
        //  * Limit a date's resolution to minute granularity.
        //  */
        // MINUTE(12)
        /// <summary>
        /// Limit a date's resolution to minute granularity.
        /// </summary>
        MINUTE = 12,
        // /**
        //  * Limit a date's resolution to second granularity.
        //  */
        // SECOND(14)
        /// <summary>
        /// Limit a date's resolution to second granularity.
        /// </summary>
        SECOND = 14,
        // /**
        //  * Limit a date's resolution to millisecond granularity.
        //  */
        // MILLISECOND(17)
        /// <summary>
        /// Limit a date's resolution to millisecond granularity.
        /// </summary>
        MILLISECOND = 17
        // public String toString() {
        //     return super.toString().toLowerCase(Locale.ROOT);
        // }
        // --------------------
    }
}

public static class ResolutionUtils
{
    static Dictionary<DateTools.Resolution, SimpleDateFormat> FormatMap = Enum.GetValues<DateTools.Resolution>()
        .ToDictionary(v => v, v => ToFormat(v));

    private static SimpleDateFormat ToFormat(DateTools.Resolution v)
    {
        SimpleDateFormat format = new SimpleDateFormat("yyyyMMddHHmmssfff".SubstringFromTo(0, (int)v), Locale.ROOT);
        format.SetTimeZone(DateTools.GMT);
        return format;
    }

    public static SimpleDateFormat Format(this DateTools.Resolution res)
    {
        return FormatMap[res];
    }

    public static string ToString(this DateTools.Resolution res)
    {
        return Enum.GetName(res).ToLowerCase(Locale.ROOT);
    }
}
