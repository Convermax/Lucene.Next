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

namespace Lucene.Analysis.Te;
public class TestTeluguFilters : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test IndicNormalizationFilterFactory
    /// </summary>
    public virtual void TestIndicNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("ప్  अाैर");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ప్", "और" });
    }

    /// <summary>
    /// Test TeluguNormalizationFilterFactory
    /// </summary>
    public virtual void TestTeluguNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("వస్తువులు");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("TeluguNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "వస్తుమలు" });
    }

    /// <summary>
    /// Test TeluguStemFilterFactory
    /// </summary>
    public virtual void TestStemmer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("వస్తువులు");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("TeluguNormalization").Create(stream);
        stream = TokenFilterFactory("TeluguStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "వస్తుమ" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("IndicNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("TeluguNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("TeluguStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}