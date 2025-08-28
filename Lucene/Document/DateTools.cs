using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using System.Runtime.Serialization;

namespace Lucene.Document;
public class DateTools
{
    internal static readonly TimeZoneInfo GMT = TimeZoneInfo.FindSystemTimeZoneById("GMT");
    private static readonly ThreadLocal<Calendar> TL_CAL = new AnonymousThreadLocal();
    private sealed class AnonymousThreadLocal : ThreadLocal
    {
        public AnonymousThreadLocal() : base(InitialValue)
        {

        }
        protected static Calendar InitialValue()
        {
            return Calendar.GetInstance(GMT, Locale.ROOT);
        }
    }

    // indexed by format length
    private static readonly ThreadLocal<SimpleDateFormat[]> TL_FORMATS = new AnonymousThreadLocal1();
    private sealed class AnonymousThreadLocal1 : ThreadLocal
    {
        public AnonymousThreadLocal1() : base(InitialValue)
        {

        }
        protected static SimpleDateFormat[] InitialValue()
        {
            SimpleDateFormat[] arr = new SimpleDateFormat[((int)Resolution.MILLISECOND) + 1];
            foreach (Resolution resolution in Enum.GetValues<Resolution>())
            {
                arr[(int)resolution] = (SimpleDateFormat)(resolution.Format().Clone());
            }

            return arr;
        }
    }

    // cannot create, the class has static methods only
    private DateTools()
    {
    }

    /// <summary>
    /// Converts a Date to a string suitable for indexing.
    /// </summary>
    /// <param name = "date">the date to be converted</param>
    /// <param name = "resolution">the desired resolution, see {@link #round(Date, DateTools.Resolution)}</param>
    /// <returns>a string in format <code>yyyyMMddHHmmssSSS</code> or shorter, depending on <code>
    ///     resolution</code>; using GMT as timezone</returns>
    public static string DateToString(DateTime date, Resolution? resolution)
    {
        return TimeToString(date.GetTime(), resolution);
    }

    /// <summary>
    /// Converts a millisecond time to a string suitable for indexing.
    /// </summary>
    /// <param name = "time">the date expressed as milliseconds since January 1, 1970, 00:00:00 GMT</param>
    /// <param name = "resolution">the desired resolution, see {@link #round(long, DateTools.Resolution)}</param>
    /// <returns>a string in format <code>yyyyMMddHHmmssSSS</code> or shorter, depending on <code>
    ///     resolution</code>; using GMT as timezone</returns>
    public static string TimeToString(long time, Resolution? resolution)
    {
        DateTime date = Round(time, resolution).AsMsDateTime();
        return TL_FORMATS.Value[(int)resolution].Format(date);
    }

    /// <summary>
    /// Converts a string produced by <code>timeToString</code> or <code>dateToString</code> back to a
    /// time, represented as the number of milliseconds since January 1, 1970, 00:00:00 GMT.
    /// </summary>
    /// <param name = "dateString">the date string to be converted</param>
    /// <returns>the number of milliseconds since January 1, 1970, 00:00:00 GMT</returns>
    /// <exception cref = "ParseException">if <code>dateString</code> is not in the expected format</exception>
    public static long StringToTime(string dateString)
    {
        return StringToDate(dateString).GetTime();
    }

    /// <summary>
    /// Converts a string produced by <code>timeToString</code> or <code>dateToString</code> back to a
    /// time, represented as a Date object.
    /// </summary>
    /// <param name = "dateString">the date string to be converted</param>
    /// <returns>the parsed time as a Date object</returns>
    /// <exception cref = "ParseException">if <code>dateString</code> is not in the expected format</exception>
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
    /// Limit a date's resolution. For example, the date <code>2004-09-21 13:50:11</code> will be
    /// changed to <code>2004-09-01 00:00:00</code> when using <code>Resolution.MONTH</code>.
    /// </summary>
    /// <param name = "resolution">The desired resolution of the date to be returned</param>
    /// <returns>the date with all values more precise than <code>resolution</code> set to 0 or 1</returns>
    public static DateTime Round(DateTime date, Resolution? resolution)
    {
        return Round(date.GetTime(), resolution).AsMsDateTime();
    }

    /// <summary>
    /// Limit a date's resolution. For example, the date <code>1095767411000</code> (which represents
    /// 2004-09-21 13:50:11) will be changed to <code>1093989600000</code> (2004-09-01 00:00:00) when
    /// using <code>Resolution.MONTH</code>.
    /// </summary>
    /// <param name = "resolution">The desired resolution of the date to be returned</param>
    /// <returns>the date with all values more precise than <code>resolution</code> set to 0 or 1,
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
                break;
        }

        return calInstance.GetTimeInMillis();
    }

    /// <summary>
    /// Specifies the time granularity.
    /// </summary>
    public enum Resolution
    {
        /// <summary>
        /// Limit a date's resolution to year granularity.
        /// </summary>
         // /**
        //  * Limit a date's resolution to year granularity.
        //  */
        // YEAR(4)
        YEAR = 4,
        /// <summary>
        /// Limit a date's resolution to month granularity.
        /// </summary>
         // /**
        //  * Limit a date's resolution to month granularity.
        //  */
        // MONTH(6)
        MONTH = 6,
        /// <summary>
        /// Limit a date's resolution to day granularity.
        /// </summary>
         // /**
        //  * Limit a date's resolution to day granularity.
        //  */
        // DAY(8)
        DAY = 8,
        /// <summary>
        /// Limit a date's resolution to hour granularity.
        /// </summary>
         // /**
        //  * Limit a date's resolution to hour granularity.
        //  */
        // HOUR(10)
        HOUR = 10,
        /// <summary>
        /// Limit a date's resolution to minute granularity.
        /// </summary>
         // /**
        //  * Limit a date's resolution to minute granularity.
        //  */
        // MINUTE(12)
        MINUTE = 12,
        /// <summary>
        /// Limit a date's resolution to second granularity.
        /// </summary>
         // /**
        //  * Limit a date's resolution to second granularity.
        //  */
        // SECOND(14)
        SECOND = 14,
        /// <summary>
        /// Limit a date's resolution to millisecond granularity.
        /// </summary>
         // /**
        //  * Limit a date's resolution to millisecond granularity.
        //  */
        // MILLISECOND(17)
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
        .ToDictionary(v=>v, v=>ToFormat(v));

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