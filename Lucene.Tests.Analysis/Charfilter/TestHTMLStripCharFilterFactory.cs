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

namespace Lucene.Analysis.Charfilter;
public class TestHTMLStripCharFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestNothingChanged()
    {
        //                             11111111112
        //                   012345678901234567890
        string text = "this is only a test.";
        System.IO.TextReader cs = CharFilterFactory("HTMLStrip", "escapedTags", "a, Title").Create(new System.IO.StringReader(text));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "this", "is", "only", "a", "test." }, new int[] { 0, 5, 8, 13, 15 }, new int[] { 4, 7, 12, 14, 20 });
    }

    public virtual void TestNoEscapedTags()
    {
        //                             11111111112222222222333333333344
        //                   012345678901234567890123456789012345678901
        string text = "<u>this</u> is <b>only</b> a <I>test</I>.";
        System.IO.TextReader cs = CharFilterFactory("HTMLStrip").Create(new System.IO.StringReader(text));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "this", "is", "only", "a", "test." }, new int[] { 3, 12, 18, 27, 32 }, new int[] { 11, 14, 26, 28, 41 });
    }

    public virtual void TestEscapedTags()
    {
        //                             11111111112222222222333333333344
        //                   012345678901234567890123456789012345678901
        string text = "<u>this</u> is <b>only</b> a <I>test</I>.";
        System.IO.TextReader cs = CharFilterFactory("HTMLStrip", "escapedTags", "U i").Create(new System.IO.StringReader(text));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "<u>this</u>", "is", "only", "a", "<I>test</I>." }, new int[] { 0, 12, 18, 27, 29 }, new int[] { 11, 14, 26, 28, 41 });
    }

    public virtual void TestSeparatorOnlyEscapedTags()
    {
        //                             11111111112222222222333333333344
        //                   012345678901234567890123456789012345678901
        string text = "<u>this</u> is <b>only</b> a <I>test</I>.";
        System.IO.TextReader cs = CharFilterFactory("HTMLStrip", "escapedTags", ",, , ").Create(new System.IO.StringReader(text));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "this", "is", "only", "a", "test." }, new int[] { 3, 12, 18, 27, 32 }, new int[] { 11, 14, 26, 28, 41 });
    }

    public virtual void TestEmptyEscapedTags()
    {
        //                             11111111112222222222333333333344
        //                   012345678901234567890123456789012345678901
        string text = "<u>this</u> is <b>only</b> a <I>test</I>.";
        System.IO.TextReader cs = CharFilterFactory("HTMLStrip", "escapedTags", "").Create(new System.IO.StringReader(text));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "this", "is", "only", "a", "test." }, new int[] { 3, 12, 18, 27, 32 }, new int[] { 11, 14, 26, 28, 41 });
    }

    public virtual void TestSingleEscapedTag()
    {
        //                             11111111112222222222333333333344
        //                   012345678901234567890123456789012345678901
        string text = "<u>this</u> is <b>only</b> a <I>test</I>.";
        System.IO.TextReader cs = CharFilterFactory("HTMLStrip", "escapedTags", ", B\r\n\t").Create(new System.IO.StringReader(text));
        TokenStream ts = WhitespaceMockTokenizer(cs);
        AssertTokenStreamContents(ts, new string[] { "this", "is", "<b>only</b>", "a", "test." }, new int[] { 3, 12, 15, 27, 32 }, new int[] { 11, 14, 26, 28, 41 });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("HTMLStrip", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}