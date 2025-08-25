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

namespace Lucene.Queryparser.Classic;
public interface QueryParserConstants
{
    /// <summary>
    /// End of File.
    /// </summary>
    internal int EOF = 0;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _NUM_CHAR = 1;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _ESCAPED_CHAR = 2;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _TERM_START_CHAR = 3;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _TERM_CHAR = 4;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _WHITESPACE = 5;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _QUOTED_CHAR = 6;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int AND = 8;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OR = 9;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NOT = 10;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int PLUS = 11;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int MINUS = 12;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int BAREOPER = 13;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int LPAREN = 14;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RPAREN = 15;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int COLON = 16;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int STAR = 17;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int CARAT = 18;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int QUOTED = 19;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int TERM = 20;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int FUZZY_SLOP = 21;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int PREFIXTERM = 22;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int WILDTERM = 23;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int REGEXPTERM = 24;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEIN_START = 25;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEEX_START = 26;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NUMBER = 27;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGE_TO = 28;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEIN_END = 29;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEEX_END = 30;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGE_QUOTED = 31;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGE_GOOP = 32;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal int Boost = 0;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal int Range = 1;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal int DEFAULT = 2;
    /// <summary>
    /// Literal token values.
    /// </summary>
    internal string[] tokenImage = new[]
    {
        "<EOF>",
        "<_NUM_CHAR>",
        "<_ESCAPED_CHAR>",
        "<_TERM_START_CHAR>",
        "<_TERM_CHAR>",
        "<_WHITESPACE>",
        "<_QUOTED_CHAR>",
        "<token of kind 7>",
        "<AND>",
        "<OR>",
        "<NOT>",
        "\"+\"",
        "\"-\"",
        "<BAREOPER>",
        "\"(\"",
        "\")\"",
        "\":\"",
        "\"*\"",
        "\"^\"",
        "<QUOTED>",
        "<TERM>",
        "<FUZZY_SLOP>",
        "<PREFIXTERM>",
        "<WILDTERM>",
        "<REGEXPTERM>",
        "\"[\"",
        "\"{\"",
        "<NUMBER>",
        "\"TO\"",
        "\"]\"",
        "\"}\"",
        "<RANGE_QUOTED>",
        "<RANGE_GOOP>"
    };
}