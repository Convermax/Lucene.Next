using Lucene.Queryparser.Flexible.Messages;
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

namespace Lucene.Queryparser.Flexible.Core.Messages;

public class QueryParserMessages : NLS
{
    private static readonly string BUNDLE_NAME = typeof(QueryParserMessages).GetName();
    private QueryParserMessages()
    {
    }

    static QueryParserMessages()
    {
        // register all string ids with NLS class and initialize static string
        // values
        NLS.InitializeMessages(BUNDLE_NAME, typeof(QueryParserMessages));
    }

    // static string must match the strings in the property files.
    public static string INVALID_SYNTAX;
    public static string INVALID_SYNTAX_CANNOT_PARSE;
    public static string INVALID_SYNTAX_FUZZY_LIMITS;
    public static string INVALID_SYNTAX_FUZZY_EDITS;
    public static string INVALID_SYNTAX_ESCAPE_UNICODE_TRUNCATION;
    public static string INVALID_SYNTAX_ESCAPE_CHARACTER;
    public static string INVALID_SYNTAX_ESCAPE_NONE_HEX_UNICODE;
    public static string NODE_ACTION_NOT_SUPPORTED;
    public static string PARAMETER_VALUE_NOT_SUPPORTED;
    public static string LUCENE_QUERY_CONVERSION_ERROR;
    public static string EMPTY_MESSAGE;
    public static string WILDCARD_NOT_SUPPORTED;
    public static string TOO_MANY_BOOLEAN_CLAUSES;
    public static string LEADING_WILDCARD_NOT_ALLOWED;
    public static string COULD_NOT_PARSE_NUMBER;
    public static string NUMBER_CLASS_NOT_SUPPORTED_BY_NUMERIC_RANGE_QUERY;
    public static string UNSUPPORTED_NUMERIC_DATA_TYPE;
    public static string NUMERIC_CANNOT_BE_EMPTY;
    public static string ANALYZER_REQUIRED;
}
