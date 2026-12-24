using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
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

namespace Lucene.Analysis.Miscellaneous;

public class DateRecognizerFilter : FilteringTokenFilter
{
    public static readonly string DATE_TYPE = "date";
    private readonly CharTermAttribute termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    private readonly DateFormat dateFormat;
    /// <summary>
    /// Uses {@link DateFormat#DEFAULT} and {@link Locale#ENGLISH} to create a {@link DateFormat}
    /// instance.
    /// </summary>
    public DateRecognizerFilter(TokenStream input) : this(input, null)
    {
    }

    public DateRecognizerFilter(TokenStream input, DateFormat dateFormat) : base(input)
    {
        this.dateFormat = dateFormat != null ? dateFormat : DateFormat.GetDateInstance(DateFormat.DEFAULT, Locale.ENGLISH);
    }

    protected override bool Accept()
    {
        try
        {
            // We don't care about the date, just that the term can be parsed to one.
            dateFormat.Parse(termAtt.ToString());
            return true;
        }
        catch (ParseException _)
        {
        }

        return false;
    }
}
