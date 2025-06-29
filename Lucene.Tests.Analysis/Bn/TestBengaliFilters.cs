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

namespace Lucene.Analysis.Bn;
public class TestBengaliFilters : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test IndicNormalizationFilterFactory
    /// </summary>
    public virtual void TestIndicNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("ত্‍ আমি");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ৎ", "আমি" });
    }

    /// <summary>
    /// Test BengaliNormalizationFilterFactory
    /// </summary>
    public virtual void TestBengaliNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("বাড়ী");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("BengaliNormalization").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "বারি" });
    }

    /// <summary>
    /// Test BengaliStemFilterFactory
    /// </summary>
    public virtual void TestStemmer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("বাড়ী");
        TokenStream stream = WhitespaceMockTokenizer(reader);
        stream = TokenFilterFactory("IndicNormalization").Create(stream);
        stream = TokenFilterFactory("BengaliNormalization").Create(stream);
        stream = TokenFilterFactory("BengaliStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "বার" });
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
            TokenFilterFactory("BengaliNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("BengaliStem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}