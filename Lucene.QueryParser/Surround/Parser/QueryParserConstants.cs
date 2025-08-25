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

namespace Lucene.Queryparser.Surround.Parser;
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
    internal int _TERM_CHAR = 2;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _WHITESPACE = 3;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _STAR = 4;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _ONE_CHAR = 5;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int _DISTOP_NUM = 6;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int OR = 8;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int AND = 9;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NOT = 10;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int W = 11;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int N = 12;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int LPAREN = 13;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int RPAREN = 14;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int COMMA = 15;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int COLON = 16;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int CARAT = 17;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int TRUNCQUOTED = 18;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int QUOTED = 19;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int SUFFIXTERM = 20;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int TRUNCTERM = 21;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int TERM = 22;
    /// <summary>
    /// RegularExpression Id.
    /// </summary>
    internal int NUMBER = 23;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal int Boost = 0;
    /// <summary>
    /// Lexical state.
    /// </summary>
    internal int DEFAULT = 1;
    /// <summary>
    /// Literal token values.
    /// </summary>
    internal string[] tokenImage = new[]
    {
        "<EOF>",
        "<_NUM_CHAR>",
        "<_TERM_CHAR>",
        "<_WHITESPACE>",
        "\"*\"",
        "\"?\"",
        "<_DISTOP_NUM>",
        "<token of kind 7>",
        "<OR>",
        "<AND>",
        "<NOT>",
        "<W>",
        "<N>",
        "\"(\"",
        "\")\"",
        "\",\"",
        "\":\"",
        "\"^\"",
        "<TRUNCQUOTED>",
        "<QUOTED>",
        "<SUFFIXTERM>",
        "<TRUNCTERM>",
        "<TERM>",
        "<NUMBER>"
    };
}