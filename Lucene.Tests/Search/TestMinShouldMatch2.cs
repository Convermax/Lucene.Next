using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using static Lucene.Search.Similarities.Similarity;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestMinShouldMatch2 : LuceneTestCase
{
    internal static Lucene.Store.Directory dir;
    internal static Lucene.Index.DirectoryReader r;
    internal static LeafReader reader;
    internal static IndexSearcher searcher;
    internal static readonly string[] alwaysTerms = new[]
    {
        "a"
    };
    internal static readonly string[] commonTerms = new[]
    {
        "b",
        "c",
        "d"
    };
    internal static readonly string[] mediumTerms = new[]
    {
        "e",
        "f",
        "g"
    };
    internal static readonly string[] rareTerms = new[]
    {
        "h",
        "i",
        "j",
        "k",
        "l",
        "m",
        "n",
        "o",
        "p",
        "q",
        "r",
        "s",
        "t",
        "u",
        "v",
        "w",
        "x",
        "y",
        "z"
    };
    internal enum Mode
    {
        SCORER,
        BULK_SCORER,
        DOC_VALUES
    }

    public TestMinShouldMatch2()
    {
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(300);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            AddSome(doc, alwaysTerms);
            if (Random().NextInt(100) < 90)
            {
                AddSome(doc, commonTerms);
            }

            if (Random().NextInt(100) < 50)
            {
                AddSome(doc, mediumTerms);
            }

            if (Random().NextInt(100) < 10)
            {
                AddSome(doc, rareTerms);
            }

            iw.AddDocument(doc);
        }

        iw.ForceMerge(1);
        iw.Dispose();
        r = DirectoryReader.Open(dir);
        reader = GetOnlyLeafReader(r);
        searcher = new IndexSearcher(reader);
        searcher.SetSimilarity(new ClassicSimilarity());
    }

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        dir.Dispose();
        searcher = null;
        reader = null;
        r = null;
        dir = null;
    }

    private static void AddSome(Lucene.Document.Document doc, string[] values)
    {
        IList<string> list = DummyArrays.AsList(values);
        Collections.Shuffle(list, Random());
        int howMany = TestUtil.NextInt(Random(), 1, list.Count);
        for (int i = 0; i < howMany; i++)
        {
            doc.Add(new StringField("field", list[i], Field.Store.NO));
            doc.Add(new SortedSetDocValuesField("dv", new BytesRef(list[i])));
        }
    }

    private Scorer Scorer(string[] values, int minShouldMatch, Mode mode)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        foreach (string value in values)
        {
            bq.Add(new TermQuery(new Term("field", value)), BooleanClause.Occur.SHOULD);
        }

        bq.SetMinimumNumberShouldMatch(minShouldMatch);
        BooleanWeight weight = (BooleanWeight)(searcher.CreateWeight(searcher.Rewrite(bq.Build()), ScoreMode.COMPLETE, 1));
        switch (mode)
        {
            case Mode.DOC_VALUES:
                return new SlowMinShouldMatchScorer(weight, reader, searcher);
            case Mode.SCORER:
                return weight.Scorer(reader.GetContext());
            case Mode.BULK_SCORER:
                ScorerSupplier ss = weight.ScorerSupplier(reader.GetContext());
                BulkScorer bulkScorer = ss.BulkScorer();
                if (bulkScorer == null)
                {
                    if (weight.Scorer(reader.GetContext()) != null)
                    {
                        throw new InvalidOperationException("BooleanScorer should be applicable for this query");
                    }

                    return null;
                }

                return new BulkScorerWrapperScorer(bulkScorer, TestUtil.NextInt(Random(), 1, 100));
            default:
                throw new InvalidOperationException();
                break;
        }
    }

    private void AssertNext(Scorer expected, Scorer actual)
    {
        if (actual == null)
        {
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, expected.GetEnumerator().NextDoc());
            return;
        }

        int doc;
        DocIdSetIterator expectedIt = expected.GetEnumerator();
        DocIdSetIterator actualIt = actual.GetEnumerator();
        while ((doc = expectedIt.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertEquals(doc, actualIt.NextDoc());
            float expectedScore = expected.Score();
            float actualScore = actual.Score();
            AssertEquals(expectedScore, actualScore, 0D);
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, actualIt.NextDoc());
    }

    private void AssertAdvance(Scorer expected, Scorer actual, int amount)
    {
        if (actual == null)
        {
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, expected.GetEnumerator().NextDoc());
            return;
        }

        DocIdSetIterator expectedIt = expected.GetEnumerator();
        DocIdSetIterator actualIt = actual.GetEnumerator();
        int prevDoc = 0;
        int doc;
        while ((doc = expectedIt.Advance(prevDoc + amount)) != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertEquals(doc, actualIt.Advance(prevDoc + amount));
            float expectedScore = expected.Score();
            float actualScore = actual.Score();
            AssertEquals(expectedScore, actualScore, 0D);
            prevDoc = doc;
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, actualIt.Advance(prevDoc + amount));
    }

    /// <summary>
    /// simple test for next(): minShouldMatch=2 on 3 terms (one common, one medium, one rare)
    /// </summary>
    public virtual void TestNextCMR2()
    {
        for (int common = 0; common < commonTerms.Length; common++)
        {
            for (int medium = 0; medium < mediumTerms.Length; medium++)
            {
                for (int rare = 0; rare < rareTerms.Length; rare++)
                {
                    Scorer expected = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.DOC_VALUES);
                    Scorer actual = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.SCORER);
                    AssertNext(expected, actual);
                    expected = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.DOC_VALUES);
                    actual = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.BULK_SCORER);
                    AssertNext(expected, actual);
                }
            }
        }
    }

    /// <summary>
    /// simple test for advance(): minShouldMatch=2 on 3 terms (one common, one medium, one rare)
    /// </summary>
    public virtual void TestAdvanceCMR2()
    {
        for (int amount = 25; amount < 200; amount += 25)
        {
            for (int common = 0; common < commonTerms.Length; common++)
            {
                for (int medium = 0; medium < mediumTerms.Length; medium++)
                {
                    for (int rare = 0; rare < rareTerms.Length; rare++)
                    {
                        Scorer expected = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.DOC_VALUES);
                        Scorer actual = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.SCORER);
                        AssertAdvance(expected, actual, amount);
                        expected = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.DOC_VALUES);
                        actual = Scorer(new string[] { commonTerms[common], mediumTerms[medium], rareTerms[rare] }, 2, Mode.BULK_SCORER);
                        AssertAdvance(expected, actual, amount);
                    }
                }
            }
        }
    }

    /// <summary>
    /// test next with giant bq of all terms with varying minShouldMatch
    /// </summary>
    public virtual void TestNextAllTerms()
    {
        IList<string> termsList = new List<string>();
        termsList.AddAll(DummyArrays.AsList(commonTerms));
        termsList.AddAll(DummyArrays.AsList(mediumTerms));
        termsList.AddAll(DummyArrays.AsList(rareTerms));
        string[] terms = termsList.ToArray();
        for (int minNrShouldMatch = 1; minNrShouldMatch < terms.Length; minNrShouldMatch++)
        {
            Scorer expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
            Scorer actual = Scorer(terms, minNrShouldMatch, Mode.SCORER);
            AssertNext(expected, actual);
            expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
            actual = Scorer(terms, minNrShouldMatch, Mode.BULK_SCORER);
            AssertNext(expected, actual);
        }
    }

    /// <summary>
    /// test advance with giant bq of all terms with varying minShouldMatch
    /// </summary>
    public virtual void TestAdvanceAllTerms()
    {
        IList<string> termsList = new List<string>();
        termsList.AddAll(DummyArrays.AsList(commonTerms));
        termsList.AddAll(DummyArrays.AsList(mediumTerms));
        termsList.AddAll(DummyArrays.AsList(rareTerms));
        string[] terms = termsList.ToArray();
        for (int amount = 25; amount < 200; amount += 25)
        {
            for (int minNrShouldMatch = 1; minNrShouldMatch < terms.Length; minNrShouldMatch++)
            {
                Scorer expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
                Scorer actual = Scorer(terms, minNrShouldMatch, Mode.SCORER);
                AssertAdvance(expected, actual, amount);
                expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
                actual = Scorer(terms, minNrShouldMatch, Mode.BULK_SCORER);
                AssertAdvance(expected, actual, amount);
            }
        }
    }

    /// <summary>
    /// test next with varying numbers of terms with varying minShouldMatch
    /// </summary>
    public virtual void TestNextVaryingNumberOfTerms()
    {
        IList<string> termsList = new List<string>();
        termsList.AddAll(DummyArrays.AsList(commonTerms));
        termsList.AddAll(DummyArrays.AsList(mediumTerms));
        termsList.AddAll(DummyArrays.AsList(rareTerms));
        Collections.Shuffle(termsList, Random());
        for (int numTerms = 2; numTerms <= termsList.Count; numTerms++)
        {
            string[] terms = termsList.SubList(0, numTerms).ToArray();
            for (int minNrShouldMatch = 1; minNrShouldMatch < terms.Length; minNrShouldMatch++)
            {
                Scorer expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
                Scorer actual = Scorer(terms, minNrShouldMatch, Mode.SCORER);
                AssertNext(expected, actual);
                expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
                actual = Scorer(terms, minNrShouldMatch, Mode.BULK_SCORER);
                AssertNext(expected, actual);
            }
        }
    }

    /// <summary>
    /// test advance with varying numbers of terms with varying minShouldMatch
    /// </summary>
    [Nightly]
    public virtual void TestAdvanceVaryingNumberOfTerms()
    {
        IList<string> termsList = new List<string>();
        termsList.AddAll(DummyArrays.AsList(commonTerms));
        termsList.AddAll(DummyArrays.AsList(mediumTerms));
        termsList.AddAll(DummyArrays.AsList(rareTerms));
        Collections.Shuffle(termsList, Random());
        for (int amount = 25; amount < 200; amount += 25)
        {
            for (int numTerms = 2; numTerms <= termsList.Count; numTerms++)
            {
                string[] terms = termsList.SubList(0, numTerms).ToArray();
                for (int minNrShouldMatch = 1; minNrShouldMatch < terms.Length; minNrShouldMatch++)
                {
                    Scorer expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
                    Scorer actual = Scorer(terms, minNrShouldMatch, Mode.SCORER);
                    AssertAdvance(expected, actual, amount);
                    expected = Scorer(terms, minNrShouldMatch, Mode.DOC_VALUES);
                    actual = Scorer(terms, minNrShouldMatch, Mode.SCORER);
                    AssertAdvance(expected, actual, amount);
                }
            }
        }
    }

    // TODO: more tests
    // a slow min-should match scorer that uses a docvalues field.
    // later, we can make debugging easier as it can record the set of ords it currently matched
    // and e.g. print out their values and so on for the document
    internal class SlowMinShouldMatchScorer : Scorer
    {
        // current docid
        internal int currentDoc = -1;
        // current number of terms matched
        internal int currentMatched = -1;
        internal readonly SortedSetDocValues dv;
        internal readonly int maxDoc;
        internal readonly HashSet<long> ords = new HashSet<long>();
        internal readonly Lucene.Search.Similarities.Similarity.SimScorer[] sims;
        internal readonly NumericDocValues norms;
        internal readonly int minNrShouldMatch;
        internal double score = float.NaN;
        internal SlowMinShouldMatchScorer(BooleanWeight weight, LeafReader reader, IndexSearcher searcher)
        {
            this.dv = reader.GetSortedSetDocValues("dv");
            this.maxDoc = reader.MaxDoc();
            BooleanQuery bq = (BooleanQuery)(weight.GetQuery());
            this.minNrShouldMatch = bq.GetMinimumNumberShouldMatch();
            this.sims = new Lucene.Search.Similarities.Similarity.SimScorer[(int)(dv.GetValueCount())];
            foreach (BooleanClause clause in bq.Clauses())
            {
                if (Asserts.Enabled && !(!clause.IsProhibited()))
                    throw new InvalidOperationException("!clause.IsProhibited()");
                if (Asserts.Enabled && !(!clause.IsRequired()))
                    throw new InvalidOperationException("!clause.IsRequired()");
                Term term = ((TermQuery)(clause.query)).GetTerm();
                long ord = dv.LookupTerm(term.Bytes());
                if (ord >= 0)
                {
                    bool success = ords.Add(ord);
                    // no dups
                    if (Asserts.Enabled && !(success))
                        throw new InvalidOperationException("success");
                    TermStates ts = TermStates.Build(searcher, term, true);
                    sims[(int)(ord)] = weight.similarity.Scorer(1F, searcher.FieldStats("field"), searcher.TermStats(term, ts.DocFreq(), ts.TotalTermFreq()));
                }
            }

            norms = reader.GetNormValues("field");
        }

        public override float Score()
        {
            if (Asserts.Enabled && !(score != 0))
                throw new InvalidOperationException(Convert.ToString(currentMatched));
            return (float)(score);
        }

        public override float GetMaxScore(int upTo)
        {
            return float.PositiveInfinity;
        }

        public override int DocID()
        {
            return currentDoc;
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return new AnonymousDocIdSetIterator(this);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            public override int NextDoc()
            {
                if (Asserts.Enabled && !(this.pclass.currentDoc != NO_MORE_DOCS))
                    throw new InvalidOperationException("currentDoc!=NO_MORE_DOCS");
                for (this.pclass.currentDoc = this.pclass.currentDoc + 1; this.pclass.currentDoc < this.pclass.maxDoc; this.pclass.currentDoc++)
                {
                    this.pclass.currentMatched = 0;
                    this.pclass.score = 0;
                    if (this.pclass.currentDoc > this.pclass.dv.DocID())
                    {
                        this.pclass.dv.Advance(this.pclass.currentDoc);
                    }

                    if (this.pclass.currentDoc != this.pclass.dv.DocID())
                    {
                        continue;
                    }

                    long ord;
                    long norm = 1L;
                    if (this.pclass.norms != null && this.pclass.norms.AdvanceExact(this.pclass.currentDoc))
                    {
                        norm = this.pclass.norms.LongValue();
                    }

                    for (int i = 0; i < this.pclass.dv.DocValueCount(); i++)
                    {
                        ord = this.pclass.dv.NextOrd();
                        if (this.pclass.ords.Contains(ord))
                        {
                            this.pclass.currentMatched++;
                            this.pclass.score += this.pclass.sims[(int)(ord)].Score(1, norm);
                        }
                    }

                    if (this.pclass.currentMatched >= this.pclass.minNrShouldMatch)
                    {
                        return this.pclass.currentDoc;
                    }
                }

                return this.pclass.currentDoc = NO_MORE_DOCS;
            }

            public override int Advance(int target)
            {
                int doc;
                while ((doc = NextDoc()) < target)
                {
                }

                return doc;
            }

            public override long Cost()
            {
                return this.pclass.maxDoc;
            }

            public override int DocID()
            {
                return this.pclass.currentDoc;
            }

            private readonly SlowMinShouldMatchScorer pclass;
            public AnonymousDocIdSetIterator(SlowMinShouldMatchScorer pclass)
            {
                this.pclass = pclass;
            }
        }
    }
}