using Lucene.Analysis;
using Lucene.Analysis.Synonym;
using Lucene.Tests.Analysis;
using Lucene.Util;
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
public class TestLimitTokenPositionFilter : BaseTokenStreamTestCase
{
    public virtual void TestMaxPosition2()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            Analyzer a = new AnonymousAnalyzer(consumeAll);
            // don't use assertAnalyzesTo here, as the end offset is not the end of the string (unless
            // consumeAll is true, in which case it's correct)!
            AssertTokenStreamContents(a.TokenStream("dummy", "1  2     3  4  5"), new string[] { "1", "2" }, new int[] { 0, 3 }, new int[] { 1, 4 }, consumeAll ? 16 : null);
            AssertTokenStreamContents(a.TokenStream("dummy", new System.IO.StringReader("1 2 3 4 5")), new string[] { "1", "2" }, new int[] { 0, 2 }, new int[] { 1, 3 }, consumeAll ? 9 : null);
            // less than the limit, ensure we behave correctly
            AssertTokenStreamContents(a.TokenStream("dummy", "1  "), new string[] { "1" }, new int[] { 0 }, new int[] { 1 }, consumeAll ? 3 : null);
            // equal to limit
            AssertTokenStreamContents(a.TokenStream("dummy", "1  2  "), new string[] { "1", "2" }, new int[] { 0, 3 }, new int[] { 1, 4 }, consumeAll ? 6 : null);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        private bool consumeAll;

        public AnonymousAnalyzer(bool consumeAll)
        {
            this.consumeAll = consumeAll;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            // if we are consuming all tokens, we can use the checks, otherwise we can't
            tokenizer.SetEnableChecks(consumeAll);
            return new TokenStreamComponents(tokenizer, new LimitTokenPositionFilter(tokenizer, 2, consumeAll));
        }
    }

    public virtual void TestMaxPosition3WithSynonyms()
    {
        foreach (bool consumeAll in new bool[]
        {
            true,
            false
        }

        )
        {
            MockTokenizer tokenizer = WhitespaceMockTokenizer("one two three four five");
            // if we are consuming all tokens, we can use the checks, otherwise we can't
            tokenizer.SetEnableChecks(consumeAll);
            SynonymMap.Builder builder = new SynonymMap.Builder(true);
            builder.Add(new CharsRef("one"), new CharsRef("first"), true);
            builder.Add(new CharsRef("one"), new CharsRef("alpha"), true);
            builder.Add(new CharsRef("one"), new CharsRef("beguine"), true);
            CharsRefBuilder multiWordCharsRef = new CharsRefBuilder();
            SynonymMap.Builder.Join(new string[] { "and", "indubitably", "single", "only" }, multiWordCharsRef);
            builder.Add(new CharsRef("one"), multiWordCharsRef.Get(), true);
            SynonymMap.Builder.Join(new string[] { "dopple", "ganger" }, multiWordCharsRef);
            builder.Add(new CharsRef("two"), multiWordCharsRef.Get(), true);
            SynonymMap synonymMap = builder.Build();
            TokenStream stream = new SynonymFilter(tokenizer, synonymMap, true);
            stream = new LimitTokenPositionFilter(stream, 3, consumeAll);
            // "only", the 4th word of multi-word synonym "and indubitably single only" is not emitted,
            // since its position is greater than 3.
            AssertTokenStreamContents(stream, new string[] { "one", "first", "alpha", "beguine", "and", "two", "indubitably", "dopple", "three", "single", "ganger" }, new int[] { 1, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0 });
        }
    }

    public virtual void TestIllegalArguments()
    {
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            new LimitTokenPositionFilter(WhitespaceMockTokenizer("one two three four five"), 0);
        }));
    }
}