using Lucene.Analysis;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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
using Version = Lucene.Util.Version;

namespace Lucene.Analysis.Miscellaneous;
public class TestKeywordMarkerFilterFactory : BaseTokenStreamFactoryTestCase
{
    public virtual void TestKeywords()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dogs cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats" });
    }

    public virtual void TestKeywords2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dogs cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", "pattern", "cats|Dogs").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats" });
    }

    public virtual void TestKeywordsMixed()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dogs cats birds");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt", "pattern", "birds|Dogs").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "birds" });
    }

    public virtual void TestKeywordsCaseInsensitive()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dogs cats Cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt", "ignoreCase", "true").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "Cats" });
    }

    public virtual void TestKeywordsCaseInsensitive2()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dogs cats Cats");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", "pattern", "Cats", "ignoreCase", "true").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "Cats" });
    }

    public virtual void TestKeywordsCaseInsensitiveMixed()
    {
        System.IO.TextReader reader = new System.IO.StringReader("dogs cats Cats Birds birds");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("KeywordMarker", Version.LATEST, new StringMockResourceLoader("cats"), "protected", "protwords.txt", "pattern", "birds", "ignoreCase", "true").Create(stream);
        stream = TokenFilterFactory("PorterStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "dog", "cats", "Cats", "Birds", "birds" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("KeywordMarker", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}