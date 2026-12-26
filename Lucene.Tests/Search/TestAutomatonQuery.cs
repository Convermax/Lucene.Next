using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;
using static Lucene.Tests.Util.TestUtil;
using static Lucene.Util.Automaton.Operations;

namespace Lucene.Search;

public class TestAutomatonQuery : LuceneTestCase
{
    private Directory directory;
    private IndexReader reader;
    private IndexSearcher searcher;
    private static readonly string Fn = "field";
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Document doc = new Document();
        Field titleField = NewTextField("title", "some title", Field.Store.No);
        Field field = NewTextField(Fn, "this is document one 2345", Field.Store.No);
        Field footerField = NewTextField("footer", "a footer", Field.Store.No);
        doc.Add(titleField);
        doc.Add(field);
        doc.Add(footerField);
        writer.AddDocument(doc);
        field.SetStringValue("some text from doc two a short piece 5678.91");
        writer.AddDocument(doc);
        field.SetStringValue("doc three has some different stuff" + " with numbers 1234 5678.9 and letter b");
        writer.AddDocument(doc);
        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public virtual void TestSubBlock()
    {
        Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = AlwaysPostingsFormat(postingsFormat);
        IndexWriter writer = new IndexWriter(dir, iwc);
        string[] categories = new string[] { "regular", "request", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Document doc = new Document();
            doc.Add(NewStringField("category", category, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        Automaton automaton = Automata.MakeBinaryInterval(NewBytesRef("reg"), true, NewBytesRef("rest"), true);
        AutomatonQuery query = new AutomatonQuery(new Term("category"), automaton, true);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(3, hits.Length);

        automaton = Automata.MakeBinaryInterval(NewBytesRef("tea"), true, NewBytesRef("team"), true);
        query = new AutomatonQuery(new Term("category"), automaton, true);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeepSubBlock()
    {
        Directory dir = NewDirectory();
        // Set minTermBlockSize to 2, maxTermBlockSize to 3, to generate deep subBlock.
        PostingsFormat postingsFormat = GetDefaultPostingsFormat(2, 3);

        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = AlwaysPostingsFormat(postingsFormat);
        IndexWriter writer = new IndexWriter(dir, iwc);
        string[] categories = new string[] { "regular", "request1", "request2", "request3", "request4", "rest", "teacher", "team" };

        foreach (string category in categories)
        {
            Document doc = new Document();
            doc.Add(NewStringField("category", category, Field.Store.Yes));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        Automaton automaton = Automata.MakeBinaryInterval(NewBytesRef("reg"), true, NewBytesRef("rest"), true);
        AutomatonQuery query = new AutomatonQuery(new Term("category"), automaton, true);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(6, hits.Length);

        automaton = Automata.MakeBinaryInterval(NewBytesRef("tea"), true, NewBytesRef("team"), true);
        query = new AutomatonQuery(new Term("category"), automaton, true);
        searcher = NewSearcher(reader);
        hits = searcher.Search(query, 1000).ScoreDocs;
        AssertEquals(2, hits.Length);

        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    public override void Dispose()
    {
        reader.Dispose();
        directory.Dispose();
        base.Dispose();
    }

    private Term NewTerm(string value)
    {
        return new Term(Fn, value);
    }

    private long AutomatonQueryNrHits(AutomatonQuery query)
    {
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: run aq=" + query);
        }

        return searcher.Search(query, 5).TotalHits.Value;
    }

    private void AssertAutomatonHits(int expected, Automaton automaton)
    {
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ScoringBooleanRewrite)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ConstantScoreRewrite)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ConstantScoreBlendedRewrite)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.ConstantScoreBooleanRewrite)));
    }

    /// <summary>
    /// Test some very simple automata.
    /// </summary>
    public virtual void TestAutomata()
    {
        AssertAutomatonHits(0, Automata.MakeEmpty());
        AssertAutomatonHits(0, Automata.MakeEmptyString());
        AssertAutomatonHits(2, Automata.MakeAnyChar());
        AssertAutomatonHits(3, Automata.MakeAnyString());
        AssertAutomatonHits(2, Automata.MakeString("doc"));
        AssertAutomatonHits(1, Automata.MakeChar('a'));
        AssertAutomatonHits(2, Automata.MakeCharRange('a', 'b'));
        AssertAutomatonHits(2, Automata.MakeDecimalInterval(1233, 2346, 0));
        AssertAutomatonHits(1, Operations.Determinize(Automata.MakeDecimalInterval(0, 2000, 0), Operations.DefaultDeterminizeWorkLimit));
        AssertAutomatonHits(2, Operations.Union(ListUtils.Of(Automata.MakeChar('a'), Automata.MakeChar('b'))));
        AssertAutomatonHits(0, Operations.Intersection(Automata.MakeChar('a'), Automata.MakeChar('b')));
        AssertAutomatonHits(1, AutomatonTestUtil.Minus(Automata.MakeCharRange('a', 'b'), Automata.MakeChar('a'), DefaultDeterminizeWorkLimit));
    }

    public virtual void TestEquals()
    {
        AutomatonQuery a1 = new AutomatonQuery(NewTerm("foobar"), Automata.MakeString("foobar"));
        // reference to a1
        AutomatonQuery a2 = a1;
        // same as a1 (accepts the same language, same term)
        AutomatonQuery a3 = new AutomatonQuery(NewTerm("foobar"), Operations.Concatenate(ListUtils.Of(Automata.MakeString("foo"), Automata.MakeString("bar"))));
        // different than a1 (same term, but different language)
        AutomatonQuery a4 = new AutomatonQuery(NewTerm("foobar"), Automata.MakeString("different"));
        // different than a1 (different term, same language)
        AutomatonQuery a5 = new AutomatonQuery(NewTerm("blah"), Automata.MakeString("foobar"));
        AssertEquals(a1.GetHashCode(), a2.GetHashCode());
        AssertEquals(a1, a2);
        AssertEquals(a1.GetHashCode(), a3.GetHashCode());
        AssertEquals(a1, a3);
        // different class
        AutomatonQuery w1 = new WildcardQuery(NewTerm("foobar"));
        // different class
        AutomatonQuery w2 = new RegexpQuery(NewTerm("foobar"));
        AssertFalse(a1.Equals(w1));
        AssertFalse(a1.Equals(w2));
        AssertFalse(w1.Equals(w2));
        AssertFalse(a1.Equals(a4));
        AssertFalse(a1.Equals(a5));
        AssertFalse(a1.Equals(null));
    }

    /// <summary>
    /// Test that rewriting to a single term works as expected, preserves MultiTermQuery semantics.
    /// </summary>
    public virtual void TestRewriteSingleTerm()
    {
        AutomatonQuery aq = new AutomatonQuery(NewTerm("bogus"), Automata.MakeString("piece"));
        Terms terms = MultiTerms.GetTerms(searcher.IndexReader, Fn);
        AssertTrue(aq.GetTermsEnum(terms) is SingleTermsEnum);
        AssertEquals(1, AutomatonQueryNrHits(aq));
    }

    /// <summary>
    /// Test that rewriting to a prefix query works as expected, preserves MultiTermQuery semantics.
    /// </summary>
    public virtual void TestRewritePrefix()
    {
        Automaton pfx = Automata.MakeString("do");
        Automaton prefixAutomaton = Operations.Concatenate(ListUtils.Of(pfx, Automata.MakeAnyString()));
        AutomatonQuery aq = new AutomatonQuery(NewTerm("bogus"), prefixAutomaton);
        AssertEquals(3, AutomatonQueryNrHits(aq));
    }

    /// <summary>
    /// Test handling of the empty language
    /// </summary>
    public virtual void TestEmptyOptimization()
    {
        AutomatonQuery aq = new AutomatonQuery(NewTerm("bogus"), Automata.MakeEmpty());
        // not yet available: assertTrue(aq.getEnum(searcher.IndexReader)
        // instanceof EmptyTermEnum);
        Terms terms = MultiTerms.GetTerms(searcher.IndexReader, Fn);
        AssertSame(TermsEnum.Empty, aq.GetTermsEnum(terms));
        AssertEquals(0, AutomatonQueryNrHits(aq));
    }

    public virtual void TestHashCodeWithThreads()
    {
        AutomatonQuery[] queries = new AutomatonQuery[AtLeast(100)];
        for (int i = 0; i < queries.Length; i++)
        {
            queries[i] = new AutomatonQuery(new Term("bogus", "bogus"), Operations.Determinize(AutomatonTestUtil.RandomAutomaton(Random()), Operations.DefaultDeterminizeWorkLimit));
        }

        CountDownLatch startingGun = new CountDownLatch(1);
        int numThreads = TestUtil.NextInt(Random(), 2, 5);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int threadID = 0; threadID < numThreads; threadID++)
        {
            ThreadWrapper thread = new AnonymousThreadWrapper(startingGun, queries);
            threads[threadID] = thread;
            thread.Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper thread in threads)
        {
            thread.Join();
        }
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                startingGun.Await();
                for (int i = 0; i < queries.Length; i++)
                {
                    queries[i].GetHashCode();
                }
            }
            catch (Exception e)
            {
                Rethrow.DoRethrow(e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly AutomatonQuery[] queries;
        public AnonymousThreadWrapper(CountDownLatch startingGun, AutomatonQuery[] queries)
        {
            this.startingGun = startingGun;
            this.queries = queries;
        }
    }

    public virtual void TestBiggishAutomaton()
    {
        int numTerms = TestNightly ? 3000 : 500;
        IList<BytesRef> terms = new List<BytesRef>();
        while (terms.Count < numTerms)
        {
            terms.Add(new BytesRef(TestUtil.RandomUnicodeString(Random())));
        }

        Collections.Sort(terms);
        new AutomatonQuery(new Term("foo", "bar"), Automata.MakeStringUnion(terms));
    }

    public virtual void TestRamBytesUsedDoesNotDoubleCountSharedDeterministicAutomaton()
    {
        // Same shape as PrefixQuery: an already-deterministic binary automaton passed with
        // isBinary=true. CompiledAutomaton keeps a reference to the same Automaton instance
        // via runAutomaton.automaton; naively summing automaton + compiled would double-count.
        Automaton prefix = PrefixQuery.ToAutomaton(new BytesRef("prefix"));
        AutomatonQuery q = new AutomatonQuery(new Term(Fn, "prefix"), prefix, true);
        AssertSame(prefix, q.Compiled.Automaton);
        AssertRamBytesExcludesSharedAutomaton(q, prefix);
    }

    public virtual void TestRamBytesUsedDoesNotDoubleCountSharedNfaAutomaton()
    {
        // isBinary=true with a non-deterministic input drives CompiledAutomaton down the NFA
        // path, where nfaRunAutomaton wraps the same Automaton instance.
        Automaton nfa = new Automaton();
        int start = nfa.CreateState();
        int a1 = nfa.CreateState();
        int a2 = nfa.CreateState();
        nfa.SetAccept(a1, true);
        nfa.SetAccept(a2, true);
        nfa.AddTransition(start, a1, 'a', 'a');
        nfa.AddTransition(start, a2, 'a', 'a');
        nfa.FinishState();
        AssertFalse(nfa.IsDeterministic);

        AutomatonQuery q = new AutomatonQuery(new Term(Fn, "nfa"), nfa, true);
        AssertNull(q.Compiled.Automaton);
        AssertTrue(q.Compiled.SharesAutomaton(nfa));
        AssertRamBytesExcludesSharedAutomaton(q, nfa);
    }

    public virtual void TestRamBytesUsedIsBinaryFalseCountsOuterAutomaton()
    {
        // isBinary=false path: CompiledAutomaton converts to UTF-8 internally, so the outer
        // automaton and compiled hold distinct Automaton instances. Both must be counted --
        // this test guards against a future refactor accidentally dropping the outer bytes.
        Automaton a = Operations.Determinize(new RegExp("abc.*").ToAutomaton(), DefaultDeterminizeWorkLimit);
        AutomatonQuery q = new AutomatonQuery(new Term(Fn, "regex"), a);
        AssertFalse(q.Compiled.SharesAutomaton(a));
        long reported = q.RamBytesUsed;
        AssertTrue("outer automaton must still contribute on the isBinary=false path", reported >= a.RamBytesUsed);
        long actual = RamUsageTester.RamUsed(q);
        AssertEquals((double)actual, (double)reported, (double)actual * 0.10);
    }

    // Asserts that RamBytesUsed does not include the shared Automaton twice.
    // Reported bytes must equal (shallow AutomatonQuery + term + compiled), i.e., the
    // shared automaton is accounted for only once (via compiled). If the bug were
    // present, reported would be inflated by exactly sharedAutomaton.RamBytesUsed.
    private static void AssertRamBytesExcludesSharedAutomaton(AutomatonQuery q, Automaton sharedAutomaton)
    {
        long expected = RamUsageEstimator.ShallowSizeOfInstance(typeof(AutomatonQuery)) + q.term.RamBytesUsed + q.Compiled.RamBytesUsed;
        AssertEquals("shared Automaton must not be counted twice (would over-report by " + sharedAutomaton.RamBytesUsed + " bytes)", expected, q.RamBytesUsed);
    }
}
