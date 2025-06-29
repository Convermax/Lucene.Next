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

namespace Lucene.Analysis.Ar;
public class TestArabicFilters : BaseTokenStreamFactoryTestCase
{
    /// <summary>
    /// Test ArabicNormalizationFilterFactory
    /// </summary>
    public virtual void TestNormalizer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("الذين مَلكت أيمانكم");
        Tokenizer tokenizer = WhitespaceMockTokenizer(reader);
        TokenStream stream = TokenFilterFactory("ArabicNormalization").Create(tokenizer);
        AssertTokenStreamContents(stream, new string[] { "الذين", "ملكت", "ايمانكم" });
    }

    /// <summary>
    /// Test ArabicStemFilterFactory
    /// </summary>
    public virtual void TestStemmer()
    {
        System.IO.TextReader reader = new System.IO.StringReader("الذين مَلكت أيمانكم");
        Tokenizer tokenizer = WhitespaceMockTokenizer(reader);
        TokenStream stream = TokenFilterFactory("ArabicNormalization").Create(tokenizer);
        stream = TokenFilterFactory("ArabicStem").Create(stream);
        AssertTokenStreamContents(stream, new string[] { "ذين", "ملكت", "ايمانكم" });
    }

    /// <summary>
    /// Test PersianCharFilterFactory
    /// </summary>
    public virtual void TestPersianCharFilter()
    {
        System.IO.TextReader reader = CharFilterFactory("Persian").Create(new System.IO.StringReader("می‌خورد"));
        Tokenizer tokenizer = WhitespaceMockTokenizer(reader);
        AssertTokenStreamContents(tokenizer, new string[] { "می", "خورد" });
    }

    /// <summary>
    /// Test that bogus arguments result in exception
    /// </summary>
    public virtual void TestBogusArguments()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("ArabicNormalization", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            TokenFilterFactory("Arabicstem", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            CharFilterFactory("Persian", "bogusArg", "bogusValue");
        }));
        AssertTrue(expected.GetMessage().Contains("Unknown parameters"));
    }
}