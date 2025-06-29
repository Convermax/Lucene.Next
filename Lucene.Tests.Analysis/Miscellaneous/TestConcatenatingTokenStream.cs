using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Tests.Analysis;
using Lucene.Util;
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
public class TestConcatenatingTokenStream : BaseTokenStreamTestCase
{
    public virtual void TestBasic()
    {
        AttributeFactory factory = NewAttributeFactory();
        MockTokenizer first = new MockTokenizer(factory, MockTokenizer.WHITESPACE, false);
        first.SetReader(new System.IO.StringReader("first words "));
        MockTokenizer second = new MockTokenizer(factory, MockTokenizer.WHITESPACE, false);
        second.SetReader(new System.IO.StringReader("second words"));
        MockTokenizer third = new MockTokenizer(factory, MockTokenizer.WHITESPACE, false);
        third.SetReader(new System.IO.StringReader(" third words"));
        TokenStream ts = new ConcatenatingTokenStream(first, second, new EmptyTokenStream(), third);
        AssertTokenStreamContents(ts, new string[] { "first", "words", "second", "words", "third", "words" }, new int[] { 0, 6, 12, 19, 25, 31 }, new int[] { 5, 11, 18, 24, 30, 36 });
        // test re-use
        first.SetReader(new System.IO.StringReader("first words "));
        second.SetReader(new System.IO.StringReader("second words"));
        third.SetReader(new System.IO.StringReader(" third words"));
        AssertTokenStreamContents(ts, new string[] { "first", "words", "second", "words", "third", "words" }, new int[] { 0, 6, 12, 19, 25, 31 }, new int[] { 5, 11, 18, 24, 30, 36 }, new int[] { 1, 1, 1, 1, 1, 1 });
    }

    public virtual void TestOffsetGaps()
    {
        CannedTokenStream cts1 = new CannedTokenStream(2, 10, new Token("a", 0, 1), new Token("b", 2, 3));
        CannedTokenStream cts2 = new CannedTokenStream(2, 10, new Token("c", 0, 1), new Token("d", 2, 3));
        TokenStream ts = new ConcatenatingTokenStream(cts1, cts2);
        AssertTokenStreamContents(ts, new string[] { "a", "b", "c", "d" }, new int[] { 0, 2, 10, 12 }, new int[] { 1, 3, 11, 13 }, null, new int[] { 1, 1, 3, 1 }, null, 20, 2, null, false, null);
    }

    public virtual void TestInconsistentAttributes()
    {
        AttributeFactory factory = NewAttributeFactory();
        MockTokenizer first = new MockTokenizer(factory, MockTokenizer.WHITESPACE, false);
        first.SetReader(new System.IO.StringReader("first words "));
        first.AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        MockTokenizer second = new MockTokenizer(factory, MockTokenizer.WHITESPACE, false);
        second.SetReader(new System.IO.StringReader("second words"));
        second.AddAttribute<Tokenattributes.FlagsAttribute>(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute));
        TokenStream ts = new ConcatenatingTokenStream(first, second);
        AssertTrue(ts.HasAttribute(typeof(Lucene.Analysis.Tokenattributes.FlagsAttribute)));
        AssertTrue(ts.HasAttribute(typeof(PayloadAttribute)));
        AssertTokenStreamContents(ts, new string[] { "first", "words", "second", "words" }, new int[] { 0, 6, 12, 19 }, new int[] { 5, 11, 18, 24 });
    }

    public virtual void TestInconsistentAttributeFactories()
    {
        MockTokenizer first = new MockTokenizer(AttributeFactory.DEFAULT_ATTRIBUTE_FACTORY, MockTokenizer.WHITESPACE, true);
        MockTokenizer second = new MockTokenizer(TokenStream.DEFAULT_TOKEN_ATTRIBUTE_FACTORY, MockTokenizer.WHITESPACE, true);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => new ConcatenatingTokenStream(first, second)));
    }
}