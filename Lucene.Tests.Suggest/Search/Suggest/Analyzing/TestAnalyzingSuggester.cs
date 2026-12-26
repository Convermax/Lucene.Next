using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using BinaryToken = Lucene.Tests.Analysis.CannedBinaryTokenStream.BinaryToken;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest.Analyzing;

public class TestAnalyzingSuggester : LuceneTestCase
{
    /// <summary>
    /// this is basically the WFST test ported to KeywordAnalyzer. so it acts the same
    /// </summary>
    public virtual void TestKeyword()
    {
        IEnumerable<Input> keys = Shuffle(new Input("foo", 50), new Input("bar", 10), new Input("barbar", 10), new Input("barbar", 12), new Input("barbara", 6), new Input("bar", 5), new Input("barbara", 1));

        Directory tempDir = GetDirectory();

        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", analyzer);
        suggester.Build(new InputArrayIterator(keys));

        // top N of 2, but only foo is available
        IList<LookupResult> results = suggester.DoLookup("f", false, 2);
        AssertEquals(1, results.Count);
        AssertEquals("foo", results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // top N of 1 for 'bar': we return this even though
        // barbar is higher because exactFirst is enabled:
        results = suggester.DoLookup("bar", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals("bar", results[0].Key.ToString());
        AssertEquals(10, results[0].Value);

        // top N Of 2 for 'b'
        results = suggester.DoLookup("b", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);
        AssertEquals("bar", results[1].Key.ToString());
        AssertEquals(10, results[1].Value);

        // top N of 3 for 'ba'
        results = suggester.DoLookup("ba", false, 3);
        AssertEquals(3, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);
        AssertEquals("bar", results[1].Key.ToString());
        AssertEquals(10, results[1].Value);
        AssertEquals("barbara", results[2].Key.ToString());
        AssertEquals(6, results[2].Value);

        IOUtils.Dispose(analyzer, tempDir);
    }

    public virtual void TestKeywordWithPayloads()
    {
        IEnumerable<Input> keys = Shuffle(new Input("foo", 50, new BytesRef("hello")), new Input("bar", 10, new BytesRef("goodbye")), new Input("barbar", 12, new BytesRef("thank you")), new Input("bar", 9, new BytesRef("should be deduplicated")), new Input("bar", 8, new BytesRef("should also be deduplicated")), new Input("barbara", 6, new BytesRef("for all the fish")));

        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", analyzer);
        suggester.Build(new InputArrayIterator(keys));
        for (int i = 0; i < 2; i++)
        {
            // top N of 2, but only foo is available
            IList<LookupResult> results = suggester.DoLookup("f", false, 2);
            AssertEquals(1, results.Count);
            AssertEquals("foo", results[0].Key.ToString());
            AssertEquals(50, results[0].Value);
            AssertEquals(new BytesRef("hello"), results[0].Payload);

            // top N of 1 for 'bar': we return this even though
            // barbar is higher because exactFirst is enabled:
            results = suggester.DoLookup("bar", false, 1);
            AssertEquals(1, results.Count);
            AssertEquals("bar", results[0].Key.ToString());
            AssertEquals(10, results[0].Value);
            AssertEquals(new BytesRef("goodbye"), results[0].Payload);

            // top N Of 2 for 'b'
            results = suggester.DoLookup("b", false, 2);
            AssertEquals(2, results.Count);
            AssertEquals("barbar", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
            AssertEquals(new BytesRef("thank you"), results[0].Payload);
            AssertEquals("bar", results[1].Key.ToString());
            AssertEquals(10, results[1].Value);
            AssertEquals(new BytesRef("goodbye"), results[1].Payload);

            // top N of 3 for 'ba'
            results = suggester.DoLookup("ba", false, 3);
            AssertEquals(3, results.Count);
            AssertEquals("barbar", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
            AssertEquals(new BytesRef("thank you"), results[0].Payload);
            AssertEquals("bar", results[1].Key.ToString());
            AssertEquals(10, results[1].Value);
            AssertEquals(new BytesRef("goodbye"), results[1].Payload);
            AssertEquals("barbara", results[2].Key.ToString());
            AssertEquals(6, results[2].Value);
            AssertEquals(new BytesRef("for all the fish"), results[2].Payload);
        }

        IOUtils.Dispose(analyzer, tempDir);
    }

    public virtual void TestLookupsDuringReBuild()
    {
        Directory tempDir = GetDirectory();
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", analyzer);
        SuggestRebuildTestUtil.TestLookupsDuringReBuild(suggester, Arrays.AsList(new Input("foo", 50), new Input("bar", 10), new Input("barbar", 12)), s =>
        {
            AssertEquals(3, s.Count);
            // top 3, but only 2 found
            IList<LookupResult> results = s.DoLookup("ba", false, 3);
            AssertEquals(2, results.Count);
            AssertEquals("barbar", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
            AssertEquals("bar", results[1].Key.ToString());
            AssertEquals(10, results[1].Value);
        }, Arrays.AsList(new Input("barbara", 6)), s =>
        {
            AssertEquals(4, s.Count);
            // top 3
            IList<LookupResult> results = s.DoLookup("ba", false, 3);
            AssertEquals(3, results.Count);
            AssertEquals("barbar", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
            AssertEquals("bar", results[1].Key.ToString());
            AssertEquals(10, results[1].Value);
            AssertEquals("barbara", results[2].Key.ToString());
            AssertEquals(6, results[2].Value);
        });

        IOUtils.Dispose(analyzer, tempDir);
    }

    public virtual void TestRandomRealisticKeys()
    {
        LineFileDocs lineFile = new LineFileDocs(Random());
        Dictionary<string, long> mapping = new Dictionary<string, long>();
        IList<Input> keys = new List<Input>();

        int howMany = AtLeast(100); // this might bring up duplicates
        for (int i = 0; i < howMany; i++)
        {
            Document nextDoc = lineFile.NextDoc();
            string title = nextDoc.GetField("title").StringValue;
            int randomWeight = Random().NextInt(100);
            int maxLen = Math.Min(title.Length, 500);
            string prefix = title.SubstringFromTo(0, maxLen);
            keys.Add(new Input(prefix, randomWeight));
            if (!mapping.ContainsKey(prefix) || mapping[prefix] < randomWeight)
            {
                mapping.Put(prefix, randomWeight);
            }
        }

        Analyzer indexAnalyzer = new MockAnalyzer(Random());
        Analyzer queryAnalyzer = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();

        AnalyzingSuggester analyzingSuggester = new AnalyzingSuggester(tempDir, "suggest", indexAnalyzer, queryAnalyzer, AnalyzingSuggester.ExactFirst | AnalyzingSuggester.PreserveSep, 256, -1, Random().NextBoolean());
        bool doPayloads = Random().NextBoolean();
        if (doPayloads)
        {
            IList<Input> keysAndPayloads = new List<Input>();
            foreach (Input termFreq in keys)
            {
                keysAndPayloads.Add(new Input(termFreq.term, termFreq.v, new BytesRef(JavaText.Format(termFreq.v))));
            }

            analyzingSuggester.Build(new InputArrayIterator(keysAndPayloads));
        }
        else
        {
            analyzingSuggester.Build(new InputArrayIterator(keys));
        }

        foreach (Input termFreq in keys)
        {
            IList<LookupResult> lookup = analyzingSuggester.DoLookup(termFreq.term.Utf8ToString(), false, keys.Count);
            foreach (LookupResult lookupResult in lookup)
            {
                AssertEquals(mapping[lookupResult.Key], (object)(lookupResult.Value));
                if (doPayloads)
                {
                    AssertEquals(lookupResult.Payload.Utf8ToString(), JavaText.Format(lookupResult.Value));
                }
                else
                {
                    AssertNull(lookupResult.Payload);
                }
            }
        }

        IOUtils.Dispose(lineFile, indexAnalyzer, queryAnalyzer, tempDir);
    }

    // TODO: more tests
    /// <summary>
    /// basic "standardanalyzer" test with stopword removal
    /// </summary>
    public virtual void TestStandard()
    {
        string input = "the ghost of christmas past the"; // trailing stopword there just to perturb possible bugs
        Input[] keys = new Input[] { new Input(input, 50) };

        Directory tempDir = GetDirectory();
        Analyzer standard = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", standard, standard, AnalyzingSuggester.ExactFirst | AnalyzingSuggester.PreserveSep, 256, -1, false);

        suggester.Build(new InputArrayIterator(keys));
        IList<LookupResult> results;

        // round-trip
        results = suggester.DoLookup(input, false, 1);
        AssertEquals(1, results.Count);
        AssertEquals(input, results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // prefix of input stopping part way through christmas
        results = suggester.DoLookup("the ghost of chris", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals(input, results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // omit the 'the' since it's a stopword, it's suggested anyway
        results = suggester.DoLookup("ghost of chris", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals(input, results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // omit the 'the' and 'of' since they are stopwords, it's suggested anyway
        results = suggester.DoLookup("ghost chris", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals(input, results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // trailing stopword "the"
        results = suggester.DoLookup("ghost christmas past the", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals(input, results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        IOUtils.Dispose(standard, tempDir);
    }

    public virtual void TestEmpty()
    {
        Analyzer standard = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", standard);
        suggester.Build(new InputArrayIterator(new Input[0]));

        IList<LookupResult> result = suggester.DoLookup("a", false, 20);
        AssertTrue(result.IsEmpty());
        IOUtils.Dispose(standard, tempDir);
    }

    public virtual void TestNoSeps()
    {
        Input[] keys = new Input[] { new Input("ab cd", 0), new Input("abcd", 1) };

        int options = 0;

        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, options, 256, -1, true);
        suggester.Build(new InputArrayIterator(keys));
        // TODO: would be nice if "ab " would allow the test to
        // pass, and more generally if the analyzer can know
        // that the user's current query has ended at a word,
        // but, analyzers don't produce SEP tokens!
        IList<LookupResult> r = suggester.DoLookup("ab c", false, 2);
        AssertEquals(2, r.Count);

        // With no PRESERVE_SEPS specified, "ab c" should also
        // complete to "abcd", which has higher weight so should
        // appear first:
        AssertEquals("abcd", r[0].Key.ToString());
        IOUtils.Dispose(a, tempDir);
    }

    internal sealed class MultiCannedTokenizer : Tokenizer
    {
        internal int counter = -1;
        internal readonly TokenStream[] tokenStreams;

        internal MultiCannedTokenizer(params TokenStream[] tokenStreams) : base(tokenStreams[0].AttributeFactory)
        {
            this.tokenStreams = tokenStreams;
        }

        public override bool IncrementToken()
        {
            if (tokenStreams[counter].IncrementToken() == false)
            {
                return false;
            }

            this.RestoreState(tokenStreams[counter].CaptureState());
            return true;
        }

        public override void Reset()
        {
            tokenStreams[counter].Reset();
        }
    }

    internal sealed class MultiCannedAnalyzer : Analyzer
    {
        internal readonly MultiCannedTokenizer tokenizer;

        internal MultiCannedAnalyzer(params TokenStream[] tokenStreams) : this(false, tokenStreams)
        {
        }

        internal MultiCannedAnalyzer(bool addBytesAtt, params TokenStream[] tokenStreams)
        {
            this.tokenizer = new MultiCannedTokenizer(tokenStreams);
            if (addBytesAtt)
            {
                this.tokenizer.AddAttribute<IBytesTermAttribute>();
            }
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            tokenizer.counter = 0;
            return new TokenStreamComponents(tokenizer);
        }

        protected override TextReader InitReader(string fieldName, TextReader reader)
        {
            tokenizer.counter++;
            if (tokenizer.counter >= tokenizer.tokenStreams.Length)
            {
                tokenizer.counter = tokenizer.tokenStreams.Length - 1;
            }

            return base.InitReader(fieldName, reader);
        }
    }

    public virtual void TestGraphDups()
    {
        Analyzer analyzer = new MultiCannedAnalyzer(new CannedTokenStream(Token("wifi", 1, 1), Token("hotspot", 0, 2), Token("network", 1, 1), Token("is", 1, 1), Token("slow", 1, 1)), new CannedTokenStream(Token("wi", 1, 1), Token("hotspot", 0, 3), Token("fi", 1, 1), Token("network", 1, 1), Token("is", 1, 1), Token("fast", 1, 1)), new CannedTokenStream(Token("wifi", 1, 1), Token("hotspot", 0, 2), Token("network", 1, 1)));

        Input[] keys = new Input[] { new Input("wifi network is slow", 50), new Input("wi fi network is fast", 10) };
        // AnalyzingSuggester suggester = new AnalyzingSuggester(analyzer,
        // AnalyzingSuggester.EXACT_FIRST, 256, -1);
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", analyzer);
        suggester.Build(new InputArrayIterator(keys));
        IList<LookupResult> results = suggester.DoLookup("wifi network", false, 10);
        if (Verbose)
        {
            JavaSystem.Out.Println("Results: " + JavaText.Format(results));
        }

        AssertEquals(2, results.Count);
        AssertEquals("wifi network is slow", results[0].Key);
        AssertEquals(50, results[0].Value);
        AssertEquals("wi fi network is fast", results[1].Key);
        AssertEquals(10, results[1].Value);
        IOUtils.Dispose(analyzer, tempDir);
    }

    public virtual void TestInputPathRequired()
    {
        //  SynonymMap.Builder b = new SynonymMap.Builder(false);
        //  b.add(new CharsRef("ab"), new CharsRef("ba"), true);
        //  final SynonymMap map = b.build();

        //  The Analyzer below mimics the functionality of the SynonymAnalyzer
        //  using the above map, so that the suggest module does not need a dependency on the
        //  synonym module
        Analyzer analyzer = new MultiCannedAnalyzer(new CannedTokenStream(Token("ab", 1, 1), Token("ba", 0, 1), Token("xc", 1, 1)), new CannedTokenStream(Token("ba", 1, 1), Token("xd", 1, 1)), new CannedTokenStream(Token("ab", 1, 1), Token("ba", 0, 1), Token("x", 1, 1)));

        Input[] keys = new Input[] { new Input("ab xc", 50), new Input("ba xd", 50) };
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", analyzer);
        suggester.Build(new InputArrayIterator(keys));
        IList<LookupResult> results = suggester.DoLookup("ab x", false, 1);
        AssertEquals(1, results.Count);
        IOUtils.Dispose(analyzer, tempDir);
    }

    private static Token Token(string term, int posInc, int posLength)
    {
        Token t = new Token(term, 0, 0);
        t.PositionIncrement = posInc;
        t.PositionLength = posLength;
        return t;
    }

    private static BinaryToken Token(BytesRef term)
    {
        return new BinaryToken(term);
    }

    /*
    private void printTokens(final Analyzer analyzer, String input) throws IOException {
    System.out.println("Tokens for " + input);
    TokenStream ts = analyzer.tokenStream("", new StringReader(input));
    ts.reset();
    final TermToBytesRefAttribute termBytesAtt = ts.addAttribute(TermToBytesRefAttribute.class);
    final PositionIncrementAttribute posIncAtt = ts.addAttribute(PositionIncrementAttribute.class);
    final PositionLengthAttribute posLengthAtt = ts.addAttribute(PositionLengthAttribute.class);

    while(ts.incrementToken()) {
    termBytesAtt.fillBytesRef();
    System.out.println(String.format("%s,%s,%s", termBytesAtt.getBytesRef().utf8ToString(), posIncAtt.getPositionIncrement(), posLengthAtt.getPositionLength()));
    }
    ts.end();
    ts.close();
    }
    */

    private Analyzer GetUnusualAnalyzer() => new MultiCannedAnalyzer(new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1), Token("b", 1, 1)), new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1)));

    public virtual void TestExactFirst()
    {
        Analyzer a = GetUnusualAnalyzer();
        int options = AnalyzingSuggester.ExactFirst | AnalyzingSuggester.PreserveSep;
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, options, 256, -1, true);
        suggester.Build(new InputArrayIterator(new Input[] { new Input("x y", 1), new Input("x y z", 3), new Input("x", 2), new Input("z z z", 20) }));

        // System.out.println("ALL: " + suggester.lookup("x y", false, 6));
        for (int topN = 1; topN < 6; topN++)
        {
            IList<LookupResult> results = suggester.DoLookup("x y", false, topN);
            // System.out.println("topN=" + topN + " " + results);
            AssertEquals(Math.Min(topN, 4), results.Count);

            AssertEquals("x y", results[0].Key);
            AssertEquals(1, results[0].Value);

            if (topN > 1)
            {
                AssertEquals("z z z", results[1].Key);
                AssertEquals(20, results[1].Value);

                if (topN > 2)
                {
                    AssertEquals("x y z", results[2].Key);
                    AssertEquals(3, results[2].Value);

                    if (topN > 3)
                    {
                        AssertEquals("x", results[3].Key);
                        AssertEquals(2, results[3].Value);
                    }
                }
            }
        }

        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestNonExactFirst()
    {
        Analyzer a = GetUnusualAnalyzer();
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, AnalyzingSuggester.PreserveSep, 256, -1, true);

        suggester.Build(new InputArrayIterator(new Input[] { new Input("x y", 1), new Input("x y z", 3), new Input("x", 2), new Input("z z z", 20) }));

        for (int topN = 1; topN < 6; topN++)
        {
            IList<LookupResult> results = suggester.DoLookup("p", false, topN);

            AssertEquals(Math.Min(topN, 4), results.Count);

            AssertEquals("z z z", results[0].Key);
            AssertEquals(20, results[0].Value);

            if (topN > 1)
            {
                AssertEquals("x y z", results[1].Key);
                AssertEquals(3, results[1].Value);

                if (topN > 2)
                {
                    AssertEquals("x", results[2].Key);
                    AssertEquals(2, results[2].Value);

                    if (topN > 3)
                    {
                        AssertEquals("x y", results[3].Key);
                        AssertEquals(1, results[3].Value);
                    }
                }
            }
        }

        IOUtils.Dispose(a, tempDir);
    }

    // Holds surface form separately:
    private record TermFreq2(string SurfaceForm, string AnalyzedForm, long Weight, BytesRef Payload) : IComparable<TermFreq2>
    {
        public virtual int CompareTo(TermFreq2 other)
        {
            int cmp = string.CompareOrdinal(AnalyzedForm, other.AnalyzedForm);
            if (cmp != 0)
            {
                return cmp;
            }
            else if (Weight > other.Weight)
            {
                return -1;
            }
            else if (Weight < other.Weight)
            {
                return 1;
            }
            else
            {
                if (Asserts.Enabled && !false)
                    throw new InvalidOperationException("false");
                return 0;
            }
        }

        public override string ToString()
        {
            return SurfaceForm + "/" + Weight;
        }
    }

    internal static bool IsStopChar(char ch, int numStopChars)
    {
        // System.out.println("IS? " + ch + ": " + (ch - 'a') + ": " + ((ch - 'a') < numStopChars));
        return (ch - 'a') < numStopChars;
    }

    // Like StopFilter:
    private class TokenEater : TokenFilter
    {
        private readonly IPositionIncrementAttribute posIncrAtt;
        private readonly ICharTermAttribute termAtt;
        private readonly int numStopChars;
        private readonly bool preserveHoles;
        private bool first;

        public TokenEater(bool preserveHoles, TokenStream @in, int numStopChars) : base(@in)
        {
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>();
            termAtt = AddAttribute<ICharTermAttribute>();
            this.preserveHoles = preserveHoles;
            this.numStopChars = numStopChars;
        }

        public override void Reset()
        {
            base.Reset();
            first = true;
        }

        public sealed override bool IncrementToken()
        {
            int skippedPositions = 0;
            while (input.IncrementToken())
            {
                if (termAtt.Length != 1 || !IsStopChar(termAtt.CharAt(0), numStopChars))
                {
                    int posInc = posIncrAtt.PositionIncrement + skippedPositions;
                    if (first)
                    {
                        if (posInc == 0)
                        {
                            // first token having posinc=0 is illegal.
                            posInc = 1;
                        }

                        first = false;
                    }

                    posIncrAtt.PositionIncrement = posInc;
                    // System.out.println("RETURN term=" + termAtt + " numStopChars=" + numStopChars);
                    return true;
                }

                if (preserveHoles)
                {
                    skippedPositions += posIncrAtt.PositionIncrement;
                }
            }

            return false;
        }
    }

    private class MockTokenEatingAnalyzer : Analyzer
    {
        private readonly int numStopChars;
        private readonly bool preserveHoles;

        public MockTokenEatingAnalyzer(int numStopChars, bool preserveHoles)
        {
            this.preserveHoles = preserveHoles;
            this.numStopChars = numStopChars;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockUTF16TermAttributeImpl.Utf16TermAttributeFactory, MockTokenizer.Whitespace, false, MockTokenizer.DefaultMaxTokenLength);
            tokenizer.SetEnableChecks(true);
            TokenStream next;
            if (numStopChars != 0)
            {
                next = new TokenEater(preserveHoles, tokenizer, numStopChars);
            }
            else
            {
                next = tokenizer;
            }

            return new TokenStreamComponents(tokenizer, next);
        }
    }

    private static readonly char Sep = '\u001F';

    public virtual void TestRandom()
    {
        int numQueries = AtLeast(200);
        IList<TermFreq2> slowCompleter = new List<TermFreq2>();
        TreeSet<string> allPrefixes = new TreeSet<string>();
        HashSet<string> seen = new HashSet<string>();

        bool doPayloads = Random().NextBoolean();

        Input[] keys = null;
        Input[] payloadKeys = null;
        if (doPayloads)
        {
            payloadKeys = new Input[numQueries];
        }
        else
        {
            keys = new Input[numQueries];
        }

        bool preserveSep = Random().NextBoolean();
        int numStopChars = Random().NextInt(10);
        bool preserveHoles = Random().NextBoolean();

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: " + numQueries + " words; preserveSep=" + JavaText.Format(preserveSep) + " numStopChars=" + numStopChars + " preserveHoles=" + JavaText.Format(preserveHoles));
        }

        for (int i = 0; i < numQueries; i++)
        {
            int numTokens = TestUtil.NextInt(Random(), 1, 4);
            string key;
            string analyzedKey;
            while (true)
            {
                key = "";
                analyzedKey = "";
                bool lastRemoved = false;
                for (int token = 0; token < numTokens; token++)
                {
                    string s;
                    while (true)
                    {
                        // TODO: would be nice to fix this slowCompletor/comparator to
                        // use full range, but we might lose some coverage too...
                        s = TestUtil.RandomSimpleString(Random());
                        if (s.Length > 0)
                        {
                            if (token > 0)
                            {
                                key += " ";
                            }

                            if (preserveSep && analyzedKey.Length > 0 && analyzedKey.CharAt(analyzedKey.Length - 1) != Sep)
                            {
                                analyzedKey += Sep;
                            }

                            key += s;
                            if (s.Length == 1 && IsStopChar(s.CharAt(0), numStopChars))
                            {
                                lastRemoved = true;
                                if (preserveSep && preserveHoles)
                                {
                                    analyzedKey += Sep;
                                }
                            }
                            else
                            {
                                lastRemoved = false;
                                analyzedKey += s;
                            }

                            break;
                        }
                    }
                }

                analyzedKey = analyzedKey.ReplaceAll("(^|" + Sep + ")" + Sep + "$", "");

                if (preserveSep && lastRemoved)
                {
                    analyzedKey += Sep;
                }

                // Don't add same surface form more than once:
                if (!seen.Contains(key))
                {
                    seen.Add(key);
                    break;
                }
            }

            for (int j = 1; j < key.Length; j++)
            {
                allPrefixes.Add(key.SubstringFromTo(0, j));
            }
            // we can probably do Integer.MAX_VALUE here, but why worry.
            int weight = Random().NextInt(1 << 24);
            BytesRef payload;
            if (doPayloads)
            {
                byte[] bytes = new byte[Random().NextInt(10)];
                Random().NextBytes(bytes);
                payload = new BytesRef(bytes);
                payloadKeys[i] = new Input(key, weight, payload);
            }
            else
            {
                keys[i] = new Input(key, weight);
                payload = null;
            }

            slowCompleter.Add(new TermFreq2(key, analyzedKey, weight, payload));
        }

        if (Verbose)
        {
            // Don't just sort original list, to avoid VERBOSE
            // altering the test:
            IList<TermFreq2> sorted = new List<TermFreq2>(slowCompleter);
            Collections.Sort(sorted);
            foreach (TermFreq2 ent in sorted)
            {
                JavaSystem.Out.Println("  surface='" + ent.SurfaceForm + "' analyzed='" + ent.AnalyzedForm + "' weight=" + ent.Weight);
            }
        }

        Analyzer a = new MockTokenEatingAnalyzer(numStopChars, preserveHoles);
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, preserveSep ? AnalyzingSuggester.PreserveSep : 0, 256, -1, true);
        if (doPayloads)
        {
            suggester.Build(new InputArrayIterator(Shuffle(payloadKeys)));
        }
        else
        {
            suggester.Build(new InputArrayIterator(Shuffle(keys)));
        }

        foreach (string prefix in allPrefixes)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: prefix=" + prefix);
            }

            int topN = TestUtil.NextInt(Random(), 1, 10);
            IList<LookupResult> r = suggester.DoLookup(prefix, false, topN);

            // 2. go through whole set to find suggestions:
            IList<TermFreq2> matches = new List<TermFreq2>();

            // "Analyze" the key:
            string[] tokens = prefix.SplitJava(" ");
            StringBuilder builder = new StringBuilder();
            bool lastRemoved = false;
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (preserveSep && builder.Length > 0 && !builder.ToString().EndsWith("" + Sep, StringComparison.Ordinal))
                {
                    builder.Append(Sep);
                }

                if (token.Length == 1 && IsStopChar(token.CharAt(0), numStopChars))
                {
                    if (preserveSep && preserveHoles)
                    {
                        builder.Append(Sep);
                    }

                    lastRemoved = true;
                }
                else
                {
                    builder.Append(token);
                    lastRemoved = false;
                }
            }

            string analyzedKey = builder.ToString();

            // Remove trailing sep/holes (TokenStream.end() does
            // not tell us any trailing holes, yet ... there is an
            // issue open for this):
            while (true)
            {
                string s = analyzedKey.ReplaceAll(Sep + "$", "");
                if (s.Equals(analyzedKey))
                {
                    break;
                }

                analyzedKey = s;
            }

            if (analyzedKey.IsEmpty())
            {
                // Currently suggester can't suggest from the empty
                // string!  You get no results, not all results...
                continue;
            }

            if (preserveSep && (prefix.EndsWith(" ", StringComparison.Ordinal) || lastRemoved))
            {
                analyzedKey += Sep;
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  analyzed: " + analyzedKey);
            }

            // TODO: could be faster... but it's slowCompleter for a reason
            foreach (TermFreq2 e in slowCompleter)
            {
                if (e.AnalyzedForm.StartsWith(analyzedKey, StringComparison.Ordinal))
                {
                    matches.Add(e);
                }
            }

            AssertTrue(numStopChars > 0 || matches.Count > 0);

            if (matches.Count > 1)
            {
                Collections.Sort(matches, Comparer<TermFreq2>.Create((left, right) =>
                {
                    int cmp = right.Weight.CompareTo(left.Weight);
                    if (cmp == 0)
                    {
                        return string.CompareOrdinal(left.AnalyzedForm, right.AnalyzedForm);
                    }
                    else
                    {
                        return cmp;
                    }
                }));
            }

            if (matches.Count > topN)
            {
                matches = matches.SubList(0, topN);
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  expected:");
                foreach (TermFreq2 lr in matches)
                {
                    JavaSystem.Out.Println("    key=" + lr.SurfaceForm + " weight=" + lr.Weight);
                }

                JavaSystem.Out.Println("  actual:");
                foreach (LookupResult lr in r)
                {
                    JavaSystem.Out.Println("    key=" + lr.Key + " weight=" + lr.Value);
                }
            }

            AssertEquals(matches.Count, r.Count);

            for (int hit = 0; hit < r.Count; hit++)
            {
                // System.out.println("  check hit " + hit);
                AssertEquals(matches[hit].SurfaceForm, r[hit].Key.ToString());
                AssertEquals(matches[hit].Weight, r[hit].Value);
                if (doPayloads)
                {
                    AssertEquals(matches[hit].Payload, r[hit].Payload);
                }
            }
        }

        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestMaxSurfaceFormsPerAnalyzedForm()
    {
        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, 0, 2, -1, true);
        suggester.Build(new InputArrayIterator(Shuffle(new Input("a", 40), new Input("a ", 50), new Input(" a", 60))));

        IList<LookupResult> results = suggester.DoLookup("a", false, 5);
        AssertEquals(2, results.Count);
        AssertEquals(" a", results[0].Key);
        AssertEquals(60, results[0].Value);
        AssertEquals("a ", results[1].Key);
        AssertEquals(50, results[1].Value);
        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestQueueExhaustion()
    {
        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, AnalyzingSuggester.ExactFirst, 256, -1, true);

        suggester.Build(new InputArrayIterator(new Input[] { new Input("a", 2), new Input("a b c", 3), new Input("a c a", 1), new Input("a c b", 1) }));

        suggester.DoLookup("a", false, 4);
        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestExactFirstMissingResult()
    {
        Analyzer a = new MockAnalyzer(Random());

        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, AnalyzingSuggester.ExactFirst, 256, -1, true);

        suggester.Build(new InputArrayIterator(new Input[] { new Input("a", 5), new Input("a b", 3), new Input("a c", 4) }));

        AssertEquals(3, suggester.Count);
        IList<LookupResult> results = suggester.DoLookup("a", false, 3);
        AssertEquals(3, results.Count);
        AssertEquals("a", results[0].Key);
        AssertEquals(5, results[0].Value);
        AssertEquals("a c", results[1].Key);
        AssertEquals(4, results[1].Value);
        AssertEquals("a b", results[2].Key);
        AssertEquals(3, results[2].Value);

        // Try again after save/load:
        FileSystemInfo tmpDir = CreateTempDir("AnalyzingSuggesterTest");

        FileSystemInfo path = tmpDir.Resolve("suggester");

        Stream os = Files.NewOutputStream(path);
        suggester.Store(os);
        os.Dispose();

        Stream @is = Files.NewInputStream(path);
        suggester.Load(@is);
        @is.Dispose();

        AssertEquals(3, suggester.Count);
        results = suggester.DoLookup("a", false, 3);
        AssertEquals(3, results.Count);
        AssertEquals("a", results[0].Key);
        AssertEquals(5, results[0].Value);
        AssertEquals("a c", results[1].Key);
        AssertEquals(4, results[1].Value);
        AssertEquals("a b", results[2].Key);
        AssertEquals(3, results[2].Value);
        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestDupSurfaceFormsMissingResults()
    {
        Analyzer a = new AnonymousAnalyzer();

        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, 0, 256, -1, true);

        suggester.Build(new InputArrayIterator(Shuffle(new Input("hambone", 6), new Input("nellie", 5))));

        IList<LookupResult> results = suggester.DoLookup("nellie", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("hambone", results[0].Key);
        AssertEquals(6, results[0].Value);
        AssertEquals("nellie", results[1].Key);
        AssertEquals(5, results[1].Value);

        // Try again after save/load:
        FileSystemInfo tmpDir = CreateTempDir("AnalyzingSuggesterTest");

        FileSystemInfo path = tmpDir.Resolve("suggester");

        Stream os = Files.NewOutputStream(path);
        suggester.Store(os);
        os.Dispose();

        Stream @is = Files.NewInputStream(path);
        suggester.Load(@is);
        @is.Dispose();

        results = suggester.DoLookup("nellie", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("hambone", results[0].Key);
        AssertEquals(6, results[0].Value);
        AssertEquals("nellie", results[1].Key);
        AssertEquals(5, results[1].Value);
        IOUtils.Dispose(a, tempDir);
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(_ =>
            {
            }, new CannedTokenStream(Token("hairy", 1, 1), Token("smelly", 0, 1), Token("dog", 1, 1)));
        }
    }

    public virtual void TestDupSurfaceFormsMissingResults2()
    {
        Analyzer a = new MultiCannedAnalyzer(new CannedTokenStream(Token("p", 1, 1), Token("q", 1, 1), Token("r", 0, 1), Token("s", 0, 1)), new CannedTokenStream(Token("p", 1, 1)), new CannedTokenStream(Token("p", 1, 1)), new CannedTokenStream(Token("p", 1, 1)));

        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, 0, 256, -1, true);

        suggester.Build(new InputArrayIterator(new Input[] { new Input("a", 6), new Input("b", 5) }));

        IList<LookupResult> results = suggester.DoLookup("a", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("a", results[0].Key);
        AssertEquals(6, results[0].Value);
        AssertEquals("b", results[1].Key);
        AssertEquals(5, results[1].Value);

        // Try again after save/load:
        FileSystemInfo tmpDir = CreateTempDir("AnalyzingSuggesterTest");

        FileSystemInfo path = tmpDir.Resolve("suggester");

        Stream os = Files.NewOutputStream(path);
        suggester.Store(os);
        os.Dispose();

        Stream @is = Files.NewInputStream(path);
        suggester.Load(@is);
        @is.Dispose();

        results = suggester.DoLookup("a", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("a", results[0].Key);
        AssertEquals(6, results[0].Value);
        AssertEquals("b", results[1].Key);
        AssertEquals(5, results[1].Value);
        IOUtils.Dispose(a, tempDir);
    }

    /// <summary>
    /// Adds 50 random keys, that all analyze to the same thing (dog), with the same cost, and checks
    /// that they come back in surface-form order.
    /// </summary>
    public virtual void TestTieBreakOnSurfaceForm()
    {
        Analyzer a = new MultiCannedAnalyzer(new CannedTokenStream(Token("dog", 1, 1)));

        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, 0, 256, -1, true);

        // make 50 inputs all with the same cost of 1, random strings
        Input[] inputs = new Input[100];
        for (int i = 0; i < inputs.Length; i++)
        {
            inputs[i] = new Input(TestUtil.RandomSimpleString(Random()), 1);
        }

        suggester.Build(new InputArrayIterator(inputs));

        // Try to save/load:
        FileSystemInfo tmpDir = CreateTempDir("AnalyzingSuggesterTest");
        FileSystemInfo path = tmpDir.Resolve("suggester");

        Stream os = Files.NewOutputStream(path);
        suggester.Store(os);
        os.Dispose();

        Stream @is = Files.NewInputStream(path);
        suggester.Load(@is);
        @is.Dispose();

        // now suggest everything, and check that stuff comes back in order
        IList<LookupResult> results = suggester.DoLookup("", false, 50);
        AssertEquals(50, results.Count);
        for (int i = 1; i < 50; i++)
        {
            string previous = results[i - 1].ToString();
            string current = results[i].ToString();
            AssertTrue("surface forms out of order: previous=" + previous + ",current=" + current, string.CompareOrdinal(current, previous) >= 0);
        }

        IOUtils.Dispose(a, tempDir);
    }

    public virtual void Test0ByteKeys()
    {
        Analyzer a = new MultiCannedAnalyzer(true, new CannedBinaryTokenStream(Token(new BytesRef(new byte[] { 0x0, 0x0, 0x0 }))), new CannedBinaryTokenStream(Token(new BytesRef(new byte[] { 0x0, 0x0 }))), new CannedBinaryTokenStream(Token(new BytesRef(new byte[] { 0x0, 0x0, 0x0 }))), new CannedBinaryTokenStream(Token(new BytesRef(new byte[] { 0x0, 0x0 }))));

        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, 0, 256, -1, true);

        suggester.Build(new InputArrayIterator(new Input[] { new Input("a a", 50), new Input("a b", 50) }));

        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestDupSurfaceFormsMissingResults3()
    {
        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, AnalyzingSuggester.PreserveSep, 256, -1, true);
        suggester.Build(new InputArrayIterator(new Input[] { new Input("a a", 7), new Input("a a", 7), new Input("a c", 6), new Input("a c", 3), new Input("a b", 5) }));
        AssertEquals("[a a/7, a c/6, a b/5]", JavaText.Format(suggester.DoLookup("a", false, 3)));
        IOUtils.Dispose(tempDir, a);
    }

    public virtual void TestEndingSpace()
    {
        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, AnalyzingSuggester.PreserveSep, 256, -1, true);
        suggester.Build(new InputArrayIterator(new Input[] { new Input("i love lucy", 7), new Input("isla de muerta", 8) }));
        AssertEquals("[isla de muerta/8, i love lucy/7]", JavaText.Format(suggester.DoLookup("i", false, 3)));
        AssertEquals("[i love lucy/7]", JavaText.Format(suggester.DoLookup("i ", false, 3)));
        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestTooManyExpansions()
    {
        Analyzer a = new AnonymousAnalyzer1();

        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, 0, 256, 1, true);
        suggester.Build(new InputArrayIterator(new Input[] { new Input("a", 1) }));
        AssertEquals("[a/1]", JavaText.Format(suggester.DoLookup("a", false, 1)));
        IOUtils.Dispose(a, tempDir);
    }

    private sealed class AnonymousAnalyzer1() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(_ =>
            {
            }, new CannedTokenStream(new Token("a", 0, 1), new Token("b", 0, 0, 1)));
        }
    }

    public virtual void TestIllegalLookupArgument()
    {
        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        AnalyzingSuggester suggester = new AnalyzingSuggester(tempDir, "suggest", a, a, 0, 256, -1, true);
        suggester.Build(new InputArrayIterator(new Input[] { new Input("а где Люси?", 7) }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            suggester.DoLookup("а\u001E", false, 3);
        });
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            suggester.DoLookup("а\u001F", false, 3);
        });

        IOUtils.Dispose(a, tempDir);
    }

    internal static IEnumerable<Input> Shuffle(params Input[] values)
    {
        IList<Input> asList = Arrays.AsList(values);
        Collections.Shuffle(asList, Random());
        return asList;
    }

    private Directory GetDirectory() => NewDirectory();
}
