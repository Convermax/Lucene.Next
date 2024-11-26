
using System.Globalization;

namespace System;
public class GregorianCalendar : Calendar
{
    private CultureInfo tz;
    private IFormatProvider? rOOT;

    public GregorianCalendar(CultureInfo tz, IFormatProvider? rOOT)
    {
        this.tz = tz;
        this.rOOT = rOOT;
    }
}