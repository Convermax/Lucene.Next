using Lucene.Analysis;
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

public class DateRecognizerFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "dateRecognizer";
    public static readonly string DATE_PATTERN = "datePattern";
    public static readonly string LOCALE = "locale";
    private readonly DateFormat dateFormat;
    private readonly Locale locale;
    /// <summary>
    /// Creates a new FingerprintFilterFactory
    /// </summary>
    public DateRecognizerFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.locale = GetLocale(Get(args, LOCALE));
        this.dateFormat = GetDataFormat(Get(args, DATE_PATTERN));
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DateRecognizerFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new DateRecognizerFilter(input, dateFormat);
    }

    private Locale GetLocale(string localeStr)
    {
        if (localeStr == null)
        {
            return Locale.ENGLISH;
        }
        else
        {
            return new Locale.Builder().SetLanguageTag(localeStr).Build();
        }
    }

    public virtual DateFormat GetDataFormat(string datePattern)
    {
        if (datePattern != null)
        {
            return new SimpleDateFormat(datePattern, locale);
        }
        else
        {
            return DateFormat.GetDateInstance(DateFormat.DEFAULT, locale);
        }
    }
}
