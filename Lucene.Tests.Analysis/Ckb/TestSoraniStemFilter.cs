using static Lucene.Tests.Analysis.VocabularyAssert;
using Lucene.Analysis;
using Lucene.Analysis.Core;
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

namespace Lucene.Analysis.Ckb;
public class TestSoraniStemFilter : BaseTokenStreamTestCase
{
    internal Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new SoraniAnalyzer();
    }

    public override void TearDown()
    {
        a.Dispose();
        base.TearDown();
    }

    public virtual void TestIndefiniteSingular()
    {
        // -ek
        CheckOneTerm(a, "پیاوێک", "پیاو");
        // -yek
        CheckOneTerm(a, "دەرگایەک", "دەرگا");
    }

    public virtual void TestDefiniteSingular()
    {
        // -aka
        CheckOneTerm(a, "پیاوەكە", "پیاو");
        // -ka
        CheckOneTerm(a, "دەرگاكە", "دەرگا");
    }

    public virtual void TestDemonstrativeSingular()
    {
        // -a
        CheckOneTerm(a, "کتاویە", "کتاوی");
        // -ya
        CheckOneTerm(a, "دەرگایە", "دەرگا");
    }

    public virtual void TestIndefinitePlural()
    {
        // -An
        CheckOneTerm(a, "پیاوان", "پیاو");
        // -yAn
        CheckOneTerm(a, "دەرگایان", "دەرگا");
    }

    public virtual void TestDefinitePlural()
    {
        // -akAn
        CheckOneTerm(a, "پیاوەکان", "پیاو");
        // -kAn
        CheckOneTerm(a, "دەرگاکان", "دەرگا");
    }

    public virtual void TestDemonstrativePlural()
    {
        // -Ana
        CheckOneTerm(a, "پیاوانە", "پیاو");
        // -yAna
        CheckOneTerm(a, "دەرگایانە", "دەرگا");
    }

    public virtual void TestEzafe()
    {
        // singular
        CheckOneTerm(a, "هۆتیلی", "هۆتیل");
        // indefinite
        CheckOneTerm(a, "هۆتیلێکی", "هۆتیل");
        // plural
        CheckOneTerm(a, "هۆتیلانی", "هۆتیل");
    }

    public virtual void TestPostpositions()
    {
        // -awa
        CheckOneTerm(a, "دوورەوە", "دوور");
        // -dA
        CheckOneTerm(a, "نیوەشەودا", "نیوەشەو");
        // -A
        CheckOneTerm(a, "سۆرانا", "سۆران");
    }

    public virtual void TestPossessives()
    {
        // -mAn
        CheckOneTerm(a, "پارەمان", "پارە");
        // -tAn
        CheckOneTerm(a, "پارەتان", "پارە");
        // -yAn
        CheckOneTerm(a, "پارەیان", "پارە");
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
            return new TokenStreamComponents(tokenizer, new SoraniStemFilter(tokenizer));
        }
    }

    /// <summary>
    /// test against a basic vocabulary file
    /// </summary>
    public virtual void TestVocabulary()
    {
        // top 8k words or so: freq > 1000
        // just normalization+stem, we are testing that the stemming doesn't break.
        Analyzer a = new AnonymousAnalyzer1();
        AssertVocabulary(a, GetDataPath("ckbtestdata.zip"), "testdata.txt");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, true);
            TokenStream stream = new SoraniNormalizationFilter(tokenizer);
            stream = new SoraniStemFilter(stream);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }
}