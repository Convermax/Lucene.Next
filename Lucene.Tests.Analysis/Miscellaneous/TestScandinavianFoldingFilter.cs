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

namespace Lucene.Analysis.Miscellaneous;
public class TestScandinavianFoldingFilter : BaseTokenStreamTestCase
{
    private Analyzer analyzer;
    public override void SetUp()
    {
        base.SetUp();
        analyzer = new AnonymousAnalyzer();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream stream = new ScandinavianFoldingFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }

    public override void TearDown()
    {
        analyzer.Dispose();
        base.TearDown();
    }

    public virtual void Test()
    {
        // should not cause ArrayOutOfBoundsException
        CheckOneTerm(analyzer, "aeäaeeea", "aaaeea");
        CheckOneTerm(analyzer, "aeäaeeeae", "aaaeea");
        CheckOneTerm(analyzer, "aeaeeeae", "aaeea");
        CheckOneTerm(analyzer, "bøen", "boen");
        CheckOneTerm(analyzer, "åene", "aene");
        CheckOneTerm(analyzer, "blåbærsyltetøj", "blabarsyltetoj");
        CheckOneTerm(analyzer, "blaabaarsyltetoej", "blabarsyltetoj");
        CheckOneTerm(analyzer, "blåbärsyltetöj", "blabarsyltetoj");
        CheckOneTerm(analyzer, "raksmorgas", "raksmorgas");
        CheckOneTerm(analyzer, "räksmörgås", "raksmorgas");
        CheckOneTerm(analyzer, "ræksmørgås", "raksmorgas");
        CheckOneTerm(analyzer, "raeksmoergaas", "raksmorgas");
        CheckOneTerm(analyzer, "ræksmörgaos", "raksmorgas");
        CheckOneTerm(analyzer, "ab", "ab");
        CheckOneTerm(analyzer, "ob", "ob");
        CheckOneTerm(analyzer, "Ab", "Ab");
        CheckOneTerm(analyzer, "Ob", "Ob");
        CheckOneTerm(analyzer, "å", "a");
        CheckOneTerm(analyzer, "aa", "a");
        CheckOneTerm(analyzer, "aA", "a");
        CheckOneTerm(analyzer, "ao", "a");
        CheckOneTerm(analyzer, "aO", "a");
        CheckOneTerm(analyzer, "AA", "A");
        CheckOneTerm(analyzer, "Aa", "A");
        CheckOneTerm(analyzer, "Ao", "A");
        CheckOneTerm(analyzer, "AO", "A");
        CheckOneTerm(analyzer, "æ", "a");
        CheckOneTerm(analyzer, "ä", "a");
        CheckOneTerm(analyzer, "Æ", "A");
        CheckOneTerm(analyzer, "Ä", "A");
        CheckOneTerm(analyzer, "ae", "a");
        CheckOneTerm(analyzer, "aE", "a");
        CheckOneTerm(analyzer, "Ae", "A");
        CheckOneTerm(analyzer, "AE", "A");
        CheckOneTerm(analyzer, "ö", "o");
        CheckOneTerm(analyzer, "ø", "o");
        CheckOneTerm(analyzer, "Ö", "O");
        CheckOneTerm(analyzer, "Ø", "O");
        CheckOneTerm(analyzer, "oo", "o");
        CheckOneTerm(analyzer, "oe", "o");
        CheckOneTerm(analyzer, "oO", "o");
        CheckOneTerm(analyzer, "oE", "o");
        CheckOneTerm(analyzer, "Oo", "O");
        CheckOneTerm(analyzer, "Oe", "O");
        CheckOneTerm(analyzer, "OO", "O");
        CheckOneTerm(analyzer, "OE", "O");
    }

    /// <summary>
    /// check that the empty string doesn't cause issues
    /// </summary>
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
            return new TokenStreamComponents(tokenizer, new ScandinavianFoldingFilter(tokenizer));
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomData()
    {
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
    }
}