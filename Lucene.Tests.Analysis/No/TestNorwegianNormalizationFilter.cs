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

namespace Lucene.Analysis.No;
public class TestNorwegianNormalizationFilter : BaseTokenStreamTestCase
{
    public virtual void TestDefault()
    {
        Analyzer analyzer = CreateAnalyzer();
        // should not cause ArrayIndexOutOfBoundsException
        CheckOneTerm(analyzer, "aeäaeeea", "æææeea");
        CheckOneTerm(analyzer, "aeäaeeeae", "æææeeæ");
        CheckOneTerm(analyzer, "aeaeeeae", "ææeeæ");
        CheckOneTerm(analyzer, "bøen", "bøen");
        CheckOneTerm(analyzer, "bOEen", "bØen");
        CheckOneTerm(analyzer, "åene", "åene");
        CheckOneTerm(analyzer, "blåbærsyltetøj", "blåbærsyltetøj");
        CheckOneTerm(analyzer, "blaabaersyltetöj", "blåbærsyltetøj");
        CheckOneTerm(analyzer, "räksmörgås", "ræksmørgås");
        CheckOneTerm(analyzer, "raeksmörgaas", "ræksmørgås");
        CheckOneTerm(analyzer, "raeksmoergås", "ræksmørgås");
        CheckOneTerm(analyzer, "ab", "ab");
        CheckOneTerm(analyzer, "ob", "ob");
        CheckOneTerm(analyzer, "Ab", "Ab");
        CheckOneTerm(analyzer, "Ob", "Ob");
        CheckOneTerm(analyzer, "å", "å");
        CheckOneTerm(analyzer, "aa", "å");
        CheckOneTerm(analyzer, "aA", "å");
        CheckOneTerm(analyzer, "ao", "ao");
        CheckOneTerm(analyzer, "aO", "aO");
        CheckOneTerm(analyzer, "AA", "Å");
        CheckOneTerm(analyzer, "Aa", "Å");
        CheckOneTerm(analyzer, "Ao", "Ao");
        CheckOneTerm(analyzer, "AO", "AO");
        CheckOneTerm(analyzer, "æ", "æ");
        CheckOneTerm(analyzer, "ä", "æ");
        CheckOneTerm(analyzer, "Æ", "Æ");
        CheckOneTerm(analyzer, "Ä", "Æ");
        CheckOneTerm(analyzer, "ae", "æ");
        CheckOneTerm(analyzer, "aE", "æ");
        CheckOneTerm(analyzer, "Ae", "Æ");
        CheckOneTerm(analyzer, "AE", "Æ");
        CheckOneTerm(analyzer, "ö", "ø");
        CheckOneTerm(analyzer, "ø", "ø");
        CheckOneTerm(analyzer, "Ö", "Ø");
        CheckOneTerm(analyzer, "Ø", "Ø");
        CheckOneTerm(analyzer, "oo", "oo");
        CheckOneTerm(analyzer, "oe", "ø");
        CheckOneTerm(analyzer, "oO", "oO");
        CheckOneTerm(analyzer, "oE", "ø");
        CheckOneTerm(analyzer, "Oo", "Oo");
        CheckOneTerm(analyzer, "Oe", "Ø");
        CheckOneTerm(analyzer, "OO", "OO");
        CheckOneTerm(analyzer, "OE", "Ø");
        analyzer.Dispose();
    }

    /// <summary>
    /// check that the empty string doesn't cause issues
    /// </summary>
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
            return new TokenStreamComponents(tokenizer, new ScandinavianNormalizationFilter(tokenizer));
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomData()
    {
        Analyzer analyzer = CreateAnalyzer();
        CheckRandomData(Random(), analyzer, 200 * RANDOM_MULTIPLIER);
        analyzer.Dispose();
    }

    private Analyzer CreateAnalyzer()
    {
        return new AnonymousAnalyzer1();
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        protected override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream stream = new NorwegianNormalizationFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }
}