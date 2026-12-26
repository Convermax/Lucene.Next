using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Automaton;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest.Analyzing;

public class TestFuzzySuggester : LuceneTestCase
{
    public virtual void TestRandomEdits()
    {
        IList<Input> keys = new List<Input>();
        int numTerms = AtLeast(100);
        for (int i = 0; i < numTerms; i++)
        {
            keys.Add(new Input("boo" + TestUtil.RandomSimpleString(Random()), 1 + Random().NextInt(100)));
        }

        keys.Add(new Input("foo bar boo far", 12));
        MockAnalyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", analyzer, analyzer, FuzzySuggester.ExactFirst | FuzzySuggester.PreserveSep, 256, -1, true, FuzzySuggester.DefaultMaxEdits, FuzzySuggester.DefaultTranspositions, 0, FuzzySuggester.DefaultMinFuzzyLength, FuzzySuggester.DefaultUnicodeAware);
        suggester.Build(new InputArrayIterator(keys));
        int numIters = AtLeast(10);
        for (int i = 0; i < numIters; i++)
        {
            string addRandomEdit = AddRandomEdit("foo bar boo", FuzzySuggester.DefaultNonFuzzyPrefix);
            IList<LookupResult> results = suggester.DoLookup(addRandomEdit, false, 2);
            AssertEquals(addRandomEdit, 1, results.Count);
            AssertEquals("foo bar boo far", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
        }

        IOUtils.Dispose(analyzer, tempDir);
    }

    public virtual void TestNonLatinRandomEdits()
    {
        IList<Input> keys = new List<Input>();
        int numTerms = AtLeast(100);
        for (int i = 0; i < numTerms; i++)
        {
            keys.Add(new Input("буу" + TestUtil.RandomSimpleString(Random()), 1 + Random().NextInt(100)));
        }

        keys.Add(new Input("фуу бар буу фар", 12));
        MockAnalyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", analyzer, analyzer, FuzzySuggester.ExactFirst | FuzzySuggester.PreserveSep, 256, -1, true, FuzzySuggester.DefaultMaxEdits, FuzzySuggester.DefaultTranspositions, 0, FuzzySuggester.DefaultMinFuzzyLength, true);
        suggester.Build(new InputArrayIterator(keys));
        int numIters = AtLeast(10);
        for (int i = 0; i < numIters; i++)
        {
            string addRandomEdit = AddRandomEdit("фуу бар буу", 0);
            IList<LookupResult> results = suggester.DoLookup(addRandomEdit, false, 2);
            AssertEquals(addRandomEdit, 1, results.Count);
            AssertEquals("фуу бар буу фар", results[0].Key.ToString());
            AssertEquals(12, results[0].Value);
        }

        IOUtils.Dispose(analyzer, tempDir);
    }

    /// <summary>
    /// this is basically the WFST test ported to KeywordAnalyzer. so it acts the same
    /// </summary>
    public virtual void TestKeyword()
    {
        Input[] keys = new Input[] { new Input("foo", 50), new Input("bar", 10), new Input("barbar", 12), new Input("barbara", 6) };

        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", analyzer);
        suggester.Build(new InputArrayIterator(keys));

        IList<LookupResult> results = suggester.DoLookup("bariar", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);

        results = suggester.DoLookup("barbr", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);

        results = suggester.DoLookup("barbara", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("barbara", results[0].Key.ToString());
        AssertEquals(6, results[0].Value);

        results = suggester.DoLookup("barbar", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);
        AssertEquals("barbara", results[1].Key.ToString());
        AssertEquals(6, results[1].Value);

        results = suggester.DoLookup("barbaa", false, 2);
        AssertEquals(2, results.Count);
        AssertEquals("barbar", results[0].Key.ToString());
        AssertEquals(12, results[0].Value);
        AssertEquals("barbara", results[1].Key.ToString());
        AssertEquals(6, results[1].Value);

        // top N of 2, but only foo is available
        results = suggester.DoLookup("f", false, 2);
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

    /// <summary>
    /// basic "standardanalyzer" test with stopword removal
    /// </summary>
    public virtual void TestStandard()
    {
        Input[] keys = new Input[] { new Input("the ghost of christmas past", 50) };

        Analyzer standard = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true, MockTokenFilter.EnglishStopset);
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", standard, standard, AnalyzingSuggester.ExactFirst | AnalyzingSuggester.PreserveSep, 256, -1, false, FuzzySuggester.DefaultMaxEdits, FuzzySuggester.DefaultTranspositions, FuzzySuggester.DefaultNonFuzzyPrefix, FuzzySuggester.DefaultMinFuzzyLength, FuzzySuggester.DefaultUnicodeAware);
        suggester.Build(new InputArrayIterator(keys));

        IList<LookupResult> results = suggester.DoLookup("the ghost of chris", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals("the ghost of christmas past", results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // omit the 'the' since it's a stopword, it's suggested anyway
        results = suggester.DoLookup("ghost of chris", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals("the ghost of christmas past", results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        // omit the 'the' and 'of' since they are stopwords, it's suggested anyway
        results = suggester.DoLookup("ghost chris", false, 1);
        AssertEquals(1, results.Count);
        AssertEquals("the ghost of christmas past", results[0].Key.ToString());
        AssertEquals(50, results[0].Value);

        IOUtils.Dispose(standard, tempDir);
    }

    public virtual void TestNoSeps()
    {
        Input[] keys = new Input[] { new Input("ab cd", 0), new Input("abcd", 1) };

        int options = 0;

        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", a, a, options, 256, -1, true, 1, true, 1, 3, false);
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

    public virtual void TestGraphDups()
    {
        Analyzer analyzer = new TestAnalyzingSuggester.MultiCannedAnalyzer(new CannedTokenStream(Token("wifi", 1, 1), Token("hotspot", 0, 2), Token("network", 1, 1), Token("is", 1, 1), Token("slow", 1, 1)), new CannedTokenStream(Token("wi", 1, 1), Token("hotspot", 0, 3), Token("fi", 1, 1), Token("network", 1, 1), Token("is", 1, 1), Token("fast", 1, 1)), new CannedTokenStream(Token("wifi", 1, 1), Token("hotspot", 0, 2), Token("network", 1, 1)));

        Input[] keys = new Input[] { new Input("wifi network is slow", 50), new Input("wi fi network is fast", 10) };
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", analyzer);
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
        IOUtils.Dispose(tempDir, analyzer);
    }

    public virtual void TestEmpty()
    {
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", analyzer);
        suggester.Build(new InputArrayIterator(new Input[0]));

        IList<LookupResult> result = suggester.DoLookup("a", false, 20);
        AssertTrue(result.IsEmpty());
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
        Analyzer analyzer = new TestAnalyzingSuggester.MultiCannedAnalyzer(new CannedTokenStream(Token("ab", 1, 1), Token("ba", 0, 1), Token("xc", 1, 1)), new CannedTokenStream(Token("ba", 1, 1), Token("xd", 1, 1)), new CannedTokenStream(Token("ab", 1, 1), Token("ba", 0, 1), Token("x", 1, 1)));

        Input[] keys = new Input[] { new Input("ab xc", 50), new Input("ba xd", 50) };
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", analyzer);
        suggester.Build(new InputArrayIterator(keys));
        IList<LookupResult> results = suggester.DoLookup("ab x", false, 1);
        AssertTrue(results.Count == 1);
        IOUtils.Dispose(analyzer, tempDir);
    }

    private static Token Token(string term, int posInc, int posLength)
    {
        Token t = new Token(term, 0, 0);
        t.PositionIncrement = posInc;
        t.PositionLength = posLength;
        return t;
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

    private Analyzer GetUnusualAnalyzer() => new TestAnalyzingSuggester.MultiCannedAnalyzer(new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1), Token("b", 1, 1)), new CannedTokenStream(Token("a", 1, 1)), new CannedTokenStream(Token("a", 1, 1)));

    public virtual void TestExactFirst()
    {
        Analyzer a = GetUnusualAnalyzer();
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", a, a, AnalyzingSuggester.ExactFirst | AnalyzingSuggester.PreserveSep, 256, -1, true, 1, true, 1, 3, false);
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
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", a, a, AnalyzingSuggester.PreserveSep, 256, -1, true, 1, true, 1, 3, false);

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
    private record TermFreqPayload2(string SurfaceForm, string AnalyzedForm, long Weight) : IComparable<TermFreqPayload2>
    {
        public virtual int CompareTo(TermFreqPayload2 other)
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
        private int numStopChars;
        private bool preserveHoles;

        public MockTokenEatingAnalyzer(int numStopChars, bool preserveHoles)
        {
            this.preserveHoles = preserveHoles;
            this.numStopChars = numStopChars;
        }

        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false, MockTokenizer.DefaultMaxTokenLength);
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

    public virtual void TestRandom()
    {
        int numQueries = AtLeast(20);
        IList<TermFreqPayload2> slowCompleter = new List<TermFreqPayload2>();
        TreeSet<string> allPrefixes = new TreeSet<string>();
        HashSet<string> seen = new HashSet<string>();

        Input[] keys = new Input[numQueries];

        bool preserveSep = Random().NextBoolean();
        bool unicodeAware = Random().NextBoolean();
        int numStopChars = Random().NextInt(10);
        bool preserveHoles = Random().NextBoolean();

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: " + numQueries + " words; preserveSep=" + JavaText.Format(preserveSep) + " ; unicodeAware=" + JavaText.Format(unicodeAware) + " numStopChars=" + numStopChars + " preserveHoles=" + JavaText.Format(preserveHoles));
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

                            if (preserveSep && analyzedKey.Length > 0 && (unicodeAware ? analyzedKey.CodePointAt(analyzedKey.CodePointCount(0, analyzedKey.Length) - 1) != ' ' : analyzedKey.CharAt(analyzedKey.Length - 1) != ' '))
                            {
                                analyzedKey += " ";
                            }

                            key += s;
                            if (s.Length == 1 && IsStopChar(s.CharAt(0), numStopChars))
                            {
                                if (preserveSep && preserveHoles)
                                {
                                    analyzedKey += '\u0000';
                                }

                                lastRemoved = true;
                            }
                            else
                            {
                                analyzedKey += s;
                                lastRemoved = false;
                            }

                            break;
                        }
                    }
                }

                analyzedKey = analyzedKey.ReplaceAll("(^| )\u0000$", "");

                if (preserveSep && lastRemoved)
                {
                    analyzedKey += " ";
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
            keys[i] = new Input(key, weight);

            slowCompleter.Add(new TermFreqPayload2(key, analyzedKey, weight));
        }

        if (Verbose)
        {
            // Don't just sort original list, to avoid VERBOSE
            // altering the test:
            IList<TermFreqPayload2> sorted = new List<TermFreqPayload2>(slowCompleter);
            Collections.Sort(sorted);
            foreach (TermFreqPayload2 ent in sorted)
            {
                JavaSystem.Out.Println("  surface='" + ent.SurfaceForm + " analyzed='" + ent.AnalyzedForm + "' weight=" + ent.Weight);
            }
        }

        Analyzer a = new MockTokenEatingAnalyzer(numStopChars, preserveHoles);
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", a, a, preserveSep ? AnalyzingSuggester.PreserveSep : 0, 256, -1, true, 1, false, 1, 3, unicodeAware);
        suggester.Build(new InputArrayIterator(keys));

        foreach (string prefix in allPrefixes)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: prefix=" + prefix);
            }

            int topN = TestUtil.NextInt(Random(), 1, 10);
            IList<LookupResult> r = suggester.DoLookup(prefix, false, topN);

            // 2. go thru whole set to find suggestions:
            IList<LookupResult> matches = new List<LookupResult>();

            // "Analyze" the key:
            string[] tokens = prefix.SplitJava(" ");
            StringBuilder builder = new StringBuilder();
            bool lastRemoved = false;
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (preserveSep && builder.Length > 0 && !builder.ToString().EndsWith(" ", StringComparison.Ordinal))
                {
                    builder.Append(' ');
                }

                if (token.Length == 1 && IsStopChar(token.CharAt(0), numStopChars))
                {
                    if (preserveSep && preserveHoles)
                    {
                        builder.Append("\u0000");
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
                string s = analyzedKey.ReplaceAll("(^| )\u0000$", "");
                s = s.ReplaceAll("\\s+$", "");
                if (s.Equals(analyzedKey))
                {
                    break;
                }

                analyzedKey = s;
            }

            if (analyzedKey.Length == 0)
            {
                // Currently suggester can't suggest from the empty
                // string!  You get no results, not all results...
                continue;
            }

            if (preserveSep && (prefix.EndsWith(" ", StringComparison.Ordinal) || lastRemoved))
            {
                analyzedKey += " ";
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  analyzed: " + analyzedKey);
            }

            TokenStreamToAutomaton tokenStreamToAutomaton = suggester.TokenStreamToAutomaton;

            // NOTE: not great that we ask the suggester to give
            // us the "answer key" (ie maybe we have a bug in
            // suggester.toLevA ...) ... but testRandom2() fixes
            // this:
            Automaton automaton = suggester.ConvertAutomaton(suggester.ToLevenshteinAutomata(suggester.ToLookupAutomaton(analyzedKey)));
            AssertTrue(automaton.IsDeterministic);

            // TODO: could be faster... but it's slowCompleter for a reason
            BytesRefBuilder spare = new BytesRefBuilder();
            foreach (TermFreqPayload2 e in slowCompleter)
            {
                spare.CopyChars(e.AnalyzedForm);
                FiniteStringsIterator finiteStrings = new FiniteStringsIterator(suggester.ToAutomaton(spare.Get(), tokenStreamToAutomaton));
                for (IntsRef @string; (@string = finiteStrings.Next()) != null;)
                {
                    int p = 0;
                    BytesRef @ref = Lucene.Util.Fst.Util.ToBytesRef(@string, spare);
                    bool added = false;
                    for (int i = @ref.Offset; i < @ref.Length; i++)
                    {
                        int q = automaton.Step(p, @ref.Bytes[i] & 0xff);
                        if (q == -1)
                        {
                            break;
                        }
                        else if (automaton.IsAccept(q))
                        {
                            matches.Add(new LookupResult(e.SurfaceForm, e.Weight));
                            added = true;
                            break;
                        }

                        p = q;
                    }

                    if (!added && automaton.IsAccept(p))
                    {
                        matches.Add(new LookupResult(e.SurfaceForm, e.Weight));
                    }
                }
            }

            AssertTrue(numStopChars > 0 || matches.Count > 0);

            if (matches.Count > 1)
            {
                Collections.Sort(matches, new AnonymousComparator());
            }

            if (matches.Count > topN)
            {
                matches = matches.SubList(0, topN);
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  expected:");
                foreach (LookupResult lr in matches)
                {
                    JavaSystem.Out.Println("    key=" + lr.Key + " weight=" + lr.Value);
                }

                JavaSystem.Out.Println("  actual:");
                foreach (LookupResult lr in r)
                {
                    JavaSystem.Out.Println("    key=" + lr.Key + " weight=" + lr.Value);
                }
            }

            AssertEquals(prefix + "  " + topN, matches.Count, r.Count);
            for (int hit = 0; hit < r.Count; hit++)
            {
                // System.out.println("  check hit " + hit);
                AssertEquals(prefix + "  " + topN, matches[hit].Key.ToString(), r[hit].Key.ToString());
                AssertEquals(matches[hit].Value, r[hit].Value);
            }
        }

        IOUtils.Dispose(a, tempDir);
    }

    private sealed class AnonymousComparator() : IComparer<LookupResult>
    {
        public int Compare(LookupResult left, LookupResult right)
        {
            int cmp = (right.Value).CompareTo(left.Value);
            if (cmp == 0)
            {
                return left.CompareTo(right);
            }
            else
            {
                return cmp;
            }
        }
    }

    public virtual void TestMaxSurfaceFormsPerAnalyzedForm()
    {
        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", a, a, 0, 2, -1, true, 1, true, 1, 3, false);

        IList<Input> keys = Arrays.AsList(new Input[] { new Input("a", 40), new Input("a ", 50), new Input(" a", 60) });

        Collections.Shuffle(keys, Random());
        suggester.Build(new InputArrayIterator(keys));

        IList<LookupResult> results = suggester.DoLookup("a", false, 5);
        AssertEquals(2, results.Count);
        AssertEquals(" a", results[0].Key);
        AssertEquals(60, results[0].Value);
        AssertEquals("a ", results[1].Key);
        AssertEquals(50, results[1].Value);
        IOUtils.Dispose(a, tempDir);
    }

    public virtual void TestEditSeps()
    {
        Analyzer a = new MockAnalyzer(Random());
        Directory tempDir = GetDirectory();
        FuzzySuggester suggester = new FuzzySuggester(tempDir, "fuzzy", a, a, FuzzySuggester.PreserveSep, 2, -1, true, 2, true, 1, 3, false);

        IList<Input> keys = Arrays.AsList(new Input[] { new Input("foo bar", 40), new Input("foo bar baz", 50), new Input("barbaz", 60), new Input("barbazfoo", 10) });

        Collections.Shuffle(keys, Random());
        suggester.Build(new InputArrayIterator(keys));

        AssertEquals("[foo bar baz/50, foo bar/40]", JavaText.Format(suggester.DoLookup("foobar", false, 5)));
        AssertEquals("[foo bar baz/50]", JavaText.Format(suggester.DoLookup("foobarbaz", false, 5)));
        AssertEquals("[barbaz/60, barbazfoo/10]", JavaText.Format(suggester.DoLookup("bar baz", false, 5)));
        AssertEquals("[barbazfoo/10]", JavaText.Format(suggester.DoLookup("bar baz foo", false, 5)));
        IOUtils.Dispose(a, tempDir);
    }

    private static string AddRandomEdit(string @string, int prefixLength)
    {
        char[] input = @string.ToCharArray();
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < input.Length; i++)
        {
            if (i >= prefixLength && Random().NextBoolean() && i < input.Length - 1)
            {
                switch (Random().NextInt(4))
                {
                    case 3:
                        if (i < input.Length - 1)
                        {
                            // Transpose input[i] and input[1+i]:
                            builder.Append(input[i + 1]);
                            builder.Append(input[i]);
                            for (int j = i + 2; j < input.Length; j++)
                            {
                                builder.Append(input[j]);
                            }

                            return builder.ToString();
                        }
                        goto case 2;
                    case 2:
                        // Delete input[i]
                        for (int j = i + 1; j < input.Length; j++)
                        {
                            builder.Append(input[j]);
                        }

                        return builder.ToString();
                    case 1:
                        // Insert input[i+1] twice
                        if (i + 1 < input.Length)
                        {
                            builder.Append(input[i + 1]);
                            builder.Append(input[i++]);
                            i++;
                        }

                        for (int j = i; j < input.Length; j++)
                        {
                            builder.Append(input[j]);
                        }

                        return builder.ToString();
                    case 0:
                        // Insert random byte.
                        // NOTE: can only use ascii here so that, in
                        // UTF8 byte space it's still a single
                        // insertion:
                        // bytes 0x1e and 0x1f are reserved
                        int x = Random().NextBoolean() ? Random().NextInt(30) : 32 + Random().NextInt(128 - 32);
                        builder.Append((char)x);
                        for (int j = i; j < input.Length; j++)
                        {
                            builder.Append(input[j]);
                        }

                        return builder.ToString();
                }
            }

            builder.Append(input[i]);
        }

        return builder.ToString();
    }

    private string RandomSimpleString(int maxLen)
    {
        int len = TestUtil.NextInt(Random(), 1, maxLen);
        char[] chars = new char[len];
        for (int j = 0; j < len; j++)
        {
            chars[j] = (char)('a' + Random().NextInt(4));
        }

        return new string(chars);
    }

    public virtual void TestRandom2()
    {
        int NUM = AtLeast(200);
        IList<Input> answers = new List<Input>();
        HashSet<string> seen = new HashSet<string>();
        for (int i = 0; i < NUM; i++)
        {
            string s = RandomSimpleString(8);
            if (!seen.Contains(s))
            {
                answers.Add(new Input(s, Random().NextInt(1000)));
                seen.Add(s);
            }
        }

        Collections.Sort(answers, new AnonymousComparator1());
        if (Verbose)
        {
            JavaSystem.Out.Println("\nTEST: targets");
            foreach (Input tf in answers)
            {
                JavaSystem.Out.Println("  " + tf.term.Utf8ToString() + " freq=" + tf.v);
            }
        }

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Keyword, false);
        int maxEdits = Random().NextBoolean() ? 1 : 2;
        int prefixLen = Random().NextInt(4);
        bool transpositions = Random().NextBoolean();
        // TODO: test graph analyzers
        // TODO: test exactFirst / preserveSep permutations
        Directory tempDir = GetDirectory();
        FuzzySuggester suggest = new FuzzySuggester(tempDir, "fuzzy", a, a, 0, 256, -1, true, maxEdits, transpositions, prefixLen, prefixLen, false);

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: maxEdits=" + maxEdits + " prefixLen=" + prefixLen + " transpositions=" + JavaText.Format(transpositions) + " num=" + NUM);
        }

        Collections.Shuffle(answers, Random());
        suggest.Build(new InputArrayIterator(answers.ToArray()));
        int ITERS = AtLeast(100);
        for (int iter = 0; iter < ITERS; iter++)
        {
            string frag = RandomSimpleString(6);
            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter frag=" + frag);
            }

            IList<LookupResult> expected = SlowFuzzyMatch(prefixLen, maxEdits, transpositions, answers, frag);
            if (Verbose)
            {
                JavaSystem.Out.Println("  expected: " + expected.Count);
                foreach (LookupResult c in expected)
                {
                    JavaSystem.Out.Println("    " + c);
                }
            }

            IList<LookupResult> actual = suggest.DoLookup(frag, false, NUM);
            if (Verbose)
            {
                JavaSystem.Out.Println("  actual: " + actual.Count);
                foreach (LookupResult c in actual)
                {
                    JavaSystem.Out.Println("    " + c);
                }
            }

            Collections.Sort(actual, new CompareByCostThenAlpha());
            int limit = Math.Min(expected.Count, actual.Count);
            for (int ans = 0; ans < limit; ans++)
            {
                LookupResult c0 = expected[ans];
                LookupResult c1 = actual[ans];
                AssertEquals("expected " + c0.Key + " but got " + c1.Key, 0, CharsequenceComparator.Compare(c0.Key, c1.Key));
                AssertEquals(c0.Value, c1.Value);
            }

            AssertEquals(expected.Count, actual.Count);
        }

