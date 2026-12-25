using System.Text;
using Lucene.Analysis.Core;
using Lucene.Analysis.En;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Analysis.Miscellaneous.WordDelimiterGraphFilter;
using static Lucene.Analysis.Miscellaneous.WordDelimiterIterator;

namespace Lucene.Analysis.Miscellaneous;

public class TestWordDelimiterGraphFilter : BaseTokenStreamTestCase
{
    public virtual void TestOffsets()
    {
        int flags = GenerateWordParts | GenerateNumberParts | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        // test that subwords and catenated subwords have
        // the correct offsets.
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(new CannedTokenStream(new Token("foo-bar", 5, 12)), true, DefaultWordDelimTable, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "foobar", "foo", "bar" }, new int[] { 5, 5, 9 }, new int[] { 12, 8, 12 });
        // with illegal offsets:
        wdf = new WordDelimiterGraphFilter(new CannedTokenStream(new Token("foo-bar", 5, 6)), true, DefaultWordDelimTable, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "foobar", "foo", "bar" }, new int[] { 5, 5, 5 }, new int[] { 6, 6, 6 });
    }

    public virtual void TestOffsetChange()
    {
        int flags = GenerateWordParts | GenerateNumberParts | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(new CannedTokenStream(new Token("übelkeit)", 7, 16)), true, DefaultWordDelimTable, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "übelkeit" }, new int[] { 7 }, new int[] { 15 });
    }

    public virtual void TestOffsetChange2()
    {
        int flags = GenerateWordParts | GenerateNumberParts | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(new CannedTokenStream(new Token("(übelkeit", 7, 17)), true, DefaultWordDelimTable, flags, null);
        // illegal offsets:
        AssertTokenStreamContents(wdf, new string[] { "übelkeit" }, new int[] { 7 }, new int[] { 17 });
    }

    public virtual void TestOffsetChange3()
    {
        int flags = GenerateWordParts | GenerateNumberParts | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(new CannedTokenStream(new Token("(übelkeit", 7, 16)), true, DefaultWordDelimTable, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "übelkeit" }, new int[] { 8 }, new int[] { 16 });
    }

    public virtual void TestOffsetChange4()
    {
        int flags = GenerateWordParts | GenerateNumberParts | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(new CannedTokenStream(new Token("(foo,bar)", 7, 16)), true, DefaultWordDelimTable, flags, null);
        AssertTokenStreamContents(wdf, new string[] { "foobar", "foo", "bar" }, new int[] { 8, 8, 12 }, new int[] { 15, 11, 15 });
    }

    public virtual void DoSplit(string input, params string[] output)
    {
        int flags = GenerateWordParts | GenerateNumberParts | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(KeywordMockTokenizer(input), false, WordDelimiterIterator.DefaultWordDelimTable, flags, null);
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
        int flags = GenerateWordParts | GenerateNumberParts | SplitOnCaseChange | SplitOnNumerics;
        flags |= (stemPossessive == 1) ? StemEnglishPossessive : 0;
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(KeywordMockTokenizer(input), flags, null);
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

    public virtual void TestTokenType()
    {
        int flags = GenerateWordParts | GenerateNumberParts | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        // test that subwords and catenated subwords have
        // the correct offsets.
        Token token = new Token("foo-bar", 5, 12);
        token.Type = "mytype";
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(new CannedTokenStream(token), flags, null);
        AssertTokenStreamContents(wdf, new string[] { "foobar", "foo", "bar" }, new string[] { "mytype", "mytype", "mytype" });
    }

    /*
     * Set a large position increment gap of 10 if the token is "largegap" or "/"
     */
    private sealed class LargePosIncTokenFilter : TokenFilter
    {
        private ICharTermAttribute termAtt;
        private IPositionIncrementAttribute posIncAtt;
        public LargePosIncTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            posIncAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (termAtt.ToString().Equals("largegap") || termAtt.ToString().Equals("/"))
                    posIncAtt.PositionIncrement = 10;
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
        Analyzer a4 = new AnonymousAnalyzer();
        AssertAnalyzesTo(a4, "SAL_S8371 - SAL", new string[] { "SAL_S8371", "SAL", "S", "8371", "-", "SAL" }, new int[] { 1, 0, 1, 1, 1, 1 });
        int flags = GenerateWordParts | GenerateNumberParts | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        CharArraySet protWords = new CharArraySet(new HashSet<string>(Arrays.AsList("NUTCH")), false);
        /* analyzer that uses whitespace + wdf */
        Analyzer a = new AnonymousAnalyzer1(flags, protWords);
        /* in this case, works as expected. */
        AssertAnalyzesTo(a, "LUCENE / SOLR", new string[] { "LUCENE", "SOLR" }, new int[] { 0, 9 }, new int[] { 6, 13 }, null, new int[] { 1, 2 }, null, false);
        /* only in this case, posInc of 2 ?! */
        AssertAnalyzesTo(a, "LUCENE / solR", new string[] { "LUCENE", "solR", "sol", "R" }, new int[] { 0, 9, 9, 12 }, new int[] { 6, 13, 12, 13 }, null, new int[] { 1, 2, 0, 1 }, null, false);
        AssertAnalyzesTo(a, "LUCENE / NUTCH SOLR", new string[] { "LUCENE", "NUTCH", "SOLR" }, new int[] { 0, 9, 15 }, new int[] { 6, 14, 19 }, null, new int[] { 1, 2, 1 }, null, false);
        /* analyzer that will consume tokens with large position increments */
        Analyzer a2 = new AnonymousAnalyzer2(flags, protWords);
        /* increment of "largegap" is preserved */
        AssertAnalyzesTo(a2, "LUCENE largegap SOLR", new string[] { "LUCENE", "largegap", "SOLR" }, new int[] { 0, 7, 16 }, new int[] { 6, 15, 20 }, null, new int[] { 1, 10, 1 }, null, false);
        /* the "/" had a position increment of 10, where did it go?!?!! */
        AssertAnalyzesTo(a2, "LUCENE / SOLR", new string[] { "LUCENE", "SOLR" }, new int[] { 0, 9 }, new int[] { 6, 13 }, null, new int[] { 1, 11 }, null, false);
        /* in this case, the increment of 10 from the "/" is carried over */
        AssertAnalyzesTo(a2, "LUCENE / solR", new string[] { "LUCENE", "solR", "sol", "R" }, new int[] { 0, 9, 9, 12 }, new int[] { 6, 13, 12, 13 }, null, new int[] { 1, 11, 0, 1 }, null, false);
        AssertAnalyzesTo(a2, "LUCENE / NUTCH SOLR", new string[] { "LUCENE", "NUTCH", "SOLR" }, new int[] { 0, 9, 15 }, new int[] { 6, 14, 19 }, null, new int[] { 1, 11, 1 }, null, false);
        Analyzer a3 = new AnonymousAnalyzer3(flags, protWords);
        AssertAnalyzesTo(a3, "lucene.solr", new string[] { "lucenesolr", "lucene", "solr" }, new int[] { 0, 0, 7 }, new int[] { 11, 6, 11 }, null, new int[] { 1, 0, 1 }, null, false);
        /* the stopword should add a gap here */
        AssertAnalyzesTo(a3, "the lucene.solr", new string[] { "lucenesolr", "lucene", "solr" }, new int[] { 4, 4, 11 }, new int[] { 15, 10, 15 }, null, new int[] { 2, 0, 1 }, null, false);
        IOUtils.Dispose(a, a2, a3, a4);
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            int flags = SplitOnNumerics | GenerateWordParts | PreserveOriginal | GenerateNumberParts | SplitOnCaseChange;
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, flags, CharArraySet.EmptySet));
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, true, DefaultWordDelimTable, flags, protWords));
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
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(new LargePosIncTokenFilter(tokenizer), true, DefaultWordDelimTable, flags, protWords));
        }

        private readonly int flags;
        private readonly CharArraySet protWords;
        public AnonymousAnalyzer2(int flags, CharArraySet protWords)
        {
            this.flags = flags;
            this.protWords = protWords;
        }
    }

    private sealed class AnonymousAnalyzer3 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            StopFilter filter = new StopFilter(tokenizer, EnglishAnalyzer.EnglishStopWordsSet);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(filter, true, DefaultWordDelimTable, flags, protWords));
        }

        private readonly int flags;
        private readonly CharArraySet protWords;
        public AnonymousAnalyzer3(int flags, CharArraySet protWords)
        {
            this.flags = flags;
            this.protWords = protWords;
        }
    }

    public virtual void TestKeywordFilter()
    {
        AssertAnalyzesTo(KeywordTestAnalyzer(GenerateWordParts), "abc-def klm-nop kpop", new string[] { "abc", "def", "klm", "nop", "kpop" });
        AssertAnalyzesTo(KeywordTestAnalyzer(GenerateWordParts | IgnoreKeywords), "abc-def klm-nop kpop", new string[] { "abc", "def", "klm-nop", "kpop" }, new int[] { 0, 0, 8, 16 }, new int[] { 7, 7, 15, 20 }, null, new int[] { 1, 1, 1, 1 }, null, false);
    }

    private Analyzer KeywordTestAnalyzer(int flags)
    {
        return new AnonymousAnalyzer4(flags);
    }

    private sealed class AnonymousKeywordMarkerFilter : KeywordMarkerFilter
    {
        private readonly ICharTermAttribute term;

        public AnonymousKeywordMarkerFilter(TokenStream @in) : base(@in)
        {
            term = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        }

        protected override bool IsKeyword()
        {
            // Marks terms starting with the letter 'k' as keywords
            return term.ToString().CharAt(0) == 'k';
        }
    }

    private sealed class AnonymousAnalyzer4 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            KeywordMarkerFilter kFilter = new AnonymousKeywordMarkerFilter(tokenizer);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(kFilter, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer4(int flags)
        {
            this.flags = flags;
        }
    }

    public virtual void TestOriginalTokenEmittedFirst()
    {
        int flags = PreserveOriginal | GenerateWordParts | GenerateNumberParts | CatenateWords | CatenateNumbers | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        /* analyzer that uses whitespace + wdf */
        Analyzer a = new AnonymousAnalyzer5(flags);
        AssertAnalyzesTo(a, "abc-def abcDEF abc123", new string[] { "abc-def", "abcdef", "abc", "def", "abcDEF", "abcDEF", "abc", "DEF", "abc123", "abc123", "abc", "123" });
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer5 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, true, DefaultWordDelimTable, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer5(int flags)
        {
            this.flags = flags;
        }
    }

    // https://issues.apache.org/jira/browse/LUCENE-9006
    public virtual void TestCatenateAllEmittedBeforeParts()
    {
        // no number parts
        int flags = PreserveOriginal | GenerateWordParts | CatenateAll;
        bool useCharFilter = true;
        bool graphOffsetsAreCorrect = false; // note: could solve via always incrementing wordPos on first word ('8')
        // not using getAnalyzer because we want adjustInternalOffsets=true
        Analyzer a = new AnonymousAnalyzer6(flags);
        // input starts with a number, but we don't generate numbers.
        //   Nonetheless preserve-original and concatenate-all show up first.
        AssertTokenStreamContents(a.GetTokenStream("dummy", "8-other"), new string[] { "8-other", "8other", "other" }, new int[] { 0, 0, 2 }, new int[] { 7, 7, 7 }, new int[] { 1, 0, 0 });
        CheckAnalysisConsistency(Random(), a, useCharFilter, "8-other", graphOffsetsAreCorrect);
        // uses getAnalyzer which uses adjustInternalOffsets=false which works
        Verify("8-other", flags);
        // input ends with a number, but we don't generate numbers
        AssertTokenStreamContents(a.GetTokenStream("dummy", "other-9"), new string[] { "other-9", "other9", "other" }, new int[] { 0, 0, 0 }, new int[] { 7, 7, 5 }, new int[] { 1, 0, 0 });
        CheckAnalysisConsistency(Random(), a, useCharFilter, "other-9", graphOffsetsAreCorrect);
        // uses getAnalyzer which uses adjustInternalOffsets=false which works
        Verify("9-other", flags);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer6 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, true, DefaultWordDelimTable, flags, null));
        }

        private readonly // no number parts
        int flags;
        public AnonymousAnalyzer6(// no number parts
        int flags)
        {
            this.flags = flags;
        }
    }

    /*
     static char[] fuzzDict = {'-', 'H', 'w', '4'};
     public void testFuzz() throws IOException {
     //System.out.println(getGraphStrings(getAnalyzer(GenerateWordParts | CatenateWords), "H-H")); // orig:[H H, HH H] orig; fixed posInc:"[HH H H]"
     //System.out.println(getGraphStrings(getAnalyzer(CatenateWords | CatenateAll), "H-4")); // fixPos:[H H4] final:"[H4 H]"

     StringBuilder input = new StringBuilder("000000"); // fill with arbitrary chars; not too long or too short

     for (int flags = 0; flags < IgnoreKeywords; flags++) { // all interesting bit flags precede IgnoreKeywords
     System.out.println("Flags: " + flags + " " + WordDelimiterGraphFilter.flagsToString(flags));
     final Analyzer analyzer = getAnalyzer(flags);
     fuzzLoop(input, 0, analyzer);
     }
     }

     public void fuzzLoop(StringBuilder input, int inputPrefixLenFuzzed, Analyzer analyzer) throws IOException {
     if (inputPrefixLenFuzzed < input.length()) {
     for (char c : fuzzDict) {
     input.setCharAt(inputPrefixLenFuzzed, c);
     fuzzLoop(input, inputPrefixLenFuzzed + 1, analyzer); // recursive
     }
     return;
     }

     fuzzDoCheck(input.toString(), analyzer);
     }

     private void fuzzDoCheck(String input, Analyzer analyzer) throws IOException {
     try (TokenStream ts1 = analyzer.tokenStream("fieldName", input)) {
     ts1.reset();
     while (ts1.incrementToken()) { // modified WDF sorter compare() contains assertion check
     //do-nothing
     }
     ts1.End;
     } catch (AssertionError e) {
     System.out.println("failed input: " + input);
     throw e;
     }
     }
     */
    /// <summary>
    /// concat numbers + words + all
    /// </summary>
    public virtual void TestLotsOfConcatenating()
    {
        int flags = GenerateWordParts | GenerateNumberParts | CatenateWords | CatenateNumbers | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        /* analyzer that uses whitespace + wdf */
        Analyzer a = new AnonymousAnalyzer7(flags);
        AssertAnalyzesTo(a, "abc-def-123-456", new string[] { "abcdef123456", "abcdef", "abc", "def", "123456", "123", "456" }, new int[] { 0, 0, 0, 4, 8, 8, 12 }, new int[] { 15, 7, 3, 7, 15, 11, 15 }, null, new int[] { 1, 0, 0, 1, 1, 0, 1 }, null, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer7 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, true, DefaultWordDelimTable, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer7(int flags)
        {
            this.flags = flags;
        }
    }

    /// <summary>
    /// concat numbers + words + all + preserve original
    /// </summary>
    public virtual void TestLotsOfConcatenating2()
    {
        int flags = PreserveOriginal | GenerateWordParts | GenerateNumberParts | CatenateWords | CatenateNumbers | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive;
        /* analyzer that uses whitespace + wdf */
        Analyzer a = new AnonymousAnalyzer8(flags);
        AssertAnalyzesTo(a, "abc-def-123-456", new string[] { "abc-def-123-456", "abcdef123456", "abcdef", "abc", "def", "123456", "123", "456" }, new int[] { 0, 0, 0, 0, 0, 0, 0, 0 }, new int[] { 15, 15, 15, 15, 15, 15, 15, 15 }, null, new int[] { 1, 0, 0, 0, 1, 1, 0, 1 }, null, false);
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer8 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, flags, null));
        }

        private readonly int flags;
        public AnonymousAnalyzer8(int flags)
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
                protectedWords = new CharArraySet(new HashSet<string>(Arrays.AsList("a", "b", "cd")), false);
            }
            else
            {
                protectedWords = null;
            }

            Analyzer a = new AnonymousAnalyzer9(flags, protectedWords);
            // TODO: properly support positionLengthAttribute
            CheckRandomData(Random(), a, 100 * RandomMultiplier, 20, false, false);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer9 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, flags, protectedWords));
        }

        private readonly int flags;
        private readonly CharArraySet protectedWords;
        public AnonymousAnalyzer9(int flags, CharArraySet protectedWords)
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
                protectedWords = new CharArraySet(new HashSet<string>(Arrays.AsList("a", "b", "cd")), false);
            }
            else
            {
                protectedWords = null;
            }

            Analyzer a = new AnonymousAnalyzer10(flags, protectedWords);
            // TODO: properly support positionLengthAttribute
            CheckRandomData(Random(), a, 10 * RandomMultiplier, 8192, false, false);
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer10 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            TokenStream wdgf = new WordDelimiterGraphFilter(tokenizer, flags, protectedWords);
            return new TokenStreamComponents(tokenizer, wdgf);
        }

        private readonly int flags;
        private readonly CharArraySet protectedWords;
        public AnonymousAnalyzer10(int flags, CharArraySet protectedWords)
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
                protectedWords = new CharArraySet(new HashSet<string>(Arrays.AsList("a", "b", "cd")), false);
            }
            else
            {
                protectedWords = null;
            }

            Analyzer a = new AnonymousAnalyzer11(flags, protectedWords);
            // depending upon options, this thing may or may not preserve the empty term
            CheckAnalysisConsistency(random, a, random.NextBoolean(), "");
            a.Dispose();
        }
    }

    private sealed class AnonymousAnalyzer11 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, flags, protectedWords));
        }

        private readonly int flags;
        private readonly CharArraySet protectedWords;
        public AnonymousAnalyzer11(int flags, CharArraySet protectedWords)
        {
            this.flags = flags;
            this.protectedWords = protectedWords;
        }
    }

    private Analyzer GetAnalyzer(int flags)
    {
        return GetAnalyzer(flags, null);
    }

    private Analyzer GetAnalyzer(int flags, CharArraySet protectedWords)
    {
        return new AnonymousAnalyzer12(flags, protectedWords);
    }

    private sealed class AnonymousAnalyzer12 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new KeywordTokenizer();
            return new TokenStreamComponents(tokenizer, new WordDelimiterGraphFilter(tokenizer, flags, protectedWords));
        }

        private readonly int flags;
        private readonly CharArraySet protectedWords;
        public AnonymousAnalyzer12(int flags, CharArraySet protectedWords)
        {
            this.flags = flags;
            this.protectedWords = protectedWords;
        }
    }

    private static bool Has(int flags, int flag)
    {
        return (flags & flag) != 0;
    }

    private class WordPart
    {
        internal readonly string part;
        internal readonly int startOffset;
        internal readonly int endOffset;
        internal readonly int type;
        public WordPart(string text, int startOffset, int endOffset)
        {
            this.part = text.SubstringFromTo(startOffset, endOffset);
            this.startOffset = startOffset;
            this.endOffset = endOffset;
            this.type = ToType(part.CharAt(0));
        }

        public override string ToString()
        {
            return "WordPart(" + part + " " + startOffset + "-" + endOffset + ")";
        }
    }

    private static readonly int number = 0;
    private static readonly int Letter = 1;
    private static readonly int Delim = 2;
    private static int ToType(char ch)
    {
        if (Character.IsDigit(ch))
        {
            // numbers
            return number;
        }
        else if (Character.IsLetter(ch))
        {
            // letters
            return Letter;
        }
        else
        {
            // delimiter
            return Delim;
        }
    }

    /// <summary>
    /// Does (hopefully) the same thing as WordDelimiterGraphFilter, according to the flags, but more
    /// slowly, returning all string paths combinations.
    /// </summary>
    private HashSet<string> SlowWDF(string text, int flags)
    {
        // first make word parts:
        IList<WordPart> wordParts = new List<WordPart>();
        int lastCH = -1;
        int wordPartStart = 0;
        bool inToken = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text.CharAt(i);
            if (ToType(ch) == Delim)
            {
                // delimiter
                if (inToken)
                {
                    // end current token
                    wordParts.Add(new WordPart(text, wordPartStart, i));
                    inToken = false;
                }

                // strip english possessive at the end of this token?:
                if (Has(flags, StemEnglishPossessive) && ch == '\'' && i > 0 && i < text.Length - 1 && (text.CharAt(i + 1) == 's' || text.CharAt(i + 1) == 'S') && ToType(text.CharAt(i - 1)) == Letter && (i + 2 == text.Length || ToType(text.CharAt(i + 2)) == Delim))
                {
                    i += 2;
                }
            }
            else if (inToken == false)
            {
                // start new token
                inToken = true;
                wordPartStart = i;
            }
            else
            {
                bool newToken = false;
                if (Character.IsLetter(lastCH))
                {
                    if (Character.IsLetter(ch))
                    {
                        if (Has(flags, SplitOnCaseChange) && Character.IsLower(lastCH) && char.IsLower(ch) == false)
                        {
                            // start new token on lower -> UPPER case change (but not vice versa!)
                            newToken = true;
                        }
                    }
                    else if (Has(flags, SplitOnNumerics) && Character.IsDigit(ch))
                    {
                        // start new token on letter -> number change
                        newToken = true;
                    }
                }
                else
                {
                    if (Asserts.Enabled && !Character.IsDigit(lastCH))
                        throw new InvalidOperationException("Character.IsDigit(lastCH)");
                    if (Character.IsLetter(ch) && Has(flags, SplitOnNumerics))
                    {
                        // start new token on number -> letter change
                        newToken = true;
                    }
                }

                if (newToken)
                {
                    wordParts.Add(new WordPart(text, wordPartStart, i));
                    wordPartStart = i;
                }
            }

            lastCH = ch;
        }

        if (inToken)
        {
            // add last token
            wordParts.Add(new WordPart(text, wordPartStart, text.Length));
        }

        HashSet<string> paths = new HashSet<string>();
        if (wordParts.IsEmpty() == false)
        {
            Enumerate(flags, 0, text, wordParts, paths, new StringBuilder());
        }

        if (Has(flags, PreserveOriginal))
        {
            paths.Add(text);
        }

        if (Has(flags, CatenateAll) && wordParts.IsEmpty() == false)
        {
            StringBuilder b = new StringBuilder();
            foreach (WordPart wordPart in wordParts)
            {
                b.Append(wordPart.part);
            }

            paths.Add(b.ToString());
        }

        return paths;
    }

    private void Add(StringBuilder path, string part)
    {
        if (path.Length != 0)
        {
            path.Append(' ');
        }

        path.Append(part);
    }

    private void Add(StringBuilder path, IList<WordPart> wordParts, int from, int to)
    {
        if (path.Length != 0)
        {
            path.Append(' ');
        }

        // no spaces:
        for (int i = from; i < to; i++)
        {
            path.Append(wordParts[i].part);
        }
    }

    private void AddWithSpaces(StringBuilder path, IList<WordPart> wordParts, int from, int to)
    {
        for (int i = from; i < to; i++)
        {
            Add(path, wordParts[i].part);
        }
    }

    /// <summary>
    /// Finds the end (exclusive) of the series of part with the same type
    /// </summary>
    private int EndOfRun(IList<WordPart> wordParts, int start)
    {
        int upto = start + 1;
        while (upto < wordParts.Count && wordParts[upto].type == wordParts[start].type)
        {
            upto++;
        }

        return upto;
    }

    /// <summary>
    /// Recursively enumerates all paths through the word parts
    /// </summary>
    private void Enumerate(int flags, int upto, string text, IList<WordPart> wordParts, HashSet<string> paths, StringBuilder path)
    {
        if (upto == wordParts.Count)
        {
            if (path.Length > 0)
            {
                paths.Add(path.ToString());
            }
        }
        else
        {
            int savLength = path.Length;
            int end = EndOfRun(wordParts, upto);
            if (wordParts[upto].type == number)
            {
                // always output single word, optionally surrounded by delims:
                if (Has(flags, GenerateNumberParts) || wordParts.Count == 1)
                {
                    AddWithSpaces(path, wordParts, upto, end);
                    if (Has(flags, CatenateNumbers))
                    {
                        // recurse first with the parts
                        Enumerate(flags, end, text, wordParts, paths, path);
                        path.SetLength(savLength);
                        // .. and second with the concat
                        Add(path, wordParts, upto, end);
                    }
                }
                else if (Has(flags, CatenateNumbers))
                {
                    Add(path, wordParts, upto, end);
                }

                Enumerate(flags, end, text, wordParts, paths, path);
                path.SetLength(savLength);
            }
            else
            {
                if (Asserts.Enabled && !(wordParts[upto].type == Letter))
                    throw new InvalidOperationException("wordParts[upto].type==LETTER");
                // always output single word, optionally surrounded by delims:
                if (Has(flags, GenerateWordParts) || wordParts.Count == 1)
                {
                    AddWithSpaces(path, wordParts, upto, end);
                    if (Has(flags, CatenateWords))
                    {
                        // recurse first with the parts
                        Enumerate(flags, end, text, wordParts, paths, path);
                        path.SetLength(savLength);
                        // .. and second with the concat
                        Add(path, wordParts, upto, end);
                    }
                }
                else if (Has(flags, CatenateWords))
                {
                    Add(path, wordParts, upto, end);
                }

                Enumerate(flags, end, text, wordParts, paths, path);
                path.SetLength(savLength);
            }
        }
    }

    public virtual void TestBasicGraphSplits()
    {
        AssertGraphStrings(GetAnalyzer(0), "PowerShotPlus", "PowerShotPlus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts), "PowerShotPlus", "PowerShotPlus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange), "PowerShotPlus", "Power Shot Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange | PreserveOriginal), "PowerShotPlus", "PowerShotPlus", "Power Shot Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts), "Power-Shot-Plus", "Power Shot Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange), "Power-Shot-Plus", "Power Shot Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange | PreserveOriginal), "Power-Shot-Plus", "Power-Shot-Plus", "Power Shot Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange), "PowerShotPlus", "Power Shot Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange), "PowerShot1000Plus", "Power Shot1000Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange), "Power-Shot-Plus", "Power Shot Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange | CatenateWords), "PowerShotPlus", "Power Shot Plus", "PowerShotPlus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange | CatenateWords), "PowerShot1000Plus", "Power Shot1000Plus", "PowerShot1000Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | GenerateNumberParts | SplitOnCaseChange | CatenateWords | CatenateNumbers), "Power-Shot-1000-17-Plus", "Power Shot 1000 17 Plus", "Power Shot 100017 Plus", "PowerShot 1000 17 Plus", "PowerShot 100017 Plus");
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | GenerateNumberParts | SplitOnCaseChange | CatenateWords | CatenateNumbers | PreserveOriginal), "Power-Shot-1000-17-Plus", "Power-Shot-1000-17-Plus", "Power Shot 1000 17 Plus", "Power Shot 100017 Plus", "PowerShot 1000 17 Plus", "PowerShot 100017 Plus");
    }

    private string RandomWDFText()
    {
        StringBuilder b = new StringBuilder();
        Random random = Random();
        int length = TestUtil.NextInt(random, 1, 20);
        for (int i = 0; i < length; i++)
        {
            int surpriseMe = random.NextInt(37);
            int lower = -1;
            int upper = -1;
            if (surpriseMe < 10)
            {
                // lowercase letter
                lower = 'a';
                upper = 'z';
            }
            else if (surpriseMe < 20)
            {
                // uppercase letter
                lower = 'A';
                upper = 'Z';
            }
            else if (surpriseMe < 30)
            {
                // digit
                lower = '0';
                upper = '9';
            }
            else if (surpriseMe < 35)
            {
                // punct
                lower = '-';
                upper = '-';
            }
            else
            {
                b.Append("'s");
            }

            if (lower != -1)
            {
                b.Append((char)TestUtil.NextInt(random, lower, upper));
            }
        }

        return b.ToString();
    }

    public virtual void TestInvalidFlag()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new WordDelimiterGraphFilter(new CannedTokenStream(), 1 << 31, null);
        });
    }

    public virtual void TestRandomPaths()
    {
        int iters = AtLeast(1);
        for (int iter = 0; iter < iters; iter++)
        {
            string text = RandomWDFText();
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: text=" + text + " len=" + text.Length);
            }

            int flags = 0;
            if (Random().NextBoolean())
            {
                flags |= GenerateWordParts;
            }

            if (Random().NextBoolean())
            {
                flags |= GenerateNumberParts;
            }

            if (Random().NextBoolean())
            {
                flags |= CatenateWords;
            }

            if (Random().NextBoolean())
            {
                flags |= CatenateNumbers;
            }

            if (Random().NextBoolean())
            {
                flags |= CatenateAll;
            }

            if (Random().NextBoolean())
            {
                flags |= PreserveOriginal;
            }

            if (Random().NextBoolean())
            {
                flags |= SplitOnCaseChange;
            }

            if (Random().NextBoolean())
            {
                flags |= SplitOnNumerics;
            }

            if (Random().NextBoolean())
            {
                flags |= StemEnglishPossessive;
            }

            Verify(text, flags);
        }
    }

    /// <summary>
    /// Runs normal and slow WDGF and compares results
    /// </summary>
    private void Verify(string text, int flags)
    {
        HashSet<string> expected = SlowWDF(text, flags);
        if (Verbose)
        {
            foreach (string path in expected)
            {
                JavaSystem.Out.Println("  " + path);
            }
        }

        HashSet<string> actual = GetGraphStrings(GetAnalyzer(flags), text);
        if (actual.SetEquals(expected) == false)
        {
            StringBuilder b = new StringBuilder();
            b.Append("\n\nFAIL: text=");
            b.Append(text);
            b.Append(" flags=");
            b.Append(WordDelimiterGraphFilter.FlagsToString(flags));
            b.Append('\n');
            b.Append("  expected paths:\n");
            foreach (string s in expected)
            {
                b.Append("    ");
                b.Append(s);
                if (actual.Contains(s) == false)
                {
                    b.Append(" [missing!]");
                }

                b.Append('\n');
            }

            b.Append("  actual paths:\n");
            foreach (string s in actual)
            {
                b.Append("    ");
                b.Append(s);
                if (expected.Contains(s) == false)
                {
                    b.Append(" [unexpected!]");
                }

                b.Append('\n');
            }

            Fail(b.ToString());
        }

        bool useCharFilter = true;
        CheckAnalysisConsistency(Random(), GetAnalyzer(flags), useCharFilter, text);
    }

    public virtual void TestOnlyNumbers()
    {
        // no token should be produced
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | SplitOnCaseChange | SplitOnNumerics), "7-586");
    }

    public virtual void TestNoCatenate()
    {
        // no token should be produced
        AssertGraphStrings(GetAnalyzer(GenerateWordParts | GenerateNumberParts | SplitOnCaseChange | SplitOnNumerics), "a-b-c-9-d", "a b c 9 d");
    }

    public virtual void TestCuriousCase1()
    {
        Verify("u-0L-4836-ip4Gw--13--q7--L07E1", CatenateWords | CatenateAll | SplitOnCaseChange | SplitOnNumerics | StemEnglishPossessive);
    }

    public virtual void TestCuriousCase2()
    {
        Verify("u-l-p", CatenateAll);
    }

    public virtual void TestOriginalPosLength()
    {
        Verify("Foo-Bar-Baz", CatenateWords | SplitOnCaseChange | PreserveOriginal);
    }

    public virtual void TestCuriousCase3()
    {
        Verify("cQzk4-GL0izl0mKM-J8--4m-'s", GenerateNumberParts | CatenateNumbers | SplitOnCaseChange | SplitOnNumerics);
    }

    public virtual void TestEmptyString()
    {
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(new CannedTokenStream(new Token("", 0, 0)), GenerateWordParts | CatenateAll | PreserveOriginal, null);
        wdf.Reset();
        AssertTrue(wdf.IncrementToken());
        AssertFalse(wdf.IncrementToken());
        wdf.End();
        wdf.Dispose();
    }

    public virtual void TestProtectedWords()
    {
        TokenStream tokens = new CannedTokenStream(new Token("foo17-bar", 0, 9), new Token("foo-bar", 0, 7));
        CharArraySet protectedWords = new CharArraySet(new HashSet<string>(Arrays.AsList("foo17-BAR")), true);
        WordDelimiterGraphFilter wdf = new WordDelimiterGraphFilter(tokens, GenerateWordParts | PreserveOriginal | CatenateAll, protectedWords);
        AssertGraphStrings(wdf, "foo17-bar foo bar", "foo17-bar foo-bar", "foo17-bar foobar");
    }
}
