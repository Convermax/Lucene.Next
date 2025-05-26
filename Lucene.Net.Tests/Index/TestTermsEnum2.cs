using static Org.Apache.Lucene.Util.Automaton.Operations;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.TermsEnum;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Index;
public class TestTermsEnum2 : LuceneTestCase
{
    private Org.Apache.Lucene.Store.Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    // the terms we put in the index
    private SortedSet<BytesRef> terms;
    // automata of the same
    private Org.Apache.Lucene.Util.Automaton.Automaton termsAutomaton;
    internal int numIterations;
    public override void SetUp()
    {
        base.SetUp();
        numIterations = AtLeast(50);
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = NewStringField("field", "", Field.Store.YES);
        doc.Add(field);
        terms = new TreeSet();
        int num = AtLeast(200);
        for (int i = 0; i < num; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            field.SetStringValue(s);
            terms.Add(new BytesRef(s));
            writer.AddDocument(doc);
        }

        termsAutomaton = Automata.MakeStringUnion(terms);
        reader = writer.GetReader();
        searcher = NewSearcher(reader);
        writer.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// tests a pre-intersected automaton against the original
    /// </summary>
    public virtual void TestFiniteVersusInfinite()
    {
        for (int i = 0; i < numIterations; i++)
        {
            string reg = AutomatonTestUtil.RandomRegexp(Random());
            Org.Apache.Lucene.Util.Automaton.Automaton automaton = Operations.Determinize(new RegExp(reg, RegExp.NONE).ToAutomaton(), DEFAULT_DETERMINIZE_WORK_LIMIT);
            IList<BytesRef> matchedTerms = new List();
            foreach (BytesRef t in terms)
            {
                if (Operations.Run(automaton, t.Utf8ToString()))
                {
                    matchedTerms.Add(t);
                }
            }

            Org.Apache.Lucene.Util.Automaton.Automaton alternate = Automata.MakeStringUnion(matchedTerms);
            // System.out.println("match " + matchedTerms.size() + " " + alternate.getNumberOfStates() + "
            // states, sigma=" + alternate.getStartPoints().length);
            // AutomatonTestUtil.minimizeSimple(alternate);
            // System.out.println("minimize done");
            AutomatonQuery a1 = new AutomatonQuery(new Term("field", ""), automaton);
            AutomatonQuery a2 = new AutomatonQuery(new Term("field", ""), alternate);
            ScoreDoc[] origHits = searcher.Search(a1, 25).scoreDocs;
            ScoreDoc[] newHits = searcher.Search(a2, 25).scoreDocs;
            CheckHits.CheckEqual(a1, origHits, newHits);
        }
    }

    /// <summary>
    /// seeks to every term accepted by some automata
    /// </summary>
    public virtual void TestSeeking()
    {
        for (int i = 0; i < numIterations; i++)
        {
            string reg = AutomatonTestUtil.RandomRegexp(Random());
            Org.Apache.Lucene.Util.Automaton.Automaton automaton = Operations.Determinize(new RegExp(reg, RegExp.NONE).ToAutomaton(), DEFAULT_DETERMINIZE_WORK_LIMIT);
            Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(reader, "field").GetEnumerator();
            List<BytesRef> unsortedTerms = new List(terms);
            Collections.Shuffle(unsortedTerms, Random());
            foreach (BytesRef term in unsortedTerms)
            {
                if (Operations.Run(automaton, term.Utf8ToString()))
                {
                    // term is accepted
                    if (Random().NextBoolean())
                    {
                        // seek exact
                        AssertTrue(te.SeekExact(term));
                    }
                    else
                    {
                        // seek ceil
                        AssertEquals(SeekStatus.FOUND, te.SeekCeil(term));
                        AssertEquals(term, te.Term());
                    }
                }
            }
        }
    }

    /// <summary>
    /// mixes up seek and next for all terms
    /// </summary>
    public virtual void TestSeekingAndNexting()
    {
        for (int i = 0; i < numIterations; i++)
        {
            Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(reader, "field").GetEnumerator();
            foreach (BytesRef term in terms)
            {
                int c = Random().NextInt(3);
                if (c == 0)
                {
                    AssertEquals(term, te.Next());
                }
                else if (c == 1)
                {
                    AssertEquals(SeekStatus.FOUND, te.SeekCeil(term));
                    AssertEquals(term, te.Term());
                }
                else
                {
                    AssertTrue(te.SeekExact(term));
                }
            }
        }
    }

    /// <summary>
    /// tests intersect: TODO start at a random term!
    /// </summary>
    public virtual void TestIntersect()
    {
        for (int i = 0; i < numIterations; i++)
        {
            string reg = AutomatonTestUtil.RandomRegexp(Random());
            Org.Apache.Lucene.Util.Automaton.Automaton automaton = new RegExp(reg, RegExp.NONE).ToAutomaton();
            automaton = Operations.Determinize(automaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
            CompiledAutomaton ca = new CompiledAutomaton(automaton, false, false);
            Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(reader, "field").Intersect(ca, null);
            Org.Apache.Lucene.Util.Automaton.Automaton expected = Operations.Determinize(Operations.Intersection(termsAutomaton, automaton), DEFAULT_DETERMINIZE_WORK_LIMIT);
            TreeSet<BytesRef> found = new TreeSet();
            while (te.Next() != null)
            {
                found.Add(BytesRef.DeepCopyOf(te.Term()));
            }

            Org.Apache.Lucene.Util.Automaton.Automaton actual = Operations.Determinize(Automata.MakeStringUnion(found), DEFAULT_DETERMINIZE_WORK_LIMIT);
            AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
        }
    }
}