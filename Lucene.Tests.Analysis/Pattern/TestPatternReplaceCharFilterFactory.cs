using Lucene.Analysis;
using Lucene.Tests.Analysis;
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

namespace Lucene.Analysis.Pattern;
public class TestPatternReplaceCharFilterFactory : BaseTokenStreamFactoryTestCase
{
    //           1111
    // 01234567890123
    // this is test.
    public virtual void TestNothingChange()
    {
        System.IO.TextReader reader = new System.IO.StringReader("this is test.");
        reader = CharFilterFactory("PatternReplace", "pattern", "(aa)\\s+(bb)\\s+(cc)", "replacement", "$1$2$3").Create(reader);
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "this", "is", "test." }, new int[] { 0, 5, 8 }, new int[] { 4, 7, 13 });
    }

    // 012345678
    // aa bb cc
    public virtual void TestReplaceByEmpty()
    {
        System.IO.TextReader reader = new System.IO.StringReader("aa bb cc");
        reader = CharFilterFactory("PatternReplace", "pattern", "(aa)\\s+(bb)\\s+(cc)").Create(reader);
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { });
    }

    // 012345678
    // aa bb cc
    // aa#bb#cc
    public virtual void Test1block1matchSameLength()
    {
        System.IO.TextReader reader = new System.IO.StringReader("aa bb cc");
        reader = CharFilterFactory("PatternReplace", "pattern", "(aa)\\s+(bb)\\s+(cc)", "replacement", "$1#$2#$3").Create(reader);
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "aa#bb#cc" }, new int[] { 0 }, new int[] { 8 });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("PatternReplace", "pattern", "something", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }

    /// <summary>
    /// Test with backslash unescape
    /// </summary>
    public virtual void TestUnescape()
    {
        System.IO.TextReader reader = new System.IO.StringReader("aaa\\ bbb\\-ccc");
        reader = CharFilterFactory("PatternReplace", "pattern", "\\\\(.)", "replacement", "$1").Create(reader);
        TokenStream ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "aaa", "bbb-ccc" }, new int[] { 0, 5 }, new int[] { 3, 13 });
        reader = new System.IO.StringReader("a\\b\\0\\-c\\é\\ d");
        reader = CharFilterFactory("PatternReplace", "pattern", "\\\\([^\\p{IsAlphabetic}\\p{Digit}])", "replacement", "$1").Create(reader);
        ts = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(ts, new string[] { "a\\b\\0-c\\é", "d" }, new int[] { 0, 12 }, new int[] { 10, 13 });
    }
}