using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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
public class TestBengaliNormalizer : BaseTokenStreamTestCase
{
    /// <summary>
    /// Test some basic normalization, with an example from the paper.
    /// </summary>
    public virtual void TestChndrobindu()
    {
        Check("চাঁদ", "চাদ");
    }

    public virtual void TestRosshoIKar()
    {
        Check("বাড়ী", "বারি");
        Check("তীর", "তির");
    }

    public virtual void TestRosshoUKar()
    {
        Check("ভূল", "ভুল");
        Check("অনূপ", "অনুপ");
    }

    public virtual void TestNga()
    {
        Check("বাঙলা", "বাংলা");
    }

    public virtual void TestJaPhaala()
    {
        Check("ব্যাক্তি", "বেক্তি");
        Check("সন্ধ্যা", "সন্ধা");
    }

    public virtual void TestBaPhalaa()
    {
        Check("স্বদেশ", "সদেস");
        Check("তত্ত্ব", "তত্ত");
        Check("বিশ্ব", "বিসস");
    }

    public virtual void TestVisarga()
    {
        Check("দুঃখ", "দুখখ");
        Check("উঃ", "উহ");
        Check("পুনঃ", "পুন");
    }

    public virtual void TestBasics()
    {
        Check("কণা", "কনা");
        Check("শরীর", "সরির");
        Check("বাড়ি", "বারি");
    }

    /// <summary>
    /// creates random strings in the bengali block and ensures the normalizer doesn't trip up on them
    /// </summary>
    public virtual void TestRandom()
    {
        BengaliNormalizer normalizer = new BengaliNormalizer();
        for (int i = 0; i < 100000; i++)
        {
            string randomBengali = TestUtil.RandomSimpleStringRange(Random(), 'ঀ', '\u09ff', 7);
            try
            {
                int newLen = normalizer.Normalize(randomBengali.ToCharArray(), randomBengali.Length());
                // should not return negative length
                AssertTrue(newLen >= 0);
                // should not increase length of string
                AssertTrue(newLen <= randomBengali.Length());
            }
            catch (Exception e)
            {
                System.err.Println("normalizer failed on input: '" + randomBengali + "' (" + Escape(randomBengali) + ")");
                throw e;
            }
        }
    }

    private void Check(string input, string output)
    {
        Tokenizer tokenizer = WhitespaceMockTokenizer(input);
        TokenFilter tf = new BengaliNormalizationFilter(tokenizer);
        AssertTokenStreamContents(tf, new string[] { output });
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new BengaliNormalizationFilter(tokenizer));
        }
    }
}