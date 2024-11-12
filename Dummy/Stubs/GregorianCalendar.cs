
namespace System;
public class GregorianCalendar : Calendar
{
    private TimeZone tz;
    private IFormatProvider? rOOT;

    public GregorianCalendar(TimeZone tz, IFormatProvider? rOOT)
    {
        this.tz = tz;
        this.rOOT = rOOT;
    }
}