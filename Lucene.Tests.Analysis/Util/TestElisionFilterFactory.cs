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

namespace Lucene.Analysis.Util;
public class TestElisionFilterFactory : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Ensure the filter actually normalizes text.
    /// </summary>
    public virtual void TestElision()
    {
        System.IO.TextReader reader = new System.IO.StringReader("l'avion");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Elision", "articles", "frenchArticles.txt").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "avion" });
    }

    /// <summary>
    /// Test creating an elision filter without specifying any articles
    /// </summary>
    public virtual void TestDefaultArticles()
    {
        System.IO.TextReader reader = new System.IO.StringReader("l'avion");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Elision").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "avion" });
    }

    /// <summary>
    /// Test setting ignoreCase=true
    /// </summary>
    public virtual void TestCaseInsensitive()
    {
        System.IO.TextReader reader = new System.IO.StringReader("L'avion");
        TokenStream stream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        ((Tokenizer)(stream)).SetReader(reader);
        stream = TokenFilterFactory("Elision", "articles", "frenchArticles.txt", "ignoreCase", "true").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "avion" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Elision", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}