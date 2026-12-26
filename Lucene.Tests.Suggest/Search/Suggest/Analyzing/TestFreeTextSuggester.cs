using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using LookupResult = Lucene.Search.Suggest.Lookup.LookupResult;

namespace Lucene.Search.Suggest.Analyzing;

public class TestFreeTextSuggester : LuceneTestCase
{
    public virtual void TestBasic()
    {
        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("foo bar baz blah", 50), new Input("boo foo bar foo bee", 20));

        Analyzer a = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(a, a, 2, (byte)0x20);
        sug.Build(new InputArrayIterator(keys));
        AssertEquals(2, sug.Count);

        for (int i = 0; i < 2; i++)
        {
            // Uses bigram model and unigram backoff:
            AssertEquals("foo bar/0.67 foo bee/0.33 baz/0.04 blah/0.04 boo/0.04", ToString(sug.DoLookup("foo b", 10)));

            // Uses only bigram model:
            AssertEquals("foo bar/0.67 foo bee/0.33", ToString(sug.DoLookup("foo ", 10)));

            // Uses only unigram model:
            AssertEquals("foo/0.33", ToString(sug.DoLookup("foo", 10)));

            // Uses only unigram model:
            AssertEquals("bar/0.22 baz/0.11 bee/0.11 blah/0.11 boo/0.11", ToString(sug.DoLookup("b", 10)));

            // Try again after save/load:
            FileSystemInfo tmpDir = CreateTempDir("FreeTextSuggesterTest");

            FileSystemInfo path = tmpDir.Resolve("suggester");

            Stream os = Files.NewOutputStream(path);
            sug.Store(os);
            os.Dispose();

            Stream @is = Files.NewInputStream(path);
            sug = new FreeTextSuggester(a, a, 2, (byte)0x20);
            sug.Load(@is);
            @is.Dispose();
            AssertEquals(2, sug.Count);
        }

