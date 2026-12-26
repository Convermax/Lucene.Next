using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;
using Lucene.Util;
using Lucene.Util.Automaton;
using static Lucene.Index.TermsEnum;
using static Lucene.Util.Automaton.Operations;

namespace Lucene.Index;

public class TestTermsEnum2 : LuceneTestCase
{
    private Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    // the terms we put in the index
    private SortedSet<BytesRef> terms;
    // automata of the same
    private Automaton termsAutomaton;
    internal int numIterations;
    public override void SetUp()
    {
        base.SetUp();
        numIterations = AtLeast(50);
        dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false));
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 50, 1000);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        Field field = NewStringField("field", "", Field.Store.Yes);
        doc.Add(field);
        terms = new TreeSet<BytesRef>();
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

    public override void Dispose()
    {
        reader.Dispose();
        dir.Dispose();
        base.Dispose();
    }

    /// <summary>
    /// tests a pre-intersected automaton against the original
    /// </summary>
    public virtual void TestFiniteVersusInfinite()
    {
        for (int i = 0; i < numIterations; i++)
        {
            string reg = AutomatonTestUtil.RandomRegexp(Random());
            Automaton automaton = Operations.Determinize(new RegExp(reg, RegExp.None).ToAutomaton(), DefaultDeterminizeWorkLimit);
            IList<BytesRef> matchedTerms = new List<BytesRef>();
            foreach (BytesRef t in terms)
            {
                if (Operations.Run(automaton, t.Utf8ToString()))
                {
                    matchedTerms.Add(t);
                }
            }

            Automaton alternate = Automata.MakeStringUnion(matchedTerms);
            // System.out.println("match " + matchedTerms.size() + " " + alternate.getNumberOfStates() + "
            // states, sigma=" + alternate.getStartPoints().length);
            // AutomatonTestUtil.minimizeSimple(alternate);
            // System.out.println("minimize done");
            AutomatonQuery a1 = new AutomatonQuery(new Term("field", ""), automaton);
            AutomatonQuery a2 = new AutomatonQuery(new Term("field", ""), alternate);
            ScoreDoc[] origHits = searcher.Search(a1, 25).ScoreDocs;
            ScoreDoc[] newHits = searcher.Search(a2, 25).ScoreDocs;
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
            Automaton automaton = Operations.Determinize(new RegExp(reg, RegExp.None).ToAutomaton(), DefaultDeterminizeWorkLimit);
            TermsEnum te = MultiTerms.GetTerms(reader, "field").GetIterator();
            List<BytesRef> unsortedTerms = new List<BytesRef>(terms);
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
                        AssertEquals(SeekStatus.Found, te.SeekCeil(term));
                        AssertEquals(term, te.Term);
                    }
                }
            }
        }
    }

    /// <summary>
    /// mixes up seek and next for all terms
    /// </summary>
    public virtual void TestSeekAndNext()
    {
        for (int i = 0; i < numIterations; i++)
        {
            TermsEnum te = MultiTerms.GetTerms(reader, "field").GetIterator();
            foreach (BytesRef term in terms)
            {
                int c = Random().NextInt(3);
                if (c == 0)
                {
                    AssertEquals(term, te.Next());
                }
                else if (c == 1)
                {
                    AssertEquals(SeekStatus.Found, te.SeekCeil(term));
                    AssertEquals(term, te.Term);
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
            Automaton automaton = new RegExp(reg, RegExp.None).ToAutomaton();
            automaton = Operations.Determinize(automaton, Operations.DefaultDeterminizeWorkLimit);
            CompiledAutomaton ca = new CompiledAutomaton(automaton, false, false);
            TermsEnum te = MultiTerms.GetTerms(reader, "field").Intersect(ca, null);
            Automaton expected = Operations.Determinize(Operations.Intersection(termsAutomaton, automaton), DefaultDeterminizeWorkLimit);
            TreeSet<BytesRef> found = new TreeSet<BytesRef>();
            while (te.Next() != null)
            {
                found.Add(BytesRef.DeepCopyOf(te.Term));
            }

            Automaton actual = Operations.Determinize(Automata.MakeStringUnion(found), DefaultDeterminizeWorkLimit);
            AssertTrue(AutomatonTestUtil.SameLanguage(expected, actual));
        }
    }
}
