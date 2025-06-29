using J2N;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace J2N;

public static class DateTimeUtils
{
    public static DateTime AsMsDateTime(this long time)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime;
    }
    public static long GetTime(this DateTime time)
    {
        return ((DateTimeOffset)time.ToUniversalTime()).ToUnixTimeMilliseconds();
    }
}
