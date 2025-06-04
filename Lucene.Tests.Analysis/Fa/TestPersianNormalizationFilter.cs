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

namespace Lucene.Analysis.Fa;
public class TestPersianNormalizationFilter : BaseTokenStreamTestCase
{
    public virtual void TestFarsiYeh()
    {
        Check("های", "هاي");
    }

    public virtual void TestYehBarree()
    {
        Check("هاے", "هاي");
    }

    public virtual void TestKeheh()
    {
        Check("کشاندن", "كشاندن");
    }

    public virtual void TestHehYeh()
    {
        Check("كتابۀ", "كتابه");
    }

    public virtual void TestHehHamzaAbove()
    {
        Check("كتابهٔ", "كتابه");
    }

    public virtual void TestHehGoal()
    {
        Check("زادہ", "زاده");
    }

    private void Check(string input, string expected)
    {
        MockTokenizer tokenStream = WhitespaceMockTokenizer(input);
        PersianNormalizationFilter filter = new PersianNormalizationFilter(tokenStream);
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
            return new TokenStreamComponents(tokenizer, new PersianNormalizationFilter(tokenizer));
        }
    }
}