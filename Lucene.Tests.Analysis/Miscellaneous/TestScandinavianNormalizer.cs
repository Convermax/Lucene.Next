using Lucene.Analysis;
using static Lucene.Analysis.Miscellaneous.ScandinavianNormalizer;
using Lucene.Analysis.Tokenattributes;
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
public class TestScandinavianNormalizer : BaseTokenStreamTestCase
{
    public virtual void TestNoFoldings()
    {
        Analyzer analyzer = CreateAnalyzer(Collections.EmptySet<Foldings>());
        CheckOneTerm(analyzer, "aa", "aa");
        CheckOneTerm(analyzer, "ao", "ao");
        CheckOneTerm(analyzer, "ae", "ae");
        CheckOneTerm(analyzer, "oo", "oo");
        CheckOneTerm(analyzer, "oe", "oe");
        analyzer.Dispose();
    }

    public virtual void TestAeFolding()
    {
        Analyzer analyzer = CreateAnalyzer(Set.Of(Foldings.AE));
        CheckOneTerm(analyzer, "aa", "aa");
        CheckOneTerm(analyzer, "ao", "ao");
        CheckOneTerm(analyzer, "ae", "æ");
        CheckOneTerm(analyzer, "aE", "æ");
        CheckOneTerm(analyzer, "Ae", "Æ");
        CheckOneTerm(analyzer, "AE", "Æ");
        CheckOneTerm(analyzer, "oo", "oo");
        CheckOneTerm(analyzer, "oe", "oe");
        analyzer.Dispose();
    }

    public virtual void TestAaFolding()
    {
        Analyzer analyzer = CreateAnalyzer(Set.Of(Foldings.AA));
        CheckOneTerm(analyzer, "aa", "å");
        CheckOneTerm(analyzer, "aA", "å");
        CheckOneTerm(analyzer, "Aa", "Å");
        CheckOneTerm(analyzer, "AA", "Å");
        CheckOneTerm(analyzer, "ao", "ao");
        CheckOneTerm(analyzer, "ae", "ae");
        CheckOneTerm(analyzer, "oo", "oo");
        CheckOneTerm(analyzer, "oe", "oe");
        analyzer.Dispose();
    }

    public virtual void TestOeFolding()
    {
        Analyzer analyzer = CreateAnalyzer(Set.Of(Foldings.OE));
        CheckOneTerm(analyzer, "aa", "aa");
        CheckOneTerm(analyzer, "ao", "ao");
        CheckOneTerm(analyzer, "ae", "ae");
        CheckOneTerm(analyzer, "oo", "oo");
        CheckOneTerm(analyzer, "oe", "ø");
        CheckOneTerm(analyzer, "oE", "ø");
        CheckOneTerm(analyzer, "Oe", "Ø");
        CheckOneTerm(analyzer, "OE", "Ø");
        analyzer.Dispose();
    }

    public virtual void TestOoFolding()
    {
        Analyzer analyzer = CreateAnalyzer(Set.Of(Foldings.OO));
        CheckOneTerm(analyzer, "aa", "aa");
        CheckOneTerm(analyzer, "ao", "ao");
        CheckOneTerm(analyzer, "ae", "ae");
        CheckOneTerm(analyzer, "oo", "ø");
        CheckOneTerm(analyzer, "oO", "ø");
        CheckOneTerm(analyzer, "Oo", "Ø");
        CheckOneTerm(analyzer, "OO", "Ø");
        CheckOneTerm(analyzer, "oe", "oe");
        analyzer.Dispose();
    }

    public virtual void TestAoFolding()
    {
        Analyzer analyzer = CreateAnalyzer(Set.Of(Foldings.AO));
        CheckOneTerm(analyzer, "aa", "aa");
        CheckOneTerm(analyzer, "ao", "å");
        CheckOneTerm(analyzer, "aO", "å");
        CheckOneTerm(analyzer, "Ao", "Å");
        CheckOneTerm(analyzer, "AO", "Å");
        CheckOneTerm(analyzer, "ae", "ae");
        CheckOneTerm(analyzer, "oo", "oo");
        CheckOneTerm(analyzer, "oe", "oe");
        analyzer.Dispose();
    }

    private Analyzer CreateAnalyzer(ISet<Foldings> foldings)
    {
        return new AnonymousAnalyzer(foldings);
    }

    private sealed class AnonymousTokenFilter : TokenFilter
    {
        private readonly CharTermAttribute charTermAttribute;
        private readonly ScandinavianNormalizer normalizer;
        private ISet<Foldings> foldings;

        public AnonymousTokenFilter(TokenStream input, ISet<Foldings> foldings) : base(input)
        {
            this.foldings = foldings;
            charTermAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            normalizer = new ScandinavianNormalizer(foldings);
        }

        public override bool IncrementToken()
        {
            if (!input.IncrementToken())
            {
                return false;
            }

            charTermAttribute.SetLength(normalizer.ProcessToken(charTermAttribute.Buffer(), charTermAttribute.Length));
            return true;
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        private ISet<Foldings> foldings;

        public AnonymousAnalyzer(ISet<Foldings> foldings)
        {
            this.foldings = foldings;
        }

        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TokenStream stream = new AnonymousTokenFilter(tokenizer, foldings);
            return new TokenStreamComponents(tokenizer, stream);
        }
    }
}