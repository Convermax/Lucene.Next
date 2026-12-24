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
using Lucene.Documents;

namespace Lucene.QueryParsers.Flexible.Standard.Config;

/// <summary>
/// This <see cref="Lucene.Util.Packed.PackedInts.Format"/> parses <see cref="long"/> into date strings and vice-versa. It uses the given
/// <c>DateFormat</c> to parse and format dates, but before, it converts <see cref="long"/> to <c>Date</c> objects or vice-versa.
/// </summary>
public class NumberDateFormat : NumberFormat
{
    private static readonly long serialVersionUID = 964823936071308283L;
    private readonly DateFormat dateFormat;
    /// <summary>
    /// Constructs a <see cref="NumberDateFormat"/> object using the given <c>DateFormat</c>.
    /// </summary>
    /// <param name="dateFormat"><c>DateFormat</c> used to parse and format dates</param>
    public NumberDateFormat(DateFormat dateFormat)
    {
        this.dateFormat = dateFormat;
    }

    public override StringBuffer Format(double number, StringBuffer toAppendTo, FieldPosition pos)
    {
        return dateFormat.Format(((long)(number)).AsMsDateTime(), toAppendTo, pos);
    }

    public override StringBuffer Format(long number, StringBuffer toAppendTo, FieldPosition pos)
    {
        return dateFormat.Format((number).AsMsDateTime(), toAppendTo, pos);
    }

    public virtual Number Parse(string source, ParsePosition parsePosition)
    {
        Date date = dateFormat.Parse(source, parsePosition);
        return (date == null) ? null : date.GetTime();
    }

    public override StringBuffer Format(object number, StringBuffer toAppendTo, FieldPosition pos)
    {
        return dateFormat.Format(number, toAppendTo, pos);
    }
}
