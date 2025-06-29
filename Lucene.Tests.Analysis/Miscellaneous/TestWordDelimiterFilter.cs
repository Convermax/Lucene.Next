using Lucene.Analysis;
using Lucene.Analysis.Core;
using Lucene.Analysis.En;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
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
[Obsolete("Obsolete")]
public class TestWordDelimiterFilter : BaseTokenStreamTestCase
{
    private static readonly int CATENATE_ALL = WordDelimiterFilter.CATENATE_ALL;
    private static readonly int CATENATE_NUMBERS = WordDelimiterFilter.CATENATE_NUMBERS;
    private static readonly int CATENATE_WORDS = WordDelimiterFilter.CATENATE_WORDS;
    private static readonly int GENERATE_NUMBER_PARTS = WordDelimiterFilter.GENERATE_NUMBER_PARTS;
    private static readonly int GENERATE_WORD_PARTS = WordDelimiterFilter.GENERATE_WORD_PARTS;
    private static readonly int IGNORE_KEYWORDS = WordDelimiterFilter.IGNORE_KEYWORDS;
    private static readonly int PRESERVE_ORIGINAL = WordDelimiterFilter.PRESERVE_ORIGINAL;
    private static readonly int SPLIT_ON_CASE_CHANGE = WordDelimiterFilter.SPLIT_ON_CASE_CHANGE;
    private static readonly int SPLIT_ON_NUMERICS = WordDelimiterFilter.SPLIT_ON_NUMERICS;
    private static readonly int STEM_ENGLISH_POSSESSIVE = WordDelimiterFilter.STEM_ENGLISH_POSSESSIVE;
    private static readonly byte[] DEFAULT_WORD_DELIM_TABLE = WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE;
    public virtual void TestOffsets()
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        // test that subwords and catenated subwords have
        // the correct offsets.
        WordDelimiterFilter wdf = new WordDelimiterFilter(new CannedTokenStream(new Token("foo-bar", 5, 12)), DEFAULT_WORD_DELIM_TABLE, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "foo", "foobar", "bar" }, new int[] { 5, 5, 9 }, new int[] { 8, 12, 12 });
        wdf = new WordDelimiterFilter(new CannedTokenStream(new Token("foo-bar", 5, 6)), DEFAULT_WORD_DELIM_TABLE, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "foo", "bar", "foobar" }, new int[] { 5, 5, 5 }, new int[] { 6, 6, 6 });
    }

    public virtual void TestOffsetChange()
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        WordDelimiterFilter wdf = new WordDelimiterFilter(new CannedTokenStream(new Token("übelkeit)", 7, 16)), DEFAULT_WORD_DELIM_TABLE, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "übelkeit" }, new int[] { 7 }, new int[] { 15 });
    }

    public virtual void TestOffsetChange2()
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        WordDelimiterFilter wdf = new WordDelimiterFilter(new CannedTokenStream(new Token("(übelkeit", 7, 17)), DEFAULT_WORD_DELIM_TABLE, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "übelkeit" }, new int[] { 8 }, new int[] { 17 });
    }

    public virtual void TestOffsetChange3()
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        WordDelimiterFilter wdf = new WordDelimiterFilter(new CannedTokenStream(new Token("(übelkeit", 7, 16)), DEFAULT_WORD_DELIM_TABLE, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "übelkeit" }, new int[] { 8 }, new int[] { 16 });
    }

    public virtual void TestOffsetChange4()
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        WordDelimiterFilter wdf = new WordDelimiterFilter(new CannedTokenStream(new Token("(foo,bar)", 7, 16)), DEFAULT_WORD_DELIM_TABLE, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "foo", "foobar", "bar" }, new int[] { 8, 8, 12 }, new int[] { 11, 15, 15 });
    }

    public virtual void DoSplit(string input, params string[] output)
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        WordDelimiterFilter wdf = new WordDelimiterFilter(KeywordMockTokenizer(input), WordDelimiterIterator.DEFAULT_WORD_DELIM_TABLE, flags, null);
        AssertTokenStreamContents(wdf, output);
    }

    public virtual void TestSplits()
    {
        DoSplit("basic-split", "basic", "split");
        DoSplit("camelCase", "camel", "Case");
        // non-space marking symbol shouldn't cause split
        // this is an example in Thai
        DoSplit("บ้าน", "บ้าน");
        // possessive followed by delimiter
        DoSplit("test's'", "test");
        // some russian upper and lowercase
        DoSplit("Роберт", "Роберт");
        // now cause a split (russian camelCase)
        DoSplit("РобЕрт", "Роб", "Ерт");
        // a composed titlecase character, don't split
        DoSplit("aǅungla", "aǅungla");
        // a modifier letter, don't split
        DoSplit("ســـــــــــــــــلام", "ســـــــــــــــــلام");
        // enclosing mark, don't split
        DoSplit("test⃝", "test⃝");
        // combining spacing mark (the virama), don't split
        DoSplit("हिन्दी", "हिन्दी");
        // don't split non-ascii digits
        DoSplit("١٢٣٤", "١٢٣٤");
        // don't split supplementaries into unpaired surrogates
        DoSplit("𠀀𠀀", "𠀀𠀀");
    }

    public virtual void DoSplitPossessive(int stemPossessive, string input, params string[] output)
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS;
        flags |= (stemPossessive == 1) ? STEM_ENGLISH_POSSESSIVE : 0;
        WordDelimiterFilter wdf = new WordDelimiterFilter(KeywordMockTokenizer(input), flags, null);
        AssertTokenStreamContents(wdf, output);
    }

    /*
     * Test option that allows disabling the special "'s" stemming, instead treating the single quote like other delimiters.
     */
    public virtual void TestPossessives()
    {
        DoSplitPossessive(1, "ra's", "ra");
        DoSplitPossessive(0, "ra's", "ra", "s");
    }

    /*
     * Set a large position increment gap of 10 if the token is "largegap" or "/"
     */
    private sealed class LargePosIncTokenFilter : TokenFilter
    {
        private CharTermAttribute termAtt;
        private PositionIncrementAttribute posIncAtt;
        public LargePosIncTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            posIncAtt = AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (termAtt.ToString().Equals("largegap") || termAtt.ToString().Equals("/"))
                    posIncAtt.SetPositionIncrement(10);
                return true;
            }
            else
            {
                return false;
            }
        }
    }

    public virtual void TestPositionIncrements()
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        CharArraySet protWords = new CharArraySet(new HashSet<string>(DummyArrays.AsList("NUTCH")), false);
        /* analyzer that uses whitespace + wdf */
        Analyzer a = new AnonymousAnalyzer(flags, protWords);
        /* in this case, works as expected. */
        AssertAnalyzesTo(a, "LUCENE / SOLR", new string[] { "LUCENE", "SOLR" }, new int[] { 0, 9 }, new int[] { 6, 13 }, null, new int[] { 1, 1 }, null, false);
        /* only in this case, posInc of 2 ?! */
        AssertAnalyzesTo(a, "LUCENE / solR", new string[] { "LUCENE", "sol", "solR", "R" }, new int[] { 0, 9, 9, 12 }, new int[] { 6, 12, 13, 13 }, null, new int[] { 1, 1, 0, 1 }, null, false);
        AssertAnalyzesTo(a, "LUCENE / NUTCH SOLR", new string[] { "LUCENE", "NUTCH", "SOLR" }, new int[] { 0, 9, 15 }, new int[] { 6, 14, 19 }, null, new int[] { 1, 1, 1 }, null, false);
        /* analyzer that will consume tokens with large position increments */
        Analyzer a2 = new AnonymousAnalyzer1(flags, protWords);
        /* increment of "largegap" is preserved */
        AssertAnalyzesTo(a2, "LUCENE largegap SOLR", new string[] { "LUCENE", "largegap", "SOLR" }, new int[] { 0, 7, 16 }, new int[] { 6, 15, 20 }, null, new int[] { 1, 10, 1 }, null, false);
        /* the "/" had a position increment of 10, where did it go?!?!! */
        AssertAnalyzesTo(a2, "LUCENE / SOLR", new string[] { "LUCENE", "SOLR" }, new int[] { 0, 9 }, new int[] { 6, 13 }, null, new int[] { 1, 11 }, null, false);
        /* in this case, the increment of 10 from the "/" is carried over */
        AssertAnalyzesTo(a2, "LUCENE / solR", new string[] { "LUCENE", "sol", "solR", "R" }, new int[] { 0, 9, 9, 12 }, new int[] { 6, 12, 13, 13 }, null, new int[] { 1, 11, 0, 1 }, null, false);
        AssertAnalyzesTo(a2, "LUCENE / NUTCH SOLR", new string[] { "LUCENE", "NUTCH", "SOLR" }, new int[] { 0, 9, 15 }, new int[] { 6, 14, 19 }, null, new int[] { 1, 11, 1 }, null, false);
        Analyzer a3 = new AnonymousAnalyzer2(flags, protWords);
        AssertAnalyzesTo(a3, "lucene.solr", new string[] { "lucene", "lucenesolr", "solr" }, new int[] { 0, 0, 7 }, new int[] { 6, 11, 11 }, null, new int[] { 1, 0, 1 }, null, false);
        /* the stopword should add a gap here */
        AssertAnalyzesTo(a3, "the lucene.solr", new string[] { "lucene", "lucenesolr", "solr" }, new int[] { 4, 4, 11 }, new int[] { 10, 15, 15 }, null, new int[] { 2, 0, 1 }, null, false);
        IOUtils.Dispose(a, a2, a3);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, protWords));
        }

        private readonly int flags;
        private readonly CharArraySet protWords;
        public AnonymousAnalyzer(int flags, CharArraySet protWords)
        {
            this.flags = flags;
            this.protWords = protWords;
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(new LargePosIncTokenFilter(tokenizer), flags, protWords));
        }

        private readonly int flags;
        private readonly CharArraySet protWords;
        public AnonymousAnalyzer1(int flags, CharArraySet protWords)
        {
            this.flags = flags;
            this.protWords = protWords;
        }
    }

    private sealed class AnonymousAnalyzer2 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            StopFilter filter = new StopFilter(tokenizer, EnglishAnalyzer.ENGLISH_STOP_WORDS_SET);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(filter, flags, protWords));
        }

        private readonly int flags;
        private readonly CharArraySet protWords;
        public AnonymousAnalyzer2(int flags, CharArraySet protWords)
        {
            this.flags = flags;
            this.protWords = protWords;
        }
    }

    public virtual void TestKeywordFilter()
    {
        AssertAnalyzesTo(KeywordTestAnalyzer(GENERATE_WORD_PARTS), "abc-def klm-nop kpop", new string[] { "abc", "def", "klm", "nop", "kpop" });
        AssertAnalyzesTo(KeywordTestAnalyzer(GENERATE_WORD_PARTS | IGNORE_KEYWORDS), "abc-def klm-nop kpop", new string[] { "abc", "def", "klm-nop", "kpop" }, new int[] { 0, 4, 8, 16 }, new int[] { 3, 7, 15, 20 }, null, new int[] { 1, 1, 1, 1 }, null, false);
    }

    private Analyzer KeywordTestAnalyzer(int flags)
    {
        return new AnonymousAnalyzer3(flags);
    }

    private sealed class AnonymousKeywordMarkerFilter : KeywordMarkerFilter
    {
        private readonly CharTermAttribute term ;

        public AnonymousKeywordMarkerFilter(TokenStream @in) : base(@in)
        {
            term = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        }

        protected override bool IsKeyword()
        {
            // Marks terms starting with the letter 'k' as keywords
            return term.ToString().CharAt(0) == 'k';
        }
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            KeywordMarkerFilter kFilter = new AnonymousKeywordMarkerFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(kFilter, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer3(int flags)
        {
            this.flags = flags;
        }
    }

    /// <summary>
    /// concat numbers + words + all
    /// </summary>
    public virtual void TestLotsOfConcatenating()
    {
        int flags = GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_WORDS | CATENATE_NUMBERS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        /* analyzer that uses whitespace + wdf */
        Analyzer a = new AnonymousAnalyzer4(flags);
        AssertAnalyzesTo(a, "abc-def-123-456", new string[] { "abc", "abcdef", "abcdef123456", "def", "123", "123456", "456" }, new int[] { 0, 0, 0, 4, 8, 8, 12 }, new int[] { 3, 7, 15, 7, 11, 15, 15 }, null, new int[] { 1, 0, 0, 1, 1, 0, 1 }, null, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer4(int flags)
        {
            this.flags = flags;
        }
    }

    /// <summary>
    /// concat numbers + words + all + preserve original
    /// </summary>
    public virtual void TestLotsOfConcatenating2()
    {
        int flags = PRESERVE_ORIGINAL | GENERATE_WORD_PARTS | GENERATE_NUMBER_PARTS | CATENATE_WORDS | CATENATE_NUMBERS | CATENATE_ALL | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS | STEM_ENGLISH_POSSESSIVE;
        /* analyzer that uses whitespace + wdf */
        Analyzer a = new AnonymousAnalyzer5(flags);
        AssertAnalyzesTo(a, "abc-def-123-456", new string[] { "abc-def-123-456", "abc", "abcdef", "abcdef123456", "def", "123", "123456", "456" }, new int[] { 0, 0, 0, 0, 4, 8, 8, 12 }, new int[] { 15, 3, 7, 15, 7, 11, 15, 15 }, null, new int[] { 1, 0, 0, 0, 1, 1, 0, 1 }, null, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer5(int flags)
        {
            this.flags = flags;
        }
    }

    /// <summary>
    /// blast some random strings through the analyzer
    /// </summary>
    public virtual void TestRandomStrings()
    {
        int numIterations = AtLeast(3);
        for (int i = 0; i < numIterations; i++)
        {
            int flags = Random().NextInt(512);
            CharArraySet protectedWords;
            if (Random().NextBoolean())
            {
                protectedWords = new CharArraySet(new HashSet<string>(DummyArrays.AsList("a", "b", "cd")), false);
            }
            else
            {
                protectedWords = null;
            }

            Analyzer a = new AnonymousAnalyzer6(flags, protectedWords);
            // TODO: properly support positionLengthAttribute
            CheckRandomData(Random(), a, 100 * RANDOM_MULTIPLIER, 20, false, false);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer6 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, protectedWords));
        }

        private readonly int flags;
        private readonly CharArraySet protectedWords;
        public AnonymousAnalyzer6(int flags, CharArraySet protectedWords)
        {
            this.flags = flags;
            this.protectedWords = protectedWords;
        }
    }

    /// <summary>
    /// blast some enormous random strings through the analyzer
    /// </summary>
    public virtual void TestRandomHugeStrings()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            int flags = Random().NextInt(512);
            CharArraySet protectedWords;
            if (Random().NextBoolean())
            {
                protectedWords = new CharArraySet(new HashSet<string>(DummyArrays.AsList("a", "b", "cd")), false);
            }
            else
            {
                protectedWords = null;
            }

            Analyzer a = new AnonymousAnalyzer7(flags, protectedWords);
            // TODO: properly support positionLengthAttribute
            CheckRandomData(Random(), a, 10 * RANDOM_MULTIPLIER, 8192, false, false);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer7 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false, IndexWriter.MAX_TERM_LENGTH / 2);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, protectedWords));
        }

        private readonly int flags;
        private readonly CharArraySet protectedWords;
        public AnonymousAnalyzer7(int flags, CharArraySet protectedWords)
        {
            this.flags = flags;
            this.protectedWords = protectedWords;
        }
    }

    public virtual void TestEmptyTerm()
    {
        Random random = Random();
        for (int i = 0; i < 512; i++)
        {
            int flags = i;
            CharArraySet protectedWords;
            if (random.NextBoolean())
            {
                protectedWords = new CharArraySet(new HashSet<string>(DummyArrays.AsList("a", "b", "cd")), false);
            }
            else
            {
                protectedWords = null;
            }

            Analyzer a = new AnonymousAnalyzer8(flags, protectedWords);
            // depending upon options, this thing may or may not preserve the empty term
            CheckAnalysisConsistency(random, a, random.NextBoolean(), "");
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer8 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, protectedWords));
        }

        private readonly int flags;
        private readonly CharArraySet protectedWords;
        public AnonymousAnalyzer8(int flags, CharArraySet protectedWords)
        {
            this.flags = flags;
            this.protectedWords = protectedWords;
        }
    }

    public virtual void TestOnlyNumbers()
    {
        int flags = GENERATE_WORD_PARTS | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS;
        Analyzer a = new AnonymousAnalyzer9(flags);
        AssertAnalyzesTo(a, "7-586", new string[] { }, new int[] { }, new int[] { }, null, new int[] { }, null, false);
    }

    private sealed class AnonymousAnalyzer9 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer9(int flags)
        {
            this.flags = flags;
        }
    }

    public virtual void TestNumberPunct()
    {
        int flags = GENERATE_WORD_PARTS | SPLIT_ON_CASE_CHANGE | SPLIT_ON_NUMERICS;
        Analyzer a = new AnonymousAnalyzer10(flags);
        AssertAnalyzesTo(a, "6-", new string[] { "6" }, new int[] { 0 }, new int[] { 1 }, null, new int[] { 1 }, null, false);
    }

    private sealed class AnonymousAnalyzer10 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterFilter(tokenizer, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer10(int flags)
        {
            this.flags = flags;
        }
    }
}