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

namespace Lucene.Queryparser.Flexible.Standard.Parser;

public interface StandardSyntaxParserConstants
{
    /// <summary>
    /// End of File.
    /// </summary>
    internal const int EOF = 0;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int _NUM_CHAR = 1;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int _ESCAPED_CHAR = 2;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int _TERM_START_CHAR = 3;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int _TERM_CHAR = 4;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int _WHITESPACE = 5;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int _QUOTED_CHAR = 6;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int AND = 8;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OR = 9;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int NOT = 10;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int FN_PREFIX = 11;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int PLUS = 12;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int MINUS = 13;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RPAREN = 14;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OP_COLON = 15;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OP_EQUAL = 16;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OP_LESSTHAN = 17;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OP_LESSTHANEQ = 18;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OP_MORETHAN = 19;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OP_MORETHANEQ = 20;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int CARAT = 21;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int TILDE = 22;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int QUOTED = 23;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int NUMBER = 24;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int TERM = 25;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int REGEXPTERM = 26;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RANGEIN_START = 27;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RANGEEX_START = 28;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int LPAREN = 29;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int ATLEAST = 30;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int AFTER = 31;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int BEFORE = 32;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int CONTAINED_BY = 33;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int CONTAINING = 34;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int EXTEND = 35;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int FN_OR = 36;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int FUZZYTERM = 37;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int MAXGAPS = 38;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int MAXWIDTH = 39;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int NON_OVERLAPPING = 40;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int NOT_CONTAINED_BY = 41;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int NOT_CONTAINING = 42;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int NOT_WITHIN = 43;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int ORDERED = 44;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int OVERLAPPING = 45;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int PHRASE = 46;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int UNORDERED = 47;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int UNORDERED_NO_OVERLAPS = 48;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int WILDCARD = 49;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int WITHIN = 50;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RANGE_TO = 51;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RANGEIN_END = 52;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RANGEEX_END = 53;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RANGE_QUOTED = 54;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal const int RANGE_GOOP = 55;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal const int Function = 0;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal const int Range = 1;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal const int DEFAULT = 2;
    /// <summary>
    /// Literal token values.
    /// </summary>
    internal static string[] tokenImage = new[]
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
        "\"fn:\"",
        "\"+\"",
        "\"-\"",
        "\")\"",
        "\":\"",
        "\"=\"",
        "\"<\"",
        "\"<=\"",
        "\">\"",
        "\">=\"",
        "\"^\"",
        "\"~\"",
        "<QUOTED>",
        "<NUMBER>",
        "<TERM>",
        "<REGEXPTERM>",
        "\"[\"",
        "\"{\"",
        "\"(\"",
        "<ATLEAST>",
        "\"after\"",
        "\"before\"",
        "<CONTAINED_BY>",
        "\"containing\"",
        "\"extend\"",
        "\"or\"",
        "<FUZZYTERM>",
        "<MAXGAPS>",
        "<MAXWIDTH>",
        "<NON_OVERLAPPING>",
        "<NOT_CONTAINED_BY>",
        "<NOT_CONTAINING>",
        "<NOT_WITHIN>",
        "\"ordered\"",
        "\"overlapping\"",
        "\"phrase\"",
        "\"unordered\"",
        "<UNORDERED_NO_OVERLAPS>",
        "\"wildcard\"",
        "\"within\"",
        "\"TO\"",
        "\"]\"",
        "\"}\"",
        "<RANGE_QUOTED>",
        "<RANGE_GOOP>",
        "\"@\""
    };
}
