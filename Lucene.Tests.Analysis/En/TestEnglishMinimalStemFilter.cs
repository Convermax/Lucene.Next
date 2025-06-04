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

namespace Lucene.Analysis.En;
public class TestEnglishMinimalStemFilter : BaseTokenStreamTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(source, new EnglishMinimalStemFilter(source));
        }
    }

    public override void TearDown()
    {
        analyzer.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// Test some examples from various papers about this technique
    /// </summary>
    public virtual void TestExamples()
    {
        CheckOneTerm(analyzer, "queries", "query");
        CheckOneTerm(analyzer, "phrases", "phrase");
        CheckOneTerm(analyzer, "corpus", "corpus");
        CheckOneTerm(analyzer, "stress", "stress");
        CheckOneTerm(analyzer, "kings", "king");
        CheckOneTerm(analyzer, "panels", "panel");
        CheckOneTerm(analyzer, "aerodynamics", "aerodynamic");
        CheckOneTerm(analyzer, "congress", "congress");
        CheckOneTerm(analyzer, "serious", "serious");
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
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
            return new TokenStreamComponents(tokenizer, new EnglishMinimalStemFilter(tokenizer));
        }
    }
}