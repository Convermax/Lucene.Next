using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.Miscellaneous;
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
public class TestArabicStemFilter : BaseTokenStreamTestCase
{
    public virtual void TestAlPrefix()
    {
        Check("الحسن", "حسن");
    }

    public virtual void TestWalPrefix()
    {
        Check("والحسن", "حسن");
    }

    public virtual void TestBalPrefix()
    {
        Check("بالحسن", "حسن");
    }

    public virtual void TestKalPrefix()
    {
        Check("كالحسن", "حسن");
    }

    public virtual void TestFalPrefix()
    {
        Check("فالحسن", "حسن");
    }

    public virtual void TestLlPrefix()
    {
        Check("للاخر", "اخر");
    }

    public virtual void TestWaPrefix()
    {
        Check("وحسن", "حسن");
    }

    public virtual void TestAhSuffix()
    {
        Check("زوجها", "زوج");
    }

    public virtual void TestAnSuffix()
    {
        Check("ساهدان", "ساهد");
    }

    public virtual void TestAtSuffix()
    {
        Check("ساهدات", "ساهد");
    }

    public virtual void TestWnSuffix()
    {
        Check("ساهدون", "ساهد");
    }

    public virtual void TestYnSuffix()
    {
        Check("ساهدين", "ساهد");
    }

    public virtual void TestYhSuffix()
    {
        Check("ساهديه", "ساهد");
    }

    public virtual void TestYpSuffix()
    {
        Check("ساهدية", "ساهد");
    }

    public virtual void TestHSuffix()
    {
        Check("ساهده", "ساهد");
    }

    public virtual void TestPSuffix()
    {
        Check("ساهدة", "ساهد");
    }

    public virtual void TestYSuffix()
    {
        Check("ساهدي", "ساهد");
    }

    public virtual void TestComboPrefSuf()
    {
        Check("وساهدون", "ساهد");
    }

    public virtual void TestComboSuf()
    {
        Check("ساهدهات", "ساهد");
    }

    public virtual void TestShouldntStem()
    {
        Check("الو", "الو");
    }

    public virtual void TestNonArabic()
    {
        Check("English", "English");
    }

    public virtual void TestWithKeywordAttribute()
    {
        CharArraySet set = new CharArraySet(1, true);
        set.Add("ساهدهات");
        MockTokenizer tokenStream = WhitespaceMockTokenizer("ساهدهات");
        ArabicStemFilter filter = new ArabicStemFilter(new SetKeywordMarkerFilter(tokenStream, set));
        AssertTokenStreamContents(filter, new string[] { "ساهدهات" });
    }

    private void Check(string input, string expected)
    {
        MockTokenizer tokenStream = WhitespaceMockTokenizer(input);
        ArabicStemFilter filter = new ArabicStemFilter(tokenStream);
        AssertTokenStreamContents(filter, new string[] { expected });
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
            return new TokenStreamComponents(tokenizer, new ArabicStemFilter(tokenizer));
        }
    }
}