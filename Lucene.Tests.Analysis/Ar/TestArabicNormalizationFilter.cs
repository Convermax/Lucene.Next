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

namespace Lucene.Analysis.Ar;
public class TestArabicNormalizationFilter : BaseTokenStreamTestCase
{
    public virtual void TestAlifMadda()
    {
        Check("آجن", "اجن");
    }

    public virtual void TestAlifHamzaAbove()
    {
        Check("أحمد", "احمد");
    }

    public virtual void TestAlifHamzaBelow()
    {
        Check("إعاذ", "اعاذ");
    }

    public virtual void TestAlifMaksura()
    {
        Check("بنى", "بني");
    }

    public virtual void TestTehMarbuta()
    {
        Check("فاطمة", "فاطمه");
    }

    public virtual void TestTatweel()
    {
        Check("روبرـــــت", "روبرت");
    }

    public virtual void TestFatha()
    {
        Check("مَبنا", "مبنا");
    }

    public virtual void TestKasra()
    {
        Check("علِي", "علي");
    }

    public virtual void TestDamma()
    {
        Check("بُوات", "بوات");
    }

    public virtual void TestFathatan()
    {
        Check("ولداً", "ولدا");
    }

    public virtual void TestKasratan()
    {
        Check("ولدٍ", "ولد");
    }

    public virtual void TestDammatan()
    {
        Check("ولدٌ", "ولد");
    }

    public virtual void TestSukun()
    {
        Check("نلْسون", "نلسون");
    }

    public virtual void TestShaddah()
    {
        Check("هتميّ", "هتمي");
    }

    private void Check(string input, string expected)
    {
        MockTokenizer tokenStream = new MockTokenizer(MockTokenizer.WHITESPACE, false);
        tokenStream.SetReader(new System.IO.StringReader(input));
        ArabicNormalizationFilter filter = new ArabicNormalizationFilter(tokenStream);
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
            return new TokenStreamComponents(tokenizer, new ArabicNormalizationFilter(tokenizer));
        }
    }
}