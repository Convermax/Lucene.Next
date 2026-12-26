using System.Text;
using System.Text.RegularExpressions;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest.Analyzing;

public class TestAnalyzingInfixSuggester : LuceneTestCase
{
    public virtual void TestBasic()
    {
        Input[] keys = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar")), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz")) };

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        suggester.Build(new InputArrayIterator(keys));

        IList<LookupResult> results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(2, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals("foobaz", results[0].Payload.Utf8ToString());

        AssertEquals("lend me your ear", results[1].Key);
        AssertEquals("lend me your <b>ear</b>", results[1].HighlightKey);
        AssertEquals(8, results[1].Value);
        AssertEquals(new BytesRef("foobar"), results[1].Payload);

        results = suggester.DoLookup("ear ", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("lend me your ear", results[0].Key);
        AssertEquals("lend me your <b>ear</b>", results[0].HighlightKey);
        AssertEquals(8, results[0].Value);
        AssertEquals(new BytesRef("foobar"), results[0].Payload);

        results = suggester.DoLookup("pen", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>pen</b>ny saved is a <b>pen</b>ny earned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        results = suggester.DoLookup("p", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>p</b>enny saved is a <b>p</b>enny earned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        results = suggester.DoLookup("money penny", 10, false, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>penny</b> saved is a <b>penny</b> earned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        results = suggester.DoLookup("penny ea", 10, false, true);
        AssertEquals(2, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>penny</b> saved is a <b>penny</b> <b>ea</b>rned", results[0].HighlightKey);
        AssertEquals("lend me your ear", results[1].Key);
        AssertEquals("lend me your <b>ea</b>r", results[1].HighlightKey);

        results = suggester.DoLookup("money penny", 10, false, false);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertNull(results[0].HighlightKey);

        TestConstructorDefaults(suggester, keys, a, true, true);
        TestConstructorDefaults(suggester, keys, a, true, false);
        TestConstructorDefaults(suggester, keys, a, false, false);
        TestConstructorDefaults(suggester, keys, a, false, true);

        suggester.Dispose();
        a.Dispose();
    }

    private void TestConstructorDefaults(AnalyzingInfixSuggester suggester, Input[] keys, Analyzer a, bool allTermsRequired, bool highlight)
    {
        AnalyzingInfixSuggester suggester2 = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false, allTermsRequired, highlight);
        suggester2.Build(new InputArrayIterator(keys));

        string key = "penny ea";

        IList<LookupResult> results1 = suggester.DoLookup(key, 10, allTermsRequired, highlight);
        IList<LookupResult> results2 = suggester2.DoLookup(key, false, 10);
        AssertEquals(results1.Count, results2.Count);
        AssertEquals(results1[0].Key, results2[0].Key);
        AssertEquals(results1[0].HighlightKey, results2[0].HighlightKey);

        suggester2.Dispose();
    }

    public virtual void TestAfterLoad()
    {
        Input[] keys = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar")), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz")) };

        FileSystemInfo tempDir = CreateTempDir("AnalyzingInfixSuggesterTest");

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
        suggester.Build(new InputArrayIterator(keys));
        AssertEquals(2, suggester.Count);
        suggester.Dispose();

        suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
        IList<LookupResult> results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(2, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);
        AssertEquals(2, suggester.Count);
        suggester.Dispose();
        a.Dispose();
    }

    public virtual void TestLookupsDuringReBuild()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);

        SuggestRebuildTestUtil.TestLookupsDuringReBuild(suggester, Arrays.AsList(new Input("lend me your ear", 8, new BytesRef("foobar")), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz"))), s =>
        {
            AssertEquals(2, s.Count);
            IList<LookupResult> results = s.DoLookup("ear", (BooleanQuery)null, 10, true, true);
            AssertEquals(2, results.Count);
            AssertEquals("a penny saved is a penny earned", results[0].Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", results[0].HighlightKey);
            AssertEquals(10, results[0].Value);
            AssertEquals(new BytesRef("foobaz"), results[0].Payload);
        }, Arrays.AsList(new Input("earned run average", 42, new BytesRef("yakbaz"))), s =>
        {
            AssertEquals(3, s.Count);
            IList<LookupResult> results = s.DoLookup("ear", (BooleanQuery)null, 10, true, true);
            AssertEquals(3, results.Count);
            AssertEquals("earned run average", results[0].Key);
            AssertEquals("<b>ear</b>ned run average", results[0].HighlightKey);
            AssertEquals(42, results[0].Value);
            AssertEquals(new BytesRef("yakbaz"), results[0].Payload);
        });

        suggester.Dispose();
        a.Dispose();
    }

    /// <summary>
    /// Used to return highlighted result; see <see cref="LookupResult.HighlightKey"/>
    /// </summary>
    /// <param name="text">Portion of text for this fragment.</param>
    /// <param name="isHit">True if this text matched a part of the user's query.</param>
    public record LookupHighlightFragment(string Text, bool IsHit)
    {
        public override string ToString()
        {
            return "LookupHighlightFragment(text=" + Text + " isHit=" + IsHit + ")";
        }
    }

    public virtual void TestHighlightAsObject()
    {
        Input[] keys = new Input[] { new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz")) };

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnonymousAnalyzingInfixSuggester(a);
        suggester.Build(new InputArrayIterator(keys));

        IList<LookupResult> results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", ToString((IList<LookupHighlightFragment>)results[0].HighlightKey));
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);
        suggester.Dispose();
        a.Dispose();
    }

    private sealed class AnonymousAnalyzingInfixSuggester(Analyzer a) : AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false)
    {
        protected override object Highlight(string text, HashSet<string> matchedTokens, string prefixToken)
        {
            using (TokenStream ts = queryAnalyzer.GetTokenStream("text", new StringReader(text)))
            {
                ICharTermAttribute termAtt = ts.AddAttribute<ICharTermAttribute>();
                IOffsetAttribute offsetAtt = ts.AddAttribute<IOffsetAttribute>();
                ts.Reset();
                IList<LookupHighlightFragment> fragments = new List<LookupHighlightFragment>();
                int upto = 0;
                while (ts.IncrementToken())
                {
                    string token = termAtt.ToString();
                    int startOffset = offsetAtt.StartOffset;
                    int endOffset = offsetAtt.EndOffset;
                    if (upto < startOffset)
                    {
                        fragments.Add(new LookupHighlightFragment(text.SubstringFromTo(upto, startOffset), false));
                        upto = startOffset;
                    }
                    else if (upto > startOffset)
                    {
                        continue;
                    }

                    if (matchedTokens.Contains(token))
                    {
                        // Token matches.
                        fragments.Add(new LookupHighlightFragment(text.SubstringFromTo(startOffset, endOffset), true));
                        upto = endOffset;
                    }
                    else if (prefixToken != null && token.StartsWith(prefixToken, StringComparison.Ordinal))
                    {
                        fragments.Add(new LookupHighlightFragment(text.SubstringFromTo(startOffset, startOffset + prefixToken.Length), true));
                        if (prefixToken.Length < token.Length)
                        {
                            fragments.Add(new LookupHighlightFragment(text.SubstringFromTo(startOffset + prefixToken.Length, startOffset + token.Length), false));
                        }

                        upto = endOffset;
                    }
                }

                ts.End();
                int finalEndOffset = offsetAtt.EndOffset;
                if (upto < finalEndOffset)
                {
                    fragments.Add(new LookupHighlightFragment(text.Substring(upto), false));
                }

                return fragments;
            }
        }
    }

    public virtual string ToString(IList<LookupHighlightFragment> fragments)
    {
        StringBuilder sb = new StringBuilder();
        foreach (LookupHighlightFragment fragment in fragments)
        {
            if (fragment.IsHit)
            {
                sb.Append("<b>");
            }

            sb.Append(fragment.Text);
            if (fragment.IsHit)
            {
                sb.Append("</b>");
            }
        }

        return sb.ToString();
    }

    public virtual void TestRandomMinPrefixLength()
    {
        Input[] keys = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar")), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz")) };
        FileSystemInfo tempDir = CreateTempDir("AnalyzingInfixSuggesterTest");

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        int minPrefixLength = Random().NextInt(10);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, minPrefixLength, false);
        suggester.Build(new InputArrayIterator(keys));

        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                bool doHighlight = j == 0;

                IList<LookupResult> results = suggester.DoLookup("ear", 10, true, doHighlight);
                AssertEquals(2, results.Count);
                AssertEquals("a penny saved is a penny earned", results[0].Key);
                if (doHighlight)
                {
                    AssertEquals("a penny saved is a penny <b>ear</b>ned", results[0].HighlightKey);
                }

                AssertEquals(10, results[0].Value);
                AssertEquals("lend me your ear", results[1].Key);
                if (doHighlight)
                {
                    AssertEquals("lend me your <b>ear</b>", results[1].HighlightKey);
                }

                AssertEquals(new BytesRef("foobaz"), results[0].Payload);
                AssertEquals(8, results[1].Value);
                AssertEquals(new BytesRef("foobar"), results[1].Payload);

                results = suggester.DoLookup("ear ", 10, true, doHighlight);
                AssertEquals(1, results.Count);
                AssertEquals("lend me your ear", results[0].Key);
                if (doHighlight)
                {
                    AssertEquals("lend me your <b>ear</b>", results[0].HighlightKey);
                }

                AssertEquals(8, results[0].Value);
                AssertEquals(new BytesRef("foobar"), results[0].Payload);

                results = suggester.DoLookup("pen", 10, true, doHighlight);
                AssertEquals(1, results.Count);
                AssertEquals("a penny saved is a penny earned", results[0].Key);
                if (doHighlight)
                {
                    AssertEquals("a <b>pen</b>ny saved is a <b>pen</b>ny earned", results[0].HighlightKey);
                }

                AssertEquals(10, results[0].Value);
                AssertEquals(new BytesRef("foobaz"), results[0].Payload);

                results = suggester.DoLookup("p", 10, true, doHighlight);
                AssertEquals(1, results.Count);
                AssertEquals("a penny saved is a penny earned", results[0].Key);
                if (doHighlight)
                {
                    AssertEquals("a <b>p</b>enny saved is a <b>p</b>enny earned", results[0].HighlightKey);
                }

                AssertEquals(10, results[0].Value);
                AssertEquals(new BytesRef("foobaz"), results[0].Payload);
            }

            // Make sure things still work after close and reopen:
            suggester.Dispose();
            suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, minPrefixLength, false);
        }

        suggester.Dispose();
        a.Dispose();
    }

    public virtual void TestHighlight()
    {
        Input[] keys = new Input[] { new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz")) };

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        suggester.Build(new InputArrayIterator(keys));
        IList<LookupResult> results = suggester.DoLookup("penn", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>penn</b>y saved is a <b>penn</b>y earned", results[0].HighlightKey);
        suggester.Dispose();
        a.Dispose();
    }

    public virtual void TestHighlightCaseChange()
    {
        Input[] keys = new Input[] { new Input("a Penny saved is a penny earned", 10, new BytesRef("foobaz")) };

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, true);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        suggester.Build(new InputArrayIterator(keys));
        IList<LookupResult> results = suggester.DoLookup("penn", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a Penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>Penn</b>y saved is a <b>penn</b>y earned", results[0].HighlightKey);
        suggester.Dispose();

        // Try again, but overriding addPrefixMatch to highlight
        // the entire hit:
        suggester = new AnonymousAnalyzingInfixSuggester1(a);
        suggester.Build(new InputArrayIterator(keys));
        results = suggester.DoLookup("penn", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a Penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>Penny</b> saved is a <b>penny</b> earned", results[0].HighlightKey);
        suggester.Dispose();
        a.Dispose();
    }

    private sealed class AnonymousAnalyzingInfixSuggester1(Analyzer a) : AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false)
    {
        protected internal override void AddPrefixMatch(StringBuilder sb, string surface, string analyzed, string prefixToken)
        {
            sb.Append("<b>");
            sb.Append(surface);
            sb.Append("</b>");
        }
    }

    public virtual void TestDoubleClose()
    {
        Input[] keys = new Input[] { new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz")) };

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        suggester.Build(new InputArrayIterator(keys));
        suggester.Dispose();
        suggester.Dispose();
        a.Dispose();
    }

    public virtual void TestSuggestStopFilter()
    {
        CharArraySet stopWords = StopFilter.MakeStopSet("a");
        Analyzer indexAnalyzer = new AnonymousAnalyzer(stopWords);

        Analyzer queryAnalyzer = new AnonymousAnalyzer1(stopWords);

        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), indexAnalyzer, queryAnalyzer, 3, false);

        Input[] keys = new Input[] { new Input("a bob for apples", 10, new BytesRef("foobaz")) };

        suggester.Build(new InputArrayIterator(keys));
        IList<LookupResult> results = suggester.DoLookup("a", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a bob for apples", results[0].Key);
        AssertEquals("a bob for <b>a</b>pples", results[0].HighlightKey);
        suggester.Dispose();
        IOUtils.Dispose(suggester, indexAnalyzer, queryAnalyzer);
    }

    private sealed class AnonymousAnalyzer(CharArraySet stopWords) : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokens = new MockTokenizer();
            return new TokenStreamComponents(tokens, new StopFilter(tokens, stopWords));
        }
    }

    private sealed class AnonymousAnalyzer1(CharArraySet stopWords) : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            MockTokenizer tokens = new MockTokenizer();
            return new TokenStreamComponents(tokens, new SuggestStopFilter(tokens, stopWords));
        }
    }

    public virtual void TestEmptyAtStart()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        suggester.Build(new InputArrayIterator(new Input[0]));
        suggester.Add(new BytesRef("a penny saved is a penny earned"), null, 10, new BytesRef("foobaz"));
        suggester.Add(new BytesRef("lend me your ear"), null, 8, new BytesRef("foobar"));
        suggester.Refresh();
        IList<LookupResult> results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(2, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        AssertEquals("lend me your ear", results[1].Key);
        AssertEquals("lend me your <b>ear</b>", results[1].HighlightKey);
        AssertEquals(8, results[1].Value);
        AssertEquals(new BytesRef("foobar"), results[1].Payload);

        results = suggester.DoLookup("ear ", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("lend me your ear", results[0].Key);
        AssertEquals("lend me your <b>ear</b>", results[0].HighlightKey);
        AssertEquals(8, results[0].Value);
        AssertEquals(new BytesRef("foobar"), results[0].Payload);

        results = suggester.DoLookup("pen", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>pen</b>ny saved is a <b>pen</b>ny earned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        results = suggester.DoLookup("p", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>p</b>enny saved is a <b>p</b>enny earned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        suggester.Dispose();
        a.Dispose();
    }

    public virtual void TestBothExactAndPrefix()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        suggester.Build(new InputArrayIterator(new Input[0]));
        suggester.Add(new BytesRef("the pen is pretty"), null, 10, new BytesRef("foobaz"));
        suggester.Refresh();

        IList<LookupResult> results = suggester.DoLookup("pen p", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("the pen is pretty", results[0].Key);
        AssertEquals("the <b>pen</b> is <b>p</b>retty", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);
        suggester.Dispose();
        a.Dispose();
    }

    private static string RandomText()
    {
        int numWords = TestUtil.NextInt(Random(), 1, 4);

        StringBuilder b = new StringBuilder();
        for (int i = 0; i < numWords; i++)
        {
            if (i > 0)
            {
                b.Append(' ');
            }

            b.Append(TestUtil.RandomSimpleString(Random(), 1, 10));
        }

        return b.ToString();
    }

    private class Update
    {
        internal long weight;
        internal int index;
    }

    private class LookupThread : ThreadWrapper
    {
        private readonly AnalyzingInfixSuggester suggester;
        private volatile bool stop;

        public LookupThread(AnalyzingInfixSuggester suggester)
        {
            this.suggester = suggester;
        }

        public virtual void Finish()
        {
            stop = true;
            this.Join();
        }

        public override void Run()
        {
            while (stop == false)
            {
                string query = RandomText();
                int topN = TestUtil.NextInt(Random(), 1, 100);
                bool allTermsRequired = Random().NextBoolean();
                bool doHilite = Random().NextBoolean();
                // We don't verify the results; just doing
                // simultaneous lookups while adding/updating to
                // see if there are any thread hazards:
                try
                {
                    suggester.DoLookup(query, topN, allTermsRequired, doHilite);
                }
                catch (IOException ioe)
                {
                    throw new Exception(ioe.Message, ioe);
                }
            }
        }
    }

    public virtual void TestRandomNRT()
    {
        FileSystemInfo tempDir = CreateTempDir("AnalyzingInfixSuggesterTest");
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        int minPrefixChars = Random().NextInt(7);
        if (Verbose)
        {
            JavaSystem.Out.Println("  minPrefixChars=" + minPrefixChars);
        }

        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, minPrefixChars, false);

        // Initial suggester built with nothing:
        suggester.Build(new InputArrayIterator(new Input[0]));

        LookupThread lookupThread = new LookupThread(suggester);
        lookupThread.Start();

        int iters = AtLeast(100);
        int visibleUpto = 0;

        HashSet<long> usedWeights = new HashSet<long>();
        HashSet<string> usedKeys = new HashSet<string>();

        IList<Input> inputs = new List<Input>();
        IList<Update> pendingUpdates = new List<Update>();

        for (int iter = 0; iter < iters; iter++)
        {
            string text;
            while (true)
            {
                text = RandomText();
                if (usedKeys.Contains(text) == false)
                {
                    usedKeys.Add(text);
                    break;
                }
            }

            // Carefully pick a weight we never used, to sidestep
            // tie-break problems:
            long weight;
            while (true)
            {
                weight = Random().NextInt(10 * iters);
                if (usedWeights.Contains(weight) == false)
                {
                    usedWeights.Add(weight);
                    break;
                }
            }

            if (inputs.Count > 0 && Random().NextInt(4) == 1)
            {
                // Update an existing suggestion
                Update update = new Update();
                update.index = Random().NextInt(inputs.Count);
                update.weight = weight;
                Input input = inputs[update.index];
                pendingUpdates.Add(update);
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: iter=" + iter + " update input=" + input.term.Utf8ToString() + "/" + weight);
                }

                suggester.Update(input.term, null, weight, input.term);
            }
            else
            {
                // Add a new suggestion
                inputs.Add(new Input(text, weight, new BytesRef(text)));
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: iter=" + iter + " add input=" + text + "/" + weight);
                }

                BytesRef br = new BytesRef(text);
                suggester.Add(br, null, weight, br);
            }

            if (Random().NextInt(15) == 7)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: now refresh suggester");
                }

                suggester.Refresh();
                visibleUpto = inputs.Count;
                foreach (Update update in pendingUpdates)
                {
                    Input oldInput = inputs[update.index];
                    Input newInput = new Input(oldInput.term, update.weight, oldInput.payload);
                    inputs[update.index] = newInput;
                }

                pendingUpdates.Clear();
            }

            if (Random().NextInt(50) == 7)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: now close/reopen suggester");
                }

                lookupThread.Finish();
                suggester.Dispose();
                suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, minPrefixChars, false);
                lookupThread = new LookupThread(suggester);
                lookupThread.Start();

                visibleUpto = inputs.Count;
                foreach (Update update in pendingUpdates)
                {
                    Input oldInput = inputs[update.index];
                    Input newInput = new Input(oldInput.term, update.weight, oldInput.payload);
                    inputs[update.index] = newInput;
                }

                pendingUpdates.Clear();
            }

            if (visibleUpto > 0)
            {
                string query = RandomText();
                bool lastPrefix = Random().NextInt(5) != 1;
                if (lastPrefix == false)
                {
                    query += " ";
                }

                string[] queryTerms = Regex.Split(query, @"\s").Reverse().SkipWhile(s => s.Length == 0).Reverse().ToArray();
                bool allTermsRequired = Random().NextInt(10) == 7;
                bool doHilite = Random().NextBoolean();

                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: lookup \"" + query + "\" allTermsRequired=" + JavaText.Format(allTermsRequired) + " doHilite=" + JavaText.Format(doHilite));
                }

                // Stupid slow but hopefully correct matching:
                IList<Input> expected = new List<Input>();
                for (int i = 0; i < visibleUpto; i++)
                {
                    Input input = inputs[i];
                    string[] inputTerms = Regex.Split(input.term.Utf8ToString(), @"\s").Reverse().SkipWhile(s => s.Length == 0).Reverse().ToArray();
                    bool match = false;
                    for (int j = 0; j < queryTerms.Length; j++)
                    {
                        if (j < queryTerms.Length - 1 || lastPrefix == false)
                        {
                            // Exact match
                            for (int k = 0; k < inputTerms.Length; k++)
                            {
                                if (inputTerms[k].Equals(queryTerms[j]))
                                {
                                    match = true;
                                    break;
                                }
                            }
                        }
                        else
                        {
                            // Prefix match
                            for (int k = 0; k < inputTerms.Length; k++)
                            {
                                if (inputTerms[k].StartsWith(queryTerms[j], StringComparison.Ordinal))
                                {
                                    match = true;
                                    break;
                                }
                            }
                        }

                        if (match)
                        {
                            if (allTermsRequired == false)
                            {
                                // At least one query term does match:
                                break;
                            }

                            match = false;
                        }
                        else if (allTermsRequired)
                        {
                            // At least one query term does not match:
                            break;
                        }
                    }

                    if (match)
                    {
                        if (doHilite)
                        {
                            expected.Add(new Input(Hilite(lastPrefix, inputTerms, queryTerms), input.v, input.term));
                        }
                        else
                        {
                            expected.Add(input);
                        }
                    }
                }

                Collections.Sort(expected, Comparer<Input>.Create((a1, b) =>
                {
                    if (a1.v > b.v)
                    {
                        return -1;
                    }
                    else if (a1.v < b.v)
                    {
                        return 1;
                    }
                    else
                    {
                        return 0;
                    }
                }));

                if (expected.IsEmpty() == false)
                {
                    int topN = TestUtil.NextInt(Random(), 1, expected.Count);

                    IList<LookupResult> actual = suggester.DoLookup(query, topN, allTermsRequired, doHilite);

                    int expectedCount = Math.Min(topN, expected.Count);

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  expected:");
                        for (int i = 0; i < expectedCount; i++)
                        {
                            Input x = expected[i];
                            JavaSystem.Out.Println("    " + x.term.Utf8ToString() + "/" + x.v);
                        }

                        JavaSystem.Out.Println("  actual:");
                        foreach (LookupResult result in actual)
                        {
                            JavaSystem.Out.Println("    " + result);
                        }
                    }

                    AssertEquals(expectedCount, actual.Count);
                    for (int i = 0; i < expectedCount; i++)
                    {
                        if (doHilite)
                        {
                            AssertEquals(expected[i].term.Utf8ToString(), actual[i].HighlightKey);
                        }
                        else
                        {
                            AssertEquals(expected[i].term.Utf8ToString(), actual[i].Key);
                        }

                        AssertEquals(expected[i].v, actual[i].Value);
                        AssertEquals(expected[i].payload, actual[i].Payload);
                    }
                }
                else
                {
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  no expected matches");
                    }
                }
            }
        }

        lookupThread.Finish();
        suggester.Dispose();
        a.Dispose();
    }

    private static string Hilite(bool lastPrefix, string[] inputTerms, string[] queryTerms)
    {
        // Stupid slow but hopefully correct highlighter:
        // System.out.println("hilite: lastPrefix=" + lastPrefix + " inputTerms=" +
        // Arrays.toString(inputTerms) + " queryTerms=" + Arrays.toString(queryTerms));
        StringBuilder b = new StringBuilder();
        for (int i = 0; i < inputTerms.Length; i++)
        {
            if (i > 0)
            {
                b.Append(' ');
            }

            string inputTerm = inputTerms[i];
            // System.out.println("  inputTerm=" + inputTerm);
            bool matched = false;
            for (int j = 0; j < queryTerms.Length; j++)
            {
                string queryTerm = queryTerms[j];
                // System.out.println("    queryTerm=" + queryTerm);
                if (j < queryTerms.Length - 1 || lastPrefix == false)
                {
                    // System.out.println("      check exact");
                    if (inputTerm.Equals(queryTerm))
                    {
                        b.Append("<b>");
                        b.Append(inputTerm);
                        b.Append("</b>");
                        matched = true;
                        break;
                    }
                }
                else if (inputTerm.StartsWith(queryTerm, StringComparison.Ordinal))
                {
                    b.Append("<b>");
                    b.Append(queryTerm);
                    b.Append("</b>");
                    b.Append(inputTerm.Substring(queryTerm.Length));
                    matched = true;
                    break;
                }
            }

            if (matched == false)
            {
                b.Append(inputTerm);
            }
        }

        return b.ToString();
    }

    public virtual void TestBasicNRT()
    {
        Input[] keys = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar")) };

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        suggester.Build(new InputArrayIterator(keys));

        IList<LookupResult> results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("lend me your ear", results[0].Key);
        AssertEquals("lend me your <b>ear</b>", results[0].HighlightKey);
        AssertEquals(8, results[0].Value);
        AssertEquals(new BytesRef("foobar"), results[0].Payload);

        // Add a new suggestion:
        suggester.Add(new BytesRef("a penny saved is a penny earned"), null, 10, new BytesRef("foobaz"));

        // Must refresh to see any newly added suggestions:
        suggester.Refresh();

        results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(2, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        AssertEquals("lend me your ear", results[1].Key);
        AssertEquals("lend me your <b>ear</b>", results[1].HighlightKey);
        AssertEquals(8, results[1].Value);
        AssertEquals(new BytesRef("foobar"), results[1].Payload);

        results = suggester.DoLookup("ear ", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("lend me your ear", results[0].Key);
        AssertEquals("lend me your <b>ear</b>", results[0].HighlightKey);
        AssertEquals(8, results[0].Value);
        AssertEquals(new BytesRef("foobar"), results[0].Payload);

        results = suggester.DoLookup("pen", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>pen</b>ny saved is a <b>pen</b>ny earned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        results = suggester.DoLookup("p", 10, true, true);
        AssertEquals(1, results.Count);
        AssertEquals("a penny saved is a penny earned", results[0].Key);
        AssertEquals("a <b>p</b>enny saved is a <b>p</b>enny earned", results[0].HighlightKey);
        AssertEquals(10, results[0].Value);
        AssertEquals(new BytesRef("foobaz"), results[0].Payload);

        // Change the weight:
        suggester.Update(new BytesRef("lend me your ear"), null, 12, new BytesRef("foobox"));

        // Must refresh to see any newly added suggestions:
        suggester.Refresh();

        results = suggester.DoLookup("ear", 10, true, true);
        AssertEquals(2, results.Count);
        AssertEquals("lend me your ear", results[0].Key);
        AssertEquals("lend me your <b>ear</b>", results[0].HighlightKey);
        AssertEquals(12, results[0].Value);
        AssertEquals(new BytesRef("foobox"), results[0].Payload);
        AssertEquals("a penny saved is a penny earned", results[1].Key);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", results[1].HighlightKey);
        AssertEquals(10, results[1].Value);
        AssertEquals(new BytesRef("foobaz"), results[1].Payload);
        suggester.Dispose();
        a.Dispose();
    }

    public virtual void TestNRTWithParallelAdds()
    {
        string[] keys = new string[] { "python", "java", "c", "scala", "ruby", "clojure", "erlang", "go", "swift", "lisp" };
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        FileSystemInfo tempDir = CreateTempDir("AIS_NRT_PERSIST_TEST");
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
        ThreadWrapper[] multiAddThreads = new ThreadWrapper[10];
        // Cannot call refresh on an suggester when no docs are added to the index
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () =>
        {
            suggester.Refresh();
        });

        for (int i = 0; i < 10; i++)
        {
            multiAddThreads[i] = new ThreadWrapper(new IndexDocument(suggester, keys[i]).Run);
        }

        for (int i = 0; i < 10; i++)
        {
            multiAddThreads[i].Start();
        }
        // Make sure all threads have completed indexing
        for (int i = 0; i < 10; i++)
        {
            multiAddThreads[i].Join();
        }

        suggester.Refresh();
        IList<LookupResult> results = suggester.DoLookup("python", 10, true, false);
        AssertEquals(1, results.Count);
        AssertEquals("python", results[0].Key);

        // Test if the index is getting persisted correctly and can be reopened.
        suggester.Commit();
        suggester.Dispose();

        AnalyzingInfixSuggester suggester2 = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
        results = suggester2.DoLookup("python", 10, true, false);
        AssertEquals(1, results.Count);
        AssertEquals("python", results[0].Key);

        suggester2.Dispose();
        a.Dispose();
    }

    private class IndexDocument
    {
        internal AnalyzingInfixSuggester suggester;
        internal string key;

        internal IndexDocument(AnalyzingInfixSuggester suggester, string key)
        {
            this.suggester = suggester;
            this.key = key;
        }

        public virtual void Run()
        {
            try
            {
                suggester.Add(new BytesRef(key), null, 10, null);
            }
            catch (IOException e)
            {
                throw new IOException("Could not build suggest dictionary correctly", e);
            }
        }
    }

    private HashSet<BytesRef> AsSet(params string[] values)
    {
        HashSet<BytesRef> result = new HashSet<BytesRef>();
        foreach (string value in values)
        {
            result.Add(new BytesRef(value));
        }

        return result;
    }

    private HashSet<BytesRef> AsSet(params byte[][] values)
    {
        HashSet<BytesRef> result = new HashSet<BytesRef>();
        foreach (byte[] value in values)
        {
            result.Add(new BytesRef(value));
        }

        return result;
    }

    // LUCENE-5528 and LUCENE-6464
    public virtual void TestBasicContext()
    {
        Input[] keys = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar"), AsSet("foo", "bar")), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz"), AsSet("foo", "baz")) };

        FileSystemInfo tempDir = CreateTempDir("analyzingInfixContext");

        for (int iter = 0; iter < 2; iter++)
        {
            AnalyzingInfixSuggester suggester;
            Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
            if (iter == 0)
            {
                suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
                suggester.Build(new InputArrayIterator(keys));
            }
            else
            {
                // Test again, after close/reopen:
                suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
            }

            // No context provided, all results returned
            IList<LookupResult> results = suggester.DoLookup("ear", 10, true, true);
            AssertEquals(2, results.Count);
            LookupResult result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

            result = results[1];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

            // Both have "foo" context:
            results = suggester.DoLookup("ear", AsSet("foo"), 10, true, true);
            AssertEquals(2, results.Count);

            result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

            result = results[1];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

            // Only one has "bar" context:
            results = suggester.DoLookup("ear", AsSet("bar"), 10, true, true);
            AssertEquals(1, results.Count);

            result = results[0];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

            // None do not have "foo" context:
            Dictionary<BytesRef, Occur> contextInfo = new Dictionary<BytesRef, Occur>();
            contextInfo.Put(new BytesRef("foo"), Occur.MustNot);
            results = suggester.DoLookup("ear", contextInfo, 10, true, true);
            AssertEquals(0, results.Count);

            // Only one does not have "bar" context:
            contextInfo.Clear();
            contextInfo.Put(new BytesRef("bar"), Occur.MustNot);
            results = suggester.DoLookup("ear", contextInfo, 10, true, true);
            AssertEquals(1, results.Count);

            result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

            // Both have "foo" or "bar" context:
            results = suggester.DoLookup("ear", AsSet("foo", "bar"), 10, true, true);
            AssertEquals(2, results.Count);

            result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

            result = results[1];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

            // Both have "bar" or "baz" context:
            results = suggester.DoLookup("ear", AsSet("bar", "baz"), 10, true, true);
            AssertEquals(2, results.Count);

            result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

            result = results[1];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

            // Only one has "foo" and "bar" context:
            contextInfo.Clear();
            contextInfo.Put(new BytesRef("foo"), Occur.Must);
            contextInfo.Put(new BytesRef("bar"), Occur.Must);
            results = suggester.DoLookup("ear", contextInfo, 10, true, true);
            AssertEquals(1, results.Count);

            result = results[0];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

            // None have "bar" and "baz" context:
            contextInfo.Clear();
            contextInfo.Put(new BytesRef("bar"), Occur.Must);
            contextInfo.Put(new BytesRef("baz"), Occur.Must);
            results = suggester.DoLookup("ear", contextInfo, 10, true, true);
            AssertEquals(0, results.Count);

            // None do not have "foo" and do not have "bar" context:
            contextInfo.Clear();
            contextInfo.Put(new BytesRef("foo"), Occur.MustNot);
            contextInfo.Put(new BytesRef("bar"), Occur.MustNot);
            results = suggester.DoLookup("ear", contextInfo, 10, true, true);
            AssertEquals(0, results.Count);

            // Both do not have "bar" and do not have "baz" context:
            contextInfo.Clear();
            contextInfo.Put(new BytesRef("bar"), Occur.MustNot);
            contextInfo.Put(new BytesRef("baz"), Occur.MustNot);
            results = suggester.DoLookup("ear", AsSet("bar", "baz"), 10, true, true);
            AssertEquals(2, results.Count);

            result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

            result = results[1];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

            // Only one has "foo" and does not have "bar" context:
            contextInfo.Clear();
            contextInfo.Put(new BytesRef("foo"), Occur.Must);
            contextInfo.Put(new BytesRef("bar"), Occur.MustNot);
            results = suggester.DoLookup("ear", contextInfo, 10, true, true);
            AssertEquals(1, results.Count);

            result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
            AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

            // LUCENE-6464 Using the advanced context filtering by query.
            // Note that this is just a sanity test as all the above tests run through the filter by query
            // method
            BooleanQuery.Builder query = new BooleanQuery.Builder();
            suggester.AddContextToQuery(query, new BytesRef("foo"), Occur.Must);
            suggester.AddContextToQuery(query, new BytesRef("bar"), Occur.MustNot);
            results = suggester.DoLookup("ear", query.Build(), 10, true, true);
            AssertEquals(1, results.Count);

            suggester.Dispose();
            a.Dispose();
        }
    }

    public virtual void TestAddPrefixMatch()
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        Directory dir = NewDirectory();
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(dir, a);

        AssertEquals("<b>Sol</b>r", PfmToString(suggester, "Solr", "Sol"));
        AssertEquals("<b>Solr</b>", PfmToString(suggester, "Solr", "Solr"));

        // Test SOLR-6085 - the analyzed tokens match due to ss->ß normalization
        AssertEquals("<b>daß</b>", PfmToString(suggester, "daß", "dass"));

        dir.Dispose();
        suggester.Dispose();
        a.Dispose();
    }

    private string PfmToString(AnalyzingInfixSuggester suggester, string surface, string prefix)
    {
        StringBuilder sb = new StringBuilder();
        suggester.AddPrefixMatch(sb, surface, "", prefix);
        return sb.ToString();
    }

    public virtual void TestBinaryContext()
    {
        byte[] context1 = new byte[4];
        byte[] context2 = new byte[5];
        byte[] context3 = new byte[1];
        context3[0] = (byte)0xff;

        Input[] keys = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar"), AsSet(context1, context2)), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz"), AsSet(context1, context3)) };

        FileSystemInfo tempDir = CreateTempDir("analyzingInfixContext");

        for (int iter = 0; iter < 2; iter++)
        {
            AnalyzingInfixSuggester suggester;
            Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
            if (iter == 0)
            {
                suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
                suggester.Build(new InputArrayIterator(keys));
            }
            else
            {
                // Test again, after close/reopen:
                suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
            }

            // Both have context1:
            IList<LookupResult> results = suggester.DoLookup("ear", AsSet(context1), 10, true, true);
            AssertEquals(2, results.Count);

            LookupResult result = results[0];
            AssertEquals("a penny saved is a penny earned", result.Key);
            AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
            AssertEquals(10, result.Value);
            AssertEquals(new BytesRef("foobaz"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef(context1)));
            AssertTrue(result.Contexts.Contains(new BytesRef(context3)));

            result = results[1];
            AssertEquals("lend me your ear", result.Key);
            AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
            AssertEquals(8, result.Value);
            AssertEquals(new BytesRef("foobar"), result.Payload);
            AssertNotNull(result.Contexts);
            AssertEquals(2, result.Contexts.Count);
            AssertTrue(result.Contexts.Contains(new BytesRef(context1)));
            AssertTrue(result.Contexts.Contains(new BytesRef(context2)));

            suggester.Dispose();
            a.Dispose();
        }
    }

    public virtual void TestContextNotAllTermsRequired()
    {
        Input[] keys = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar"), AsSet("foo", "bar")), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz"), AsSet("foo", "baz")) };
        FileSystemInfo tempDir = CreateTempDir("analyzingInfixContext");

        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false);
        suggester.Build(new InputArrayIterator(keys));

        // No context provided, all results returned
        IList<LookupResult> results = suggester.DoLookup("ear", 10, false, true);
        AssertEquals(2, results.Count);
        LookupResult result = results[0];
        AssertEquals("a penny saved is a penny earned", result.Key);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
        AssertEquals(10, result.Value);
        AssertEquals(new BytesRef("foobaz"), result.Payload);
        AssertNotNull(result.Contexts);
        AssertEquals(2, result.Contexts.Count);
        AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
        AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

        result = results[1];
        AssertEquals("lend me your ear", result.Key);
        AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
        AssertEquals(8, result.Value);
        AssertEquals(new BytesRef("foobar"), result.Payload);
        AssertNotNull(result.Contexts);
        AssertEquals(2, result.Contexts.Count);
        AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
        AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

        // Both have "foo" context:
        results = suggester.DoLookup("ear", AsSet("foo"), 10, false, true);
        AssertEquals(2, results.Count);

        result = results[0];
        AssertEquals("a penny saved is a penny earned", result.Key);
        AssertEquals("a penny saved is a penny <b>ear</b>ned", result.HighlightKey);
        AssertEquals(10, result.Value);
        AssertEquals(new BytesRef("foobaz"), result.Payload);
        AssertNotNull(result.Contexts);
        AssertEquals(2, result.Contexts.Count);
        AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
        AssertTrue(result.Contexts.Contains(new BytesRef("baz")));

        result = results[1];
        AssertEquals("lend me your ear", result.Key);
        AssertEquals("lend me your <b>ear</b>", result.HighlightKey);
        AssertEquals(8, result.Value);
        AssertEquals(new BytesRef("foobar"), result.Payload);
        AssertNotNull(result.Contexts);
        AssertEquals(2, result.Contexts.Count);
        AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
        AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

        // Only one has "foo" context and len
        results = suggester.DoLookup("len", AsSet("foo"), 10, false, true);
        AssertEquals(1, results.Count);

        result = results[0];
        AssertEquals("lend me your ear", result.Key);
        AssertEquals("<b>len</b>d me your ear", result.HighlightKey);
        AssertEquals(8, result.Value);
        AssertEquals(new BytesRef("foobar"), result.Payload);
        AssertNotNull(result.Contexts);
        AssertEquals(2, result.Contexts.Count);
        AssertTrue(result.Contexts.Contains(new BytesRef("foo")));
        AssertTrue(result.Contexts.Contains(new BytesRef("bar")));

        suggester.Dispose();
    }

    private sealed class MyAnalyzingInfixSuggester : AnalyzingInfixSuggester
    {
        public MyAnalyzingInfixSuggester(Directory dir, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int minPrefixChars, bool commitOnBuild, bool allTermsRequired, bool highlight, bool closeIndexWriterOnBuild) : base(dir, indexAnalyzer, queryAnalyzer, minPrefixChars, commitOnBuild, allTermsRequired, highlight, closeIndexWriterOnBuild)
        {
        }

        public IndexWriter IndexWriter => writer;

        public SearcherManager SearcherManager => searcherMgr;
    }

    public virtual void TestCloseIndexWriterOnBuild()
    {
        // After build(), when closeIndexWriterOnBuild = true:
        // * The IndexWriter should be null
        // * The SearcherManager should be non-null
        // * SearcherManager's IndexWriter reference should be closed
        //   (as evidenced by maybeRefreshBlocking() throwing AlreadyClosedException)
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);
        FileSystemInfo tempDir = CreateTempDir("analyzingInfixContext");
        MyAnalyzingInfixSuggester suggester = new MyAnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false, AnalyzingInfixSuggester.DefaultAllTermsRequired, AnalyzingInfixSuggester.DefaultHighlight, true);
        suggester.Build(new InputArrayIterator(sharedInputs));
        AssertNull(suggester.IndexWriter);
        AssertNotNull(suggester.SearcherManager);
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => suggester.SearcherManager.MaybeRefreshBlocking());

        suggester.Dispose();

        // After instantiating from an already-built suggester dir:
        // * The IndexWriter should be null
        // * The SearcherManager should be non-null
        MyAnalyzingInfixSuggester suggester2 = new MyAnalyzingInfixSuggester(NewFSDirectory(tempDir), a, a, 3, false, AnalyzingInfixSuggester.DefaultAllTermsRequired, AnalyzingInfixSuggester.DefaultHighlight, true);
        AssertNull(suggester2.IndexWriter);
        AssertNotNull(suggester2.SearcherManager);

        suggester2.Dispose();
        a.Dispose();
    }

    public virtual void TestCommitAfterBuild()
    {
        PerformOperationWithAllOptionCombinations(suggester =>
        {
            suggester.Build(new InputArrayIterator(sharedInputs));
            suggester.Commit();
        });
    }

    public virtual void TestRefreshAfterBuild()
    {
        PerformOperationWithAllOptionCombinations(suggester =>
        {
            suggester.Build(new InputArrayIterator(sharedInputs));
            suggester.Refresh();
        });
    }

    public virtual void TestDisallowCommitBeforeBuild()
    {
        PerformOperationWithAllOptionCombinations(suggester => ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), suggester.Commit));
    }

    public virtual void TestDisallowRefreshBeforeBuild()
    {
        PerformOperationWithAllOptionCombinations(suggester => ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), suggester.Refresh));
    }

    private Input[] sharedInputs = new Input[] { new Input("lend me your ear", 8, new BytesRef("foobar")), new Input("a penny saved is a penny earned", 10, new BytesRef("foobaz")) };

    private delegate void SuggesterOperation(AnalyzingInfixSuggester suggester);

    /// <summary>
    /// Perform the given operation on suggesters constructed with all combinations of options
    /// commitOnBuild and closeIndexWriterOnBuild, including defaults.
    /// </summary>
    private void PerformOperationWithAllOptionCombinations(SuggesterOperation operation)
    {
        Analyzer a = new MockAnalyzer(Random(), MockTokenizer.Whitespace, false);

        AnalyzingInfixSuggester suggester = new AnalyzingInfixSuggester(NewDirectory(), a);
        operation(suggester);
        suggester.Dispose();

        suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false);
        operation(suggester);
        suggester.Dispose();

        suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, true);
        operation(suggester);
        suggester.Dispose();

        suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, true, AnalyzingInfixSuggester.DefaultAllTermsRequired, AnalyzingInfixSuggester.DefaultHighlight, true);
        operation(suggester);
        suggester.Dispose();

        suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, true, AnalyzingInfixSuggester.DefaultAllTermsRequired, AnalyzingInfixSuggester.DefaultHighlight, false);
        operation(suggester);
        suggester.Dispose();

        suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false, AnalyzingInfixSuggester.DefaultAllTermsRequired, AnalyzingInfixSuggester.DefaultHighlight, true);
        operation(suggester);
        suggester.Dispose();

        suggester = new AnalyzingInfixSuggester(NewDirectory(), a, a, 3, false, AnalyzingInfixSuggester.DefaultAllTermsRequired, AnalyzingInfixSuggester.DefaultHighlight, false);
        operation(suggester);
        suggester.Dispose();

        a.Dispose();
    }
}
