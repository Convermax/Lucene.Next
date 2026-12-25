using Lucene.QueryParsers.Flexible.Messages;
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

namespace Lucene.QueryParsers.Flexible.Core.Messages;

/// <summary>
/// Flexible Query Parser message bundle class
/// </summary>
public class QueryParserMessages : NLS
{
    private static readonly string BundleName = typeof(QueryParserMessages).GetName();
    private QueryParserMessages()
    {
    }

    static QueryParserMessages()
    {
        // register all string ids with NLS class and initialize static string
        // values
        NLS.InitializeMessages(BundleName, typeof(QueryParserMessages));
    }

    // static string must match the strings in the property files.
    public static string InvalidSyntax;
    public static string InvalidSyntaxCannotParse;
    public static string InvalidSyntaxFuzzyLimits;
    public static string InvalidSyntaxFuzzyEdits;
    public static string InvalidSyntaxEscapeUnicodeTruncation;
    public static string InvalidSyntaxEscapeCharacter;
    public static string InvalidSyntaxEscapeNoneHexUnicode;
    public static string NodeActionNotSupported;
    public static string ParameterValueNotSupported;
    public static string LuceneQueryConversionError;
    public static string EmptyMessage;
    public static string WildcardNotSupported;
    public static string TooManyBooleanClauses;
    public static string LeadingWildcardNotAllowed;
    public static string CouldNotParseNumber;
    public static string NumberClassNotSupportedByNumericRangeQuery;
    public static string UnsupportedNumericDataType;
    public static string NumericCannotBeEmpty;
    public static string AnalyzerRequired;
}