        a.Dispose();
    }

    public virtual void TestLookupsDuringReBuild()
    {
        Analyzer a = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(a, a, 2, (byte)0x20);
        SuggestRebuildTestUtil.TestLookupsDuringReBuild(sug, Arrays.AsList(new Input("foo bar baz blah", 50)), s =>
        {
            AssertEquals(1, s.Count);
            IList<LookupResult> result = s.DoLookup("foo ", true, 5);
            AssertEquals(1, result.Count);
            AssertEquals("foo bar", result[0].Key.ToString());
        }, Arrays.AsList(new Input("boo foo bar foo bee", 20)), s =>
        {
            AssertEquals(2, s.Count);
            IList<LookupResult> result = s.DoLookup("foo ", true, 5);
            AssertEquals(2, result.Count);
            AssertEquals("foo bar", result[0].Key.ToString());
            AssertEquals("foo bee", result[1].Key.ToString());
        });
        a.Dispose();
    }

    public virtual void TestIllegalByteDuringBuild()
    {
        // Default separator is INFORMATION SEPARATOR TWO
        // (0x1e), so no input token is allowed to contain it
        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("foo\u001ebar baz", 50));
        Analyzer analyzer = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(analyzer);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            sug.Build(new InputArrayIterator(keys));
        });

        analyzer.Dispose();
    }

    public virtual void TestIllegalByteDuringQuery()
    {
        // Default separator is INFORMATION SEPARATOR TWO
        // (0x1e), so no input token is allowed to contain it
        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("foo bar baz", 50));
        Analyzer analyzer = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(analyzer);
        sug.Build(new InputArrayIterator(keys));

        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            sug.DoLookup("foo\u001eb", 10);
        });

        analyzer.Dispose();
    }

    [Fact(Skip = "Disabled in Java")]
    public virtual void TestWiki()
    {
        LineFileDocs lfd = new LineFileDocs(null, "/lucenedata/enwiki/enwiki-20120502-lines-1k.txt");
        // Skip header:
        lfd.NextDoc();
        Analyzer analyzer = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(analyzer);
        sug.Build(new AnonymousInputIterator(lfd));
        if (Verbose)
        {
            JavaSystem.Out.Println(sug.RamBytesUsed + " bytes");

            IList<LookupResult> results = sug.DoLookup("general r", 10);
            JavaSystem.Out.Println("results:");
            foreach (LookupResult result in results)
            {
                JavaSystem.Out.Println("  " + result);
            }
        }

        analyzer.Dispose();
        lfd.Dispose();
    }

    private sealed class AnonymousInputIterator(LineFileDocs lfd) : IInputIterator
    {
        private int count;

        public long Weight()
        {
            return 1;
        }

        public BytesRef Next()
        {
            Document doc;
            try
            {
                doc = lfd.NextDoc();
            }
            catch (IOException ioe)
            {
                throw new Exception(ioe.Message, ioe);
            }

            if (doc == null)
            {
                return null;
            }

            if (count++ == 10000)
            {
                return null;
            }

            return new BytesRef(doc.Get("body"));
        }

        public BytesRef Payload()
        {
            return null;
        }

        public bool HasPayloads()
        {
            return false;
        }

        public HashSet<BytesRef> Contexts()
        {
            return null;
        }

        public bool HasContexts()
        {
            return false;
        }
    }

    // Make sure you can suggest based only on unigram model:
    public virtual void TestUnigrams()
    {
        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("foo bar baz blah boo foo bar foo bee", 50));

        Analyzer a = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(a, a, 1, (byte)0x20);
        sug.Build(new InputArrayIterator(keys));
        // Sorts first by count, descending, second by term, ascending
        AssertEquals("bar/0.22 baz/0.11 bee/0.11 blah/0.11 boo/0.11", ToString(sug.DoLookup("b", 10)));
        a.Dispose();
    }

    // Make sure the last token is not duplicated
    public virtual void TestNoDupsAcrossGrams()
    {
        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("foo bar bar bar bar", 50));
        Analyzer a = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(a, a, 2, (byte)0x20);
        sug.Build(new InputArrayIterator(keys));
        AssertEquals("foo bar/1.00", ToString(sug.DoLookup("foo b", 10)));
        a.Dispose();
    }

    // Lookup of just empty string produces unicode only matches:
    public virtual void TestEmptyString()
    {
        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("foo bar bar bar bar", 50));
        Analyzer a = new MockAnalyzer(Random());
        FreeTextSuggester sug = new FreeTextSuggester(a, a, 2, (byte)0x20);
        sug.Build(new InputArrayIterator(keys));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            sug.DoLookup("", 10);
        });

        a.Dispose();
    }

    // With one ending hole, ShingleFilter produces "of _" and
    // we should properly predict from that:
    public virtual void TestEndingHole()
    {
        // Just deletes "of"
        Analyzer a = new AnonymousAnalyzer();

        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("wizard of oz", 50));
        FreeTextSuggester sug = new FreeTextSuggester(a, a, 3, (byte)0x20);
        sug.Build(new InputArrayIterator(keys));
        AssertEquals("wizard _ oz/1.00", ToString(sug.DoLookup("wizard of", 10)));

        // Falls back to unigram model, with backoff 0.4 times
        // prop 0.5:
        AssertEquals("oz/0.20", ToString(sug.DoLookup("wizard o", 10)));
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer();
            CharArraySet stopSet = StopFilter.MakeStopSet("of");
            return new TokenStreamComponents(tokenizer, new StopFilter(tokenizer, stopSet));
        }
    }

    // If the number of ending holes exceeds the ngrams window
    // then there are no predictions, because ShingleFilter
    // does not produce e.g. a hole only "_ _" token:
    public virtual void TestTwoEndingHoles()
    {
        // Just deletes "of"
        Analyzer a = new AnonymousAnalyzer1();

        IEnumerable<Input> keys = TestAnalyzingSuggester.Shuffle(new Input("wizard of of oz", 50));
        FreeTextSuggester sug = new FreeTextSuggester(a, a, 3, (byte)0x20);
        sug.Build(new InputArrayIterator(keys));
        AssertEquals("", ToString(sug.DoLookup("wizard of of", 10)));
        a.Dispose();
    }

    private sealed class AnonymousAnalyzer1() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string field)
        {
            Tokenizer tokenizer = new MockTokenizer();
            CharArraySet stopSet = StopFilter.MakeStopSet("of");
            return new TokenStreamComponents(tokenizer, new StopFilter(tokenizer, stopSet));
        }
    }

    private static readonly IComparer<LookupResult> byScoreThenKey = Comparer<LookupResult>.Create((a, b) =>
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
            // Tie break by UTF16 sort order:
            return string.CompareOrdinal(a.Key, b.Key);
        }
    });

    public virtual void TestRandom()
    {
        string[] terms = new string[TestUtil.NextInt(Random(), 2, 10)];
        HashSet<string> seen = new HashSet<string>();
        while (seen.Count < terms.Length)
        {
            string token = TestUtil.RandomSimpleString(Random(), 1, 5);
            if (!seen.Contains(token))
            {
                terms[seen.Count] = token;
                seen.Add(token);
            }
        }

        Analyzer a = new MockAnalyzer(Random());

        int numDocs = AtLeast(10);
        long totTokens = 0;
        string[][] docs = new string[numDocs][];
        for (int i = 0; i < numDocs; i++)
        {
            docs[i] = new string[AtLeast(100)];
            if (Verbose)
            {
                JavaSystem.Out.Print("  doc " + i + ":");
            }

            for (int j = 0; j < docs[i].Length; j++)
            {
                docs[i][j] = GetZipfToken(terms);
                if (Verbose)
                {
                    JavaSystem.Out.Print(" " + docs[i][j]);
                }
            }

            if (Verbose)
            {
                JavaSystem.Out.Println();
            }

            totTokens += docs[i].Length;
        }

        int grams = TestUtil.NextInt(Random(), 1, 4);

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: " + terms.Length + " terms; " + numDocs + " docs; " + grams + " grams");
        }

        // Build suggester model:
        FreeTextSuggester sug = new FreeTextSuggester(a, a, grams, (byte)0x20);
        sug.Build(new AnonymousInputIterator1(docs));

        // Build inefficient but hopefully correct model:
        IList<Dictionary<string, int>> gramCounts = new List<Dictionary<string, int>>(grams);
        for (int gram = 0; gram < grams; gram++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: build model for gram=" + gram);
            }

            Dictionary<string, int> model = new Dictionary<string, int>();
            gramCounts.Add(model);
            foreach (string[] doc in docs)
            {
                for (int i = 0; i < doc.Length - gram; i++)
                {
                    StringBuilder b = new StringBuilder();
                    for (int j = i; j <= i + gram; j++)
                    {
                        if (j > i)
                        {
                            b.Append(' ');
                        }

                        b.Append(doc[j]);
                    }

                    string token = b.ToString();
                    if (!model.TryGetValue(token, out int curCount))
                    {
                        model.Put(token, 1);
                    }
                    else
                    {
                        model.Put(token, 1 + curCount);
                    }

                    if (Verbose)
                    {
                        JavaSystem.Out.Println("  add '" + token + "' -> count=" + model[token]);
                    }
                }
            }
        }

        int lookups = AtLeast(100);
        for (int iter = 0; iter < lookups; iter++)
        {
            string[] tokens = new string[TestUtil.NextInt(Random(), 1, 5)];
            for (int i = 0; i < tokens.Length; i++)
            {
                tokens[i] = GetZipfToken(terms);
            }

            // Maybe trim last token; be sure not to create the
            // empty string:
            int trimStart;
            if (tokens.Length == 1)
            {
                trimStart = 1;
            }
            else
            {
                trimStart = 0;
            }

            int trimAt = TestUtil.NextInt(Random(), trimStart, tokens[tokens.Length - 1].Length);
            tokens[tokens.Length - 1] = tokens[tokens.Length - 1].SubstringFromTo(0, trimAt);

            int num = TestUtil.NextInt(Random(), 1, 100);
            StringBuilder b = new StringBuilder();
            foreach (string token in tokens)
            {
                b.Append(' ');
                b.Append(token);
            }

            string query = b.ToString();
            query = query.Substring(1);

            if (Verbose)
            {
                JavaSystem.Out.Println("\nTEST: iter=" + iter + " query='" + query + "' num=" + num);
            }

            // Expected:
            IList<LookupResult> expected = new List<LookupResult>();
            double backoff = 1.0;
            seen = new HashSet<string>();

            if (Verbose)
            {
                JavaSystem.Out.Println("  compute expected");
            }

            for (int i = grams - 1; i >= 0; i--)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("    grams=" + i);
                }

                if (tokens.Length < i + 1)
                {
                    // Don't have enough tokens to use this model
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("      skip");
                    }

                    continue;
                }

                if (i == 0 && tokens[tokens.Length - 1].Length == 0)
                {
                    // Never suggest unigrams from empty string:
                    if (Verbose)
                    {
                        JavaSystem.Out.Println("      skip unigram priors only");
                    }

                    continue;
                }

                // Build up "context" ngram:
                b = new StringBuilder();
                for (int j = tokens.Length - i - 1; j < tokens.Length - 1; j++)
                {
                    b.Append(' ');
                    b.Append(tokens[j]);
                }

                string context = b.ToString();
                if (context.Length > 0)
                {
                    context = context.Substring(1);
                }

                if (Verbose)
                {
                    JavaSystem.Out.Println("      context='" + context + "'");
                }

                long contextCount;
                if (context.Length == 0)
                {
                    contextCount = totTokens;
                }
                else
                {
                    if (!gramCounts[i - 1].TryGetValue(context, out int count))
                    {
                        // We never saw this context:
                        backoff *= FreeTextSuggester.Alpha;
                        if (Verbose)
                        {
                            JavaSystem.Out.Println("      skip: never saw context");
                        }

                        continue;
                    }

                    contextCount = count;
                }

                if (Verbose)
                {
                    JavaSystem.Out.Println("      contextCount=" + contextCount);
                }

                Dictionary<string, int> model = gramCounts[i];

                // First pass, gather all predictions for this model:
                if (Verbose)
                {
                    JavaSystem.Out.Println("      find terms w/ prefix=" + tokens[tokens.Length - 1]);
                }

                IList<LookupResult> tmp = new List<LookupResult>();
                foreach (string term in terms)
                {
                    if (term.StartsWith(tokens[tokens.Length - 1], StringComparison.Ordinal))
                    {
                        if (Verbose)
                        {
                            JavaSystem.Out.Println("        term=" + term);
                        }

                        if (seen.Contains(term))
                        {
                            if (Verbose)
                            {
                                JavaSystem.Out.Println("          skip seen");
                            }

                            continue;
                        }

                        string ngram = (context + " " + term).Trim();
                        if (model.TryGetValue(ngram, out int count))
                        {
                            LookupResult lr = new LookupResult(ngram, (long)(long.MaxValue * (backoff * (double)count / contextCount)));
                            tmp.Add(lr);
                            if (Verbose)
                            {
                                JavaSystem.Out.Println("      add tmp key='" + lr.Key + "' score=" + lr.Value);
                            }
                        }
                    }
                }

                // Second pass, trim to only top N, and fold those
                // into overall suggestions:
                Collections.Sort(tmp, byScoreThenKey);
                if (tmp.Count > num)
                {
                    tmp.SubList(num, tmp.Count).Clear();
                }

                foreach (LookupResult result in tmp)
                {
                    string key = result.Key.ToString();
                    int idx = key.LastIndexOf(' ');
                    string lastToken;
                    if (idx != -1)
                    {
                        lastToken = key.Substring(idx + 1);
                    }
                    else
                    {
                        lastToken = key;
                    }

                    if (!seen.Contains(lastToken))
                    {
                        seen.Add(lastToken);
                        expected.Add(result);
                        if (Verbose)
                        {
                            JavaSystem.Out.Println("      keep key='" + result.Key + "' score=" + result.Value);
                        }
                    }
                }

                backoff *= FreeTextSuggester.Alpha;
            }

            Collections.Sort(expected, byScoreThenKey);

            if (expected.Count > num)
            {
                expected.SubList(num, expected.Count).Clear();
            }

            // Actual:
            IList<LookupResult> actual = sug.DoLookup(query, num);

            if (Verbose)
            {
                JavaSystem.Out.Println("  expected: " + JavaText.Format(expected));
                JavaSystem.Out.Println("    actual: " + JavaText.Format(actual));
            }

            AssertEquals(JavaText.Format(expected), JavaText.Format(actual));
        }

        a.Dispose();
    }

    private sealed class AnonymousInputIterator1(string[][] docs) : IInputIterator
    {
        internal int upto;

        public BytesRef Next()
        {
            if (upto == docs.Length)
            {
                return null;
            }
            else
            {
                StringBuilder b = new StringBuilder();
                foreach (string token in docs[upto])
                {
                    b.Append(' ');
                    b.Append(token);
                }

                upto++;
                return new BytesRef(b.ToString());
            }
        }

        public long Weight()
        {
            return Random().NextLong();
        }

        public BytesRef Payload()
        {
            return null;
        }

        public bool HasPayloads()
        {
            return false;
        }

        public HashSet<BytesRef> Contexts()
        {
            return null;
        }

        public bool HasContexts()
        {
            return false;
        }
    }

    private static string GetZipfToken(string[] tokens)
    {
        // Zipf-like distribution:
        for (int k = 0; k < tokens.Length; k++)
        {
            if (Random().NextBoolean() || k == tokens.Length - 1)
            {
                return tokens[k];
            }
        }

        if (Asserts.Enabled && !false)
            throw new InvalidOperationException("false");
        return null;
    }

    private static string ToString(IList<LookupResult> results)
    {
        StringBuilder b = new StringBuilder();
        foreach (LookupResult result in results)
        {
            b.Append(' ');
            b.Append(result.Key);
            b.Append('/');
            b.Append(string.Format(Locale.Root, "{0:F2}", ((double)result.Value) / long.MaxValue));
        }

        return b.ToString().Trim();
    }
}
