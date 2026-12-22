using Lucene.Analysis;
using Lucene.Analysis.Classic;
using Lucene.Analysis.Core;
using Lucene.Analysis.De;
using Lucene.Analysis.In;
using Lucene.Analysis.Ngram;
using Lucene.Analysis.Shingle;
using Lucene.Analysis.Standard;
using Lucene.Analysis.Synonym;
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
public class TestConditionalTokenFilter : BaseTokenStreamTestCase
{
    internal bool closed = false;
    internal bool ended = false;
    internal bool reset = false;
    private sealed class AssertingLowerCaseFilter : TokenFilter
    {
        private readonly CharTermAttribute termAtt;
        public AssertingLowerCaseFilter(TestConditionalTokenFilter pclass, TokenStream @in) : base(@in)
        {
            this.pclass = pclass;
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                CharacterUtils.ToLowerCase(termAtt.Buffer, 0, termAtt.Length);
                return true;
            }
            else
                return false;
        }

        public override void End()
        {
            base.End();
            this.pclass.ended = true;
        }

        public override void Dispose()
        {
            base.Dispose();
            this.pclass.closed = true;
        }

        public override void Reset()
        {
            base.Reset();
            this.pclass.reset = true;
        }

        private readonly TestConditionalTokenFilter pclass;
    }

    private class SkipMatchingFilter : ConditionalTokenFilter
    {
        private readonly Regex pattern;
        private readonly CharTermAttribute termAtt;
        internal SkipMatchingFilter(TokenStream input, Func<TokenStream, TokenStream> inputFactory, string termRegex) : base(input, inputFactory)
        {
            pattern = new Regex(termRegex, RegexOptions.Compiled);
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        protected override bool ShouldFilter()
        {
            return pattern.Matcher(termAtt.ToString()).Matches() == false;
        }
    }

    public virtual void TestSimple()
    {
        TokenStream stream = WhitespaceMockTokenizer("Alice Bob Clara David");
        TokenStream t = new SkipMatchingFilter(stream, s=> new AssertingLowerCaseFilter(this, s), ".*o.*");
        AssertTokenStreamContents(t, new string[] { "alice", "Bob", "clara", "david" });
        AssertTrue(closed);
        AssertTrue(reset);
        AssertTrue(ended);
    }

    private sealed class TokenSplitter : TokenFilter
    {
        internal readonly CharTermAttribute termAtt;
        internal State state = null;
        internal string half;
        public TokenSplitter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (half == null)
            {
                state = CaptureState();
                if (input.IncrementToken() == false)
                {
                    return false;
                }

                half = termAtt.ToString().Substring(4);
                termAtt.SetLength(4);
                return true;
            }

            RestoreState(state);
            termAtt.SetEmpty().Append(half);
            half = null;
            return true;
        }
    }

    public virtual void TestMultitokenWrapping()
    {
        TokenStream stream = WhitespaceMockTokenizer("tokenpos1 tokenpos2 tokenpos3 tokenpos4");
        TokenStream ts = new SkipMatchingFilter(stream, s => new TokenSplitter(s), ".*2.*");
        AssertTokenStreamContents(ts, new string[] { "toke", "npos1", "tokenpos2", "toke", "npos3", "toke", "npos4" });
    }

    private sealed class EndTrimmingFilter : FilteringTokenFilter
    {
        internal readonly OffsetAttribute offsetAtt;
        public EndTrimmingFilter(TokenStream @in) : base(@in)
        {
            offsetAtt = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
        }

        protected override bool Accept()
        {
            return true;
        }

        public override void End()
        {
            base.End();
            offsetAtt.SetOffset(0, offsetAtt.EndOffset() - 2);
        }
    }

    public virtual void TestEndPropagation()
    {
        CannedTokenStream cts2 = new CannedTokenStream(0, 20, new Token("alice", 0, 5), new Token("bob", 6, 8));
        TokenStream ts2 = new AnonymousConditionalTokenFilter(cts2, s => new EndTrimmingFilter(s));
        AssertTokenStreamContents(ts2, new string[] { "alice", "bob" }, null, null, null, null, null, 18);
        CannedTokenStream cts1 = new CannedTokenStream(0, 20, new Token("alice", 0, 5), new Token("bob", 6, 8));
        TokenStream ts1 = new AnonymousConditionalTokenFilter1(cts1, s => new EndTrimmingFilter(s));
        AssertTokenStreamContents(ts1, new string[] { "alice", "bob" }, null, null, null, null, null, 20);
    }

    private sealed class AnonymousConditionalTokenFilter : ConditionalTokenFilter
    {
        public AnonymousConditionalTokenFilter(TokenStream input, Func<TokenStream, TokenStream> inputFactory) : base(input, inputFactory)
        {
        }

        protected override bool ShouldFilter()
        {
            return true;
        }
    }

    private sealed class AnonymousConditionalTokenFilter1 : ConditionalTokenFilter
    {
        public AnonymousConditionalTokenFilter1(TokenStream input, Func<TokenStream, TokenStream> inputFactory) : base(input, inputFactory)
        {
        }

        protected override bool ShouldFilter()
        {
            return false;
        }
    }

    public virtual void TestWrapGraphs()
    {
        TokenStream stream = WhitespaceMockTokenizer("a b c d e");
        SynonymMap sm;
        using (Analyzer analyzer = new MockAnalyzer(Random()))
        {
            SolrSynonymParser parser = new SolrSynonymParser(true, true, analyzer);
            parser.Parse(new System.IO.StringReader("a b, f\nc d, g"));
            sm = parser.Build();
        }

        TokenStream ts = new SkipMatchingFilter(stream, ((@in) => new SynonymGraphFilter(@in, sm, true)), "c");
        AssertTokenStreamContents(ts, new string[] { "f", "a", "b", "c", "d", "e" }, null, null, null, new int[] { 1, 0, 1, 1, 1, 1 }, new int[] { 2, 1, 1, 1, 1, 1 });
    }

    public virtual void TestReadaheadWithNoFiltering()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        string input = "one two three four";
        using (TokenStream ts = analyzer.TokenStream("", input))
        {
            AssertTokenStreamContents(ts, new string[] { "one", "one two", "two", "two three", "three", "three four", "four" });
        }
    }

    private sealed class AnonymousConditionalTokenFilter2 : ConditionalTokenFilter
    {
        private Tokenizer source;
        private Func<TokenStream, ShingleFilter> value;

        public AnonymousConditionalTokenFilter2(Tokenizer source, Func<TokenStream, ShingleFilter> value): base(source, value)
        {
            this.source = source;
            this.value = value;
        }

        protected override bool ShouldFilter()
        {
            return true;
        }
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new ClassicTokenizer();
            TokenStream sink = new AnonymousConditionalTokenFilter2(source, ((@in) => new ShingleFilter(@in, 2)));
            return new TokenStreamComponents(source, sink);
        }
    }

    public virtual void TestReadaheadWithFiltering()
    {
        CharArraySet protectedTerms = new CharArraySet(2, true);
        protectedTerms.Add("three");
        Analyzer analyzer = new AnonymousAnalyzer1(protectedTerms);
        string input = "one two three four";
        using (TokenStream ts = analyzer.TokenStream("", input))
        {
            AssertTokenStreamContents(ts, new string[] { "one", "one two", "two", "three", "four" }, new int[] { 0, 0, 4, 8, 14 }, new int[] { 3, 7, 7, 13, 18 }, new int[] { 1, 0, 1, 1, 1 }, new int[] { 1, 2, 1, 1, 1 }, 18);
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new ClassicTokenizer();
            TokenStream sink = new ProtectedTermFilter(protectedTerms, source, ((@in) => new ShingleFilter(@in, 2)));
            sink = new ValidatingTokenFilter(sink, "1");
            return new TokenStreamComponents(source, sink);
        }

        private readonly CharArraySet protectedTerms;
        public AnonymousAnalyzer1(CharArraySet protectedTerms)
        {
            this.protectedTerms = protectedTerms;
        }
    }

    public virtual void TestFilteringWithReadahead()
    {
        CharArraySet protectedTerms = new CharArraySet(2, true);
        protectedTerms.Add("two");
        protectedTerms.Add("two three");
        Analyzer analyzer = new AnonymousAnalyzer2(protectedTerms);
        string input = "one two three four";
        using (TokenStream ts = analyzer.TokenStream("", input))
        {
            AssertTokenStreamContents(ts, new string[] { "two", "two three" }, new int[] { 4, 4 }, new int[] { 7, 13 }, new int[] { 2, 0 }, new int[] { 1, 2 }, 18);
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new StandardTokenizer();
            TokenStream sink = new ShingleFilter(source, 3);
            sink = new ProtectedTermFilter(protectedTerms, sink, ((@in) => new TypeTokenFilter(@in, Collections.Singleton("ALL"), true)));
            return new TokenStreamComponents(source, sink);
        }

        private readonly CharArraySet protectedTerms;
        public AnonymousAnalyzer2(CharArraySet protectedTerms)
        {
            this.protectedTerms = protectedTerms;
        }
    }

    public virtual void TestMultipleConditionalFilters()
    {
        TokenStream stream = WhitespaceMockTokenizer("Alice Bob Clara David");
        TokenStream t = new SkipMatchingFilter(stream, ((@in) =>
        {
            TruncateTokenFilter truncateFilter = TruncateTokenFilter.TruncateAfterCodePoints(@in, 2);
            return new AssertingLowerCaseFilter(this, truncateFilter);
        }), ".*o.*");
        AssertTokenStreamContents(t, new string[] { "al", "Bob", "cl", "da" });
        AssertTrue(closed);
        AssertTrue(reset);
        AssertTrue(ended);
    }

    public virtual void TestFilteredTokenFilters()
    {
        CharArraySet protectedTerms = new CharArraySet(2, true);
        protectedTerms.Add("foobar");
        TokenStream ts = WhitespaceMockTokenizer("wuthering foobar abc");
        ts = new ProtectedTermFilter(protectedTerms, ts, ((@in) => new LengthFilter(@in, 1, 4)));
        AssertTokenStreamContents(ts, new string[] { "foobar", "abc" });
        ts = WhitespaceMockTokenizer("foobar abc");
        ts = new ProtectedTermFilter(protectedTerms, ts, ((@in) => new LengthFilter(@in, 1, 4)));
        AssertTokenStreamContents(ts, new string[] { "foobar", "abc" });
    }

    public virtual void TestConsistentOffsets()
    {
        int seed = Random().NextInt();
        Analyzer analyzer = new AnonymousAnalyzer3(seed);
        CheckRandomData(Random(), analyzer, 1);
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer source = new NGramTokenizer();
            TokenStream sink = new ValidatingTokenFilter(new KeywordRepeatFilter(source), "stage 0");
            sink = new ValidatingTokenFilter(sink, "stage 1");
            sink = new RandomSkippingFilter(sink, seed, ((@in) => new TypeTokenFilter(@in, Collections.Singleton<string>("word"))));
            sink = new ValidatingTokenFilter(sink, "last stage");
            return new TokenStreamComponents(source, sink);
        }

        private readonly int seed;
        public AnonymousAnalyzer3(int seed)
        {
            this.seed = seed;
        }
    }

    public virtual void TestEndWithShingles()
    {
        TokenStream ts = WhitespaceMockTokenizer("cyk jvboq मॢि");
        ts = new GermanStemFilter(ts);
        ts = new NonRandomSkippingFilter(ts, ((@in) => new FixedShingleFilter(@in, 2)), true, false, true);
        ts = new NonRandomSkippingFilter(ts, s=> new IndicNormalizationFilter(s), true);
        AssertTokenStreamContents(ts, new string[] { "jvboq" });
    }

    public virtual void TestInternalPositionAdjustment()
    {
        // check that the partial TokenStream sent to the condition filter begins with a posInc of 1,
        // even if the input stream has a posInc of 0 at that position, and that the filtered stream
        // has the correct posInc afterwards
        TokenStream ts = WhitespaceMockTokenizer("one two three");
        ts = new KeywordRepeatFilter(ts);
        ts = new NonRandomSkippingFilter(ts, s => new PositionAssertingTokenFilter(s), false, true, true, true, true, false);
        AssertTokenStreamContents(ts, new string[] { "one", "one", "two", "two", "three", "three" }, new int[] { 1, 0, 1, 0, 1, 0 });
    }

    private sealed class PositionAssertingTokenFilter : TokenFilter
    {
        internal bool reset = false;
        internal readonly PositionIncrementAttribute posIncAtt;
        public PositionAssertingTokenFilter(TokenStream input) : base(input)
        {
            posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        public override void Reset()
        {
            base.Reset();
            this.reset = true;
        }

        public override bool IncrementToken()
        {
            bool more = input.IncrementToken();
            if (more && reset)
            {
                AssertEquals(1, posIncAtt.GetPositionIncrement());
            }

            reset = false;
            return more;
        }
    }

    private class RandomSkippingFilter : ConditionalTokenFilter
    {
        internal Random random;
        internal readonly int seed;
        public RandomSkippingFilter(TokenStream input, int seed, Func<TokenStream, TokenStream> inputFactory) : base(input, inputFactory)
        {
            this.seed = seed;
            this.random = new Random(seed);
        }

        protected override bool ShouldFilter()
        {
            return random.NextBoolean();
        }

        public override void Reset()
        {
            base.Reset();
            random = new Random(seed);
        }
    }

    private class NonRandomSkippingFilter : ConditionalTokenFilter
    {
        internal readonly bool[] shouldFilters;
        internal int pos;
        /// <summary>
        /// Create a new BypassingTokenFilter
        /// </summary>
        /// <param name = "input">the input TokenStream</param>
        /// <param name = "inputFactory">a factory function to create a new instance of the TokenFilter to wrap</param>
        public NonRandomSkippingFilter(TokenStream input, Func<TokenStream, TokenStream> inputFactory, params bool[] shouldFilters) : base(input, inputFactory)
        {
            this.shouldFilters = shouldFilters;
        }

        protected override bool ShouldFilter()
        {
            return shouldFilters[pos++ % shouldFilters.Length];
        }

        public override void Reset()
        {
            base.Reset();
            pos = 0;
        }
    }
}