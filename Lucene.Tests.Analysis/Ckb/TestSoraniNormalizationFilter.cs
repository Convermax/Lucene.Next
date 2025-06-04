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
public class TestSoraniNormalizationFilter : BaseTokenStreamTestCase
{
    internal Analyzer a;
    public override void SetUp()
    {
        base.SetUp();
        a = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.KEYWORD, false);
            return new TokenStreamComponents(tokenizer, new SoraniNormalizationFilter(tokenizer));
        }
    }

    public override void TearDown()
    {
        a.Dispose();
        base.TearDown();
    }

    public virtual void TestY()
    {
        CheckOneTerm(a, "ي", "ی");
        CheckOneTerm(a, "ى", "ی");
        CheckOneTerm(a, "ی", "ی");
    }

    public virtual void TestK()
    {
        CheckOneTerm(a, "ك", "ک");
        CheckOneTerm(a, "ک", "ک");
    }

    public virtual void TestH()
    {
        // initial
        CheckOneTerm(a, "ه‌", "ە");
        // medial
        CheckOneTerm(a, "ه‌ک", "ەک");
        CheckOneTerm(a, "ھ", "ه");
        CheckOneTerm(a, "ة", "ە");
    }

    public virtual void TestFinalH()
    {
        // always (and in final form by def), so frequently omitted
        CheckOneTerm(a, "ههه", "ههە");
    }

    public virtual void TestRR()
    {
        CheckOneTerm(a, "ڒ", "ڕ");
    }

    public virtual void TestInitialRR()
    {
        // always, so frequently omitted
        CheckOneTerm(a, "ررر", "ڕرر");
    }

    public virtual void TestRemove()
    {
        CheckOneTerm(a, "ـ", "");
        CheckOneTerm(a, "ً", "");
        CheckOneTerm(a, "ٌ", "");
        CheckOneTerm(a, "ٍ", "");
        CheckOneTerm(a, "َ", "");
        CheckOneTerm(a, "ُ", "");
        CheckOneTerm(a, "ِ", "");
        CheckOneTerm(a, "ّ", "");
        CheckOneTerm(a, "ْ", "");
        // we peek backwards in this case to look for h+200C, ensure this works
        CheckOneTerm(a, "‌", "");
    }

    public virtual void TestEmptyTerm()
    {
        Analyzer a = new AnonymousAnalyzer1();
        CheckOneTerm(a, "", "");
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new SoraniNormalizationFilter(tokenizer));
        }
    }
}