using Lucene.Analysis;
using Lucene.Index;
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

namespace Lucene.Tests.Analysis;
public class TestLookaheadTokenFilter : BaseTokenStreamTestCase
{
    public virtual void TestRandomStrings()
    {
        Analyzer a = new AnonymousAnalyzer();
        int maxLength = TEST_NIGHTLY ? 8192 : 1024;
        CheckRandomData(Random(), a, 50 * RANDOM_MULTIPLIER, maxLength);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Random random = Random();
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, random.NextBoolean(), IndexWriter.MAX_TERM_LENGTH / 2);
            TokenStream output = new MockRandomLookaheadTokenFilter(random, tokenizer);
            return new TokenStreamComponents(tokenizer, output);
        }
    }

    private class NeverPeeksLookaheadTokenFilter : LookaheadTokenFilter<LookaheadTokenFilter.Position>
    {
        public NeverPeeksLookaheadTokenFilter(TokenStream input) : base(input)
        {
        }

        protected override LookaheadTokenFilter.Position NewPosition()
        {
            return new LookaheadTokenFilter.Position();
        }

        public override bool IncrementToken()
        {
            return NextToken();
        }
    }

    public virtual void TestNeverCallingPeek()
    {
        Analyzer a = new AnonymousAnalyzer1();
        int maxLength = TEST_NIGHTLY ? 8192 : 1024;
        CheckRandomData(Random(), a, 50 * RANDOM_MULTIPLIER, maxLength);
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, Random().NextBoolean(), IndexWriter.MAX_TERM_LENGTH / 2);
            TokenStream output = new NeverPeeksLookaheadTokenFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, output);
        }
    }

    public virtual void TestMissedFirstToken()
    {
        Analyzer analyzer = new AnonymousAnalyzer2();
        AssertAnalyzesTo(analyzer, "Only he who is running knows .", new string[] { "Only", "Only-huh?", "he", "he-huh?", "who", "who-huh?", "is", "is-huh?", "running", "running-huh?", "knows", "knows-huh?", ".", ".-huh?" });
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            TrivialLookaheadFilter filter = new TrivialLookaheadFilter(source);
            return new TokenStreamComponents(source, filter);
        }
    }
}