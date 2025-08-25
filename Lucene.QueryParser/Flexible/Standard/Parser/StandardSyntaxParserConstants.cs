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
    internal int FN_PREFIX = 11;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int PLUS = 12;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int MINUS = 13;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RPAREN = 14;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OP_COLON = 15;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OP_EQUAL = 16;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OP_LESSTHAN = 17;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OP_LESSTHANEQ = 18;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OP_MORETHAN = 19;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OP_MORETHANEQ = 20;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int CARAT = 21;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int TILDE = 22;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int QUOTED = 23;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NUMBER = 24;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int TERM = 25;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int REGEXPTERM = 26;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEIN_START = 27;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEEX_START = 28;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int LPAREN = 29;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int ATLEAST = 30;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int AFTER = 31;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int BEFORE = 32;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int CONTAINED_BY = 33;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int CONTAINING = 34;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int EXTEND = 35;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int FN_OR = 36;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int FUZZYTERM = 37;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int MAXGAPS = 38;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int MAXWIDTH = 39;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NON_OVERLAPPING = 40;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NOT_CONTAINED_BY = 41;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NOT_CONTAINING = 42;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NOT_WITHIN = 43;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int ORDERED = 44;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OVERLAPPING = 45;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int PHRASE = 46;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int UNORDERED = 47;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int UNORDERED_NO_OVERLAPS = 48;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int WILDCARD = 49;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int WITHIN = 50;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGE_TO = 51;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEIN_END = 52;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGEEX_END = 53;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGE_QUOTED = 54;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RANGE_GOOP = 55;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal int Function = 0;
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