        IOUtils.Dispose(a, tempDir);
    }

    private sealed class AnonymousComparator1() : IComparer<Input>
    {
        public int Compare(Input a, Input b)
        {
            return a.term.CompareTo(b.term);
        }
    }

    private IList<LookupResult> SlowFuzzyMatch(int prefixLen, int maxEdits, bool allowTransposition, IList<Input> answers, string frag)
    {
        IList<LookupResult> results = new List<LookupResult>();
        int fragLen = frag.Length;
        foreach (Input tf in answers)
        {
            // System.out.println("  check s=" + tf.term.utf8ToString());
            bool prefixMatches = true;
            for (int i = 0; i < prefixLen; i++)
            {
                if (i == fragLen)
                {
                    // Prefix still matches:
                    break;
                }

                if (i == tf.term.Length || tf.term.Bytes[i] != (byte)frag.CharAt(i))
                {
                    prefixMatches = false;
                    break;
                }
            }
            // System.out.println("    prefixMatches=" + prefixMatches);
            if (prefixMatches)
            {
                int len = tf.term.Length;
                if (len >= fragLen - maxEdits)
                {
                    // OK it's possible:
                    // System.out.println("    possible");
                    int d;
                    string s = tf.term.Utf8ToString();
                    if (fragLen == prefixLen)
                    {
                        d = 0;
                    }
                    else if (false && len < fragLen)
                    {
                        d = GetDistance(frag, s, allowTransposition);
                    }
                    else
                    {
                        // System.out.println("    try loop");
                        d = maxEdits + 1;
                        // for(int ed=-maxEdits;ed<=maxEdits;ed++) {
                        for (int ed = -maxEdits; ed <= maxEdits; ed++)
                        {
                            if (s.Length < fragLen - ed)
                            {
                                continue;
                            }

                            string check = s.SubstringFromTo(0, fragLen - ed);
                            d = GetDistance(frag, check, allowTransposition);
                            // System.out.println("    sub check s=" + check + " d=" + d);
                            if (d <= maxEdits)
                            {
                                break;
                            }
                        }
                    }

                    if (d <= maxEdits)
                    {
                        results.Add(new LookupResult(tf.term.Utf8ToString(), tf.v));
                    }
                }
            }

            Collections.Sort(results, new CompareByCostThenAlpha());
        }

        return results;
    }

    private class CharSequenceComparator : IComparer<string>
    {
        public virtual int Compare(string o1, string o2)
        {
            int l1 = o1.Length;
            int l2 = o2.Length;
            int aStop = Math.Min(l1, l2);
            for (int i = 0; i < aStop; i++)
            {
                int diff = o1.CharAt(i) - o2.CharAt(i);
                if (diff != 0)
                {
                    return diff;
                }
            }
            // One is a prefix of the other, or, they are equal:
            return l1 - l2;
        }
    }

    private static readonly IComparer<string> CharsequenceComparator = new CharSequenceComparator();

    public class CompareByCostThenAlpha : IComparer<LookupResult>
    {
        public virtual int Compare(LookupResult a, LookupResult b)
        {
            if (a.Value > b.Value)
            {
                return -1;
            }
            else if (a.Value < b.Value)
            {
                return 1;
            }
            else
            {
                int c = CharsequenceComparator.Compare(a.Key, b.Key);
                if (Asserts.Enabled && !(c != 0))
                    throw new InvalidOperationException("term=" + a.Key);
                return c;
            }
        }
    }

    // NOTE: copied from
    // modules/suggest/src/java/org/apache/lucene/search/spell/LuceneLevenshteinDistance.java
    // and tweaked to return the edit distance not the float
    // lucene measure

    /* Finds unicode (code point) Levenshtein (edit) distance
    * between two strings, including transpositions. */
    public virtual int GetDistance(string target, string other, bool allowTransposition)
    {
        IntsRef targetPoints;
        IntsRef otherPoints;
        int n;
        int[][] d; // cost array

        // NOTE: if we cared, we could 3*m space instead of m*n space, similar to
        // what LevenshteinDistance does, except cycling thru a ring of three
        // horizontal cost arrays... but this comparator is never actually used by
        // DirectSpellChecker, it's only used for merging results from multiple shards
        // in "distributed spellcheck", and it's inefficient in other ways too...

        // cheaper to do this up front once
        targetPoints = ToIntsRef(target);
        otherPoints = ToIntsRef(other);
        n = targetPoints.Length;
        int m = otherPoints.Length;
        d = new int[n + 1][];

        for (int row = 0; row < d.Length; row++)
        {
            d[row] = new int[m + 1];
        }

        if (n == 0 || m == 0)
        {
            if (n == m)
            {
                return 0;
            }
            else
            {
                return Math.Max(n, m);
            }
        }

        // indexes into strings s and t
        int i; // iterates through s
        int j; // iterates through t

        int t_j; // jth character of t

        int cost; // cost

        for (i = 0; i <= n; i++)
        {
            d[i][0] = i;
        }

        for (j = 0; j <= m; j++)
        {
            d[0][j] = j;
        }

        for (j = 1; j <= m; j++)
        {
            t_j = otherPoints.Ints[j - 1];

            for (i = 1; i <= n; i++)
            {
                cost = targetPoints.Ints[i - 1] == t_j ? 0 : 1;
                // minimum of cell to the left+1, to the top+1, diagonally left and up +cost
                d[i][j] = Math.Min(Math.Min(d[i - 1][j] + 1, d[i][j - 1] + 1), d[i - 1][j - 1] + cost);
                // transposition
                if (allowTransposition && i > 1 && j > 1 && targetPoints.Ints[i - 1] == otherPoints.Ints[j - 2] && targetPoints.Ints[i - 2] == otherPoints.Ints[j - 1])
                {
                    d[i][j] = Math.Min(d[i][j], d[i - 2][j - 2] + cost);
                }
            }
        }

        return d[n][m];
    }

    private static IntsRef ToIntsRef(string s)
    {
        IntsRef @ref = new IntsRef(s.Length); // worst case
        int utf16Len = s.Length;
        for (int i = 0, cp = 0; i < utf16Len; i += Character.CharCount(cp))
        {
            cp = @ref.Ints[@ref.Length++] = Character.CodePointAt(s, i);
        }

        return @ref;
    }

    private Directory GetDirectory() => NewDirectory();
}
