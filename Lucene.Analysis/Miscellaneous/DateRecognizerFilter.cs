using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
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

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Filters all tokens that cannot be parsed to a date, using the provided <c>DateFormat</c>.
/// </summary>
public class DateRecognizerFilter : FilteringTokenFilter
{
    public static readonly string DATE_TYPE = "date";
    private readonly ICharTermAttribute termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    private readonly DateFormat dateFormat;
    /// <summary>
    /// Uses <c>DateFormat.DEFAULT</c> and <c>Locale.ENGLISH</c> to create a <c>DateFormat</c>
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
        catch (ParseException)
        {
        }

        return false;
    }
}
