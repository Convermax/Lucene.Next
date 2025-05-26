using static Org.Apache.Lucene.Util.Automaton.Operations;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Search;
public class TestAutomatonQuery : LuceneTestCase
{
    private Org.Apache.Lucene.Store.Directory directory;
    private IndexReader reader;
    private IndexSearcher searcher;
    private static readonly string FN = "field";
    public override void SetUp()
    {
        base.SetUp();
        directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field titleField = NewTextField("title", "some title", Field.Store.NO);
        Org.Apache.Lucene.Document.Field field = NewTextField(FN, "this is document one 2345", Field.Store.NO);
        Org.Apache.Lucene.Document.Field footerField = NewTextField("footer", "a footer", Field.Store.NO);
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

    public override void TearDown()
    {
        reader.Dispose();
        directory.Dispose();
        base.TearDown();
    }

    private Term NewTerm(string value)
    {
        return new Term(FN, value);
    }

    private long AutomatonQueryNrHits(AutomatonQuery query)
    {
        if (VERBOSE)
        {
            System.@out.Println("TEST: run aq=" + query);
        }

        return searcher.Search(query, 5).totalHits.Value();
    }

    private void AssertAutomatonHits(int expected, Org.Apache.Lucene.Util.Automaton.Automaton automaton)
    {
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.SCORING_BOOLEAN_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE)));
        AssertEquals(expected, AutomatonQueryNrHits(new AutomatonQuery(NewTerm("bogus"), automaton, false, MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE)));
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
        AssertAutomatonHits(1, Operations.Determinize(Automata.MakeDecimalInterval(0, 2000, 0), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
        AssertAutomatonHits(2, Operations.Union(Automata.MakeChar('a'), Automata.MakeChar('b')));
        AssertAutomatonHits(0, Operations.Intersection(Automata.MakeChar('a'), Automata.MakeChar('b')));
        AssertAutomatonHits(1, Operations.Minus(Automata.MakeCharRange('a', 'b'), Automata.MakeChar('a'), DEFAULT_DETERMINIZE_WORK_LIMIT));
    }

    public virtual void TestEquals()
    {
        AutomatonQuery a1 = new AutomatonQuery(NewTerm("foobar"), Automata.MakeString("foobar"));
        // reference to a1
        AutomatonQuery a2 = a1;
        // same as a1 (accepts the same language, same term)
        AutomatonQuery a3 = new AutomatonQuery(NewTerm("foobar"), Operations.Concatenate(Automata.MakeString("foo"), Automata.MakeString("bar")));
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
        Terms terms = MultiTerms.GetTerms(searcher.GetIndexReader(), FN);
        AssertTrue(aq.GetTermsEnum(terms) is SingleTermsEnum);
        AssertEquals(1, AutomatonQueryNrHits(aq));
    }

    /// <summary>
    /// Test that rewriting to a prefix query works as expected, preserves MultiTermQuery semantics.
    /// </summary>
    public virtual void TestRewritePrefix()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton pfx = Automata.MakeString("do");
        Org.Apache.Lucene.Util.Automaton.Automaton prefixAutomaton = Operations.Concatenate(pfx, Automata.MakeAnyString());
        AutomatonQuery aq = new AutomatonQuery(NewTerm("bogus"), prefixAutomaton);
        AssertEquals(3, AutomatonQueryNrHits(aq));
    }

    /// <summary>
    /// Test handling of the empty language
    /// </summary>
    public virtual void TestEmptyOptimization()
    {
        AutomatonQuery aq = new AutomatonQuery(NewTerm("bogus"), Automata.MakeEmpty());
        // not yet available: assertTrue(aq.getEnum(searcher.getIndexReader())
        // instanceof EmptyTermEnum);
        Terms terms = MultiTerms.GetTerms(searcher.GetIndexReader(), FN);
        AssertSame(TermsEnum.EMPTY, aq.GetTermsEnum(terms));
        AssertEquals(0, AutomatonQueryNrHits(aq));
    }

    public virtual void TestHashCodeWithThreads()
    {
        AutomatonQuery[] queries = new AutomatonQuery[AtLeast(100)];
        for (int i = 0; i < queries.Length; i++)
        {
            queries[i] = new AutomatonQuery(new Term("bogus", "bogus"), Operations.Determinize(AutomatonTestUtil.RandomAutomaton(Random()), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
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
        public void Run()
        {
            try
            {
                startingGun.Await();
                for (int i = 0; i < queries.length; i++)
                {
                    queries[i].GetHashCode();
                }
            }
            catch (Exception e)
            {
                Rethrow.Rethrow(e);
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
        int numTerms = TEST_NIGHTLY ? 3000 : 500;
        IList<BytesRef> terms = new List();
        while (terms.Count < numTerms)
        {
            terms.Add(new BytesRef(TestUtil.RandomUnicodeString(Random())));
        }

        Collections.Sort(terms);
        new AutomatonQuery(new Term("foo", "bar"), Automata.MakeStringUnion(terms));
    }
}