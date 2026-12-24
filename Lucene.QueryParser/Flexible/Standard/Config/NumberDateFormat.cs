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
using Lucene.Document;
using Number = System.DummyNumber;

namespace Lucene.Queryparser.Flexible.Standard.Config;

public class NumberDateFormat : NumberFormat
{
    private static readonly long serialVersionUID = 964823936071308283L;
    private readonly DateFormat dateFormat;
    /// <summary>
    /// Constructs a {@link NumberDateFormat} object using the given {@link DateFormat}.
    /// </summary>
    /// <param name = "dateFormat">{@link DateFormat} used to parse and format dates</param>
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
