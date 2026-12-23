using static Lucene.Search.BooleanClause;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Analysis;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Tests.Search;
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
public class TestConstantScoreScorer : LuceneTestCase
{
    private static readonly string FIELD = "f";
    private static readonly string[] VALUES = new string[]
    {
        "foo",
        "bar",
        "foo bar",
        "bar foo",
        "foo not bar",
        "bar foo bar",
        "azerty"
    };
    private static readonly Query TERM_QUERY = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD, "foo")), Occur.MUST).Add(new TermQuery(new Term(FIELD, "bar")), Occur.MUST).Build();
    private static readonly Query PHRASE_QUERY = new PhraseQuery(FIELD, "foo", "bar");
    public virtual void TestMatching_ScoreMode_COMPLETE()
    {
        TestMatching(ScoreMode.COMPLETE);
    }

    public virtual void TestMatching_ScoreMode_COMPLETE_NO_SCORES()
    {
        TestMatching(ScoreMode.COMPLETE_NO_SCORES);
    }

    private void TestMatching(ScoreMode scoreMode)
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(TERM_QUERY, 1F, scoreMode);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // should not reset iterator
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            // "bar foo" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(3, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // "foo not bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(4, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // "foo bar foo" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(5, doc);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    public virtual void TestMatching_ScoreMode_TOP_SCORES()
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(TERM_QUERY, 1F, ScoreMode.TOP_SCORES);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_COMPLETE()
    {
        TestTwoPhaseMatching(ScoreMode.COMPLETE);
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_COMPLETE_NO_SCORES()
    {
        TestTwoPhaseMatching(ScoreMode.COMPLETE_NO_SCORES);
    }

    private void TestTwoPhaseMatching(ScoreMode scoreMode)
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(PHRASE_QUERY, 1F, scoreMode);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // should not reset iterator
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            // "foo not bar" will match the approximation but not the two phase iterator
            // "foo bar foo" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(5, doc);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_TOP_SCORES()
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(PHRASE_QUERY, 1F, ScoreMode.TOP_SCORES);
            // "foo bar" match
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID());
            AssertEquals(doc, scorer.GetEnumerator().DocID());
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetEnumerator().NextDoc();
            AssertEquals(NO_MORE_DOCS, doc);
        }
    }

    internal class TestConstantScoreScorerIndex : IDisposable
    {
        private readonly Lucene.Store.Directory directory;
        private readonly RandomIndexWriter writer;
        private readonly IndexReader reader;
        internal TestConstantScoreScorerIndex()
        {
            directory = NewDirectory();
            writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
            writer.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
            foreach (string VALUE in VALUES)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD, VALUE, Field.Store.YES));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
            reader = writer.GetReader();
            writer.Dispose();
        }

        internal virtual ConstantScoreScorer ConstantScoreScorer(Query query, float score, ScoreMode scoreMode)
        {
            IndexSearcher searcher = NewSearcher(reader);
            Weight weight = searcher.CreateWeight(new ConstantScoreQuery(query), scoreMode, 1);
            IList<LeafReaderContext> leaves = searcher.GetIndexReader().Leaves();
            AssertEquals(1, leaves.Count);
            LeafReaderContext context = leaves[0];
            Scorer scorer = weight.Scorer(context);
            if (scorer.TwoPhaseIterator() == null)
            {
                return new ConstantScoreScorer(score, scoreMode, scorer.GetEnumerator());
            }
            else
            {
                return new ConstantScoreScorer(score, scoreMode, scorer.TwoPhaseIterator());
            }
        }

        public virtual void Dispose()
        {
            reader.Dispose();
            directory.Dispose();
        }
    }

    /// <summary>
    /// An empty {@link DocAndFloatFeatureBuffer} tells callers that the iterator has no doc left
    /// before {@code upTo}, so batches whose docs are all deleted must not be reported as such.
    /// </summary>
    public virtual void TestNextDocsAndScoresSkipsFullyDeletedBatches()
    {
        int maxDoc = 10_000;
        int firstLiveDoc = 9_000;
        Bits liveDocs = new AnonymousBits(firstLiveDoc, maxDoc);

        foreach (ScoreMode scoreMode in new ScoreMode[] { ScoreMode.COMPLETE, ScoreMode.TOP_SCORES })
        {
            foreach (bool disjunction in new bool[] { false, true })
            {
                DocIdSetIterator disi;
                if (disjunction)
                {
                    disi = DisjunctionDISIApproximation.Of(ListUtils.Of(new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, DocIdSetIterator.Range(0, 5_000)), false), new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, DocIdSetIterator.Range(5_000, maxDoc)), false)), maxDoc);
                }
                else
                {
                    disi = DocIdSetIterator.All(maxDoc);
                }

                ConstantScoreScorer scorer = new ConstantScoreScorer(2F, scoreMode, disi);
                AssertEquals(0, scorer.GetEnumerator().NextDoc());

                DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
                IList<int> collected = new List<int>();
                for (scorer.NextDocsAndScores(maxDoc, liveDocs, buffer); buffer.size > 0; scorer.NextDocsAndScores(maxDoc, liveDocs, buffer))
                {
                    for (int i = 0; i < buffer.size; ++i)
                    {
                        collected.Add(buffer.docs[i]);
                        AssertEquals(2F, buffer.features[i], 0F);
                    }
                }

                IList<int> expected = new List<int>();
                for (int doc = firstLiveDoc; doc < maxDoc; ++doc)
                {
                    expected.Add(doc);
                }

                AssertEquals(expected, collected);
            }
        }
    }

    private sealed class AnonymousBits(int firstLiveDoc, int maxDoc) : Bits
    {
        public bool Get(int index)
        {
            return index >= firstLiveDoc;
        }

        public int Length()
        {
            return maxDoc;
        }
    }

    /// <summary>
    /// Randomized companion to the test above. Reaching a fully deleted batch takes a doc ID range
    /// that spans more than one batch together with deletions that cluster, so uniformly random
    /// deletions over the small indexes that most randomized tests build never get there. Scorers are
    /// wrapped in {@link AssertingScorer} so that the buffer contract is checked as well.
    /// </summary>
    public virtual void TestNextDocsAndScoresRandomClusteredDeletions()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            int maxDoc = TestUtil.NextInt(Random(), 12_000, 30_000);
            float density = 1F / (1 << Random().NextInt(3));

            FixedBitSet matches = new FixedBitSet(maxDoc);
            for (int doc = 0; doc < maxDoc; ++doc)
            {
                if (Random().NextFloat() < density)
                {
                    matches.Set(doc);
                }
            }

            if (matches.Cardinality() == 0)
            {
                continue;
            }

            // A run of deleted docs wide enough to swallow a whole batch whatever its alignment, plus
            // scattered deletions.
            FixedBitSet liveDocs = new FixedBitSet(maxDoc);
            liveDocs.Set(0, maxDoc);
            int runLength = TestUtil.NextInt(Random(), 2 * 4096, Math.Min(3 * 4096, maxDoc));
            int runStart = TestUtil.NextInt(Random(), 0, maxDoc - runLength);
            liveDocs.Clear(runStart, runStart + runLength);
            for (int i = 0, scattered = Random().NextInt(100); i < scattered; ++i)
            {
                liveDocs.Clear(Random().NextInt(maxDoc));
            }

            IList<int> expected = new List<int>();
            for (int doc = 0; doc < maxDoc; ++doc)
            {
                if (matches.Get(doc) && liveDocs.Get(doc))
                {
                    expected.Add(doc);
                }
            }

            DocIdSetIterator disi;
            if (Random().NextBoolean())
            {
                int numSubs = TestUtil.NextInt(Random(), 2, 4);
                FixedBitSet[] subSets = new FixedBitSet[numSubs];
                for (int i = 0; i < numSubs; ++i)
                {
                    subSets[i] = new FixedBitSet(maxDoc);
                }

                for (int doc = 0; doc < maxDoc; ++doc)
                {
                    if (matches.Get(doc))
                    {
                        subSets[Random().NextInt(numSubs)].Set(doc);
                    }
                }

                IList<DisiWrapper> subs = new List<DisiWrapper>();
                foreach (FixedBitSet subSet in subSets)
                {
                    subs.Add(new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, new BitSetIterator(subSet, subSet.Cardinality())), false));
                }

                disi = DisjunctionDISIApproximation.Of(subs, maxDoc);
            }
            else
            {
                disi = new BitSetIterator(matches, matches.Cardinality());
            }

            ScoreMode scoreMode = Random().NextBoolean() ? ScoreMode.COMPLETE : ScoreMode.TOP_SCORES;
            Scorer scorer = AssertingScorer.Wrap(new ConstantScoreScorer(2F, scoreMode, disi), true, false);
            scorer.GetEnumerator().NextDoc();

            DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
            IList<int> collected = new List<int>();
            for (scorer.NextDocsAndScores(maxDoc, liveDocs, buffer); buffer.size > 0; scorer.NextDocsAndScores(maxDoc, liveDocs, buffer))
            {
                for (int i = 0; i < buffer.size; ++i)
                {
                    collected.Add(buffer.docs[i]);
                    AssertEquals(2F, buffer.features[i], 0F);
                }
            }

            AssertEquals(expected, collected);
        }
    }

    public virtual void TestEarlyTermination()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(2).SetMergePolicy(NewLogMergePolicy()));
        int numDocs = 50;
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field f = NewTextField("key", i % 2 == 0 ? "foo bar" : "baz", Field.Store.YES);
            doc.Add(f);
            iw.AddDocument(doc);
        }

        IndexReader ir = DirectoryReader.Open(iw);
        // Don't use threads so that we can assert on the number of visited hits
        IndexSearcher @is = NewSearcher(ir, true, true, false);
        TopScoreDocCollectorManager c = new TopScoreDocCollectorManager(10, 10);
        TopDocs topDocs = @is.Search(new ConstantScoreQuery(new TermQuery(new Term("key", "foo"))), c);
        AssertEquals(11, topDocs.totalHits.value);
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
        c = new TopScoreDocCollectorManager(10, 10);
        Query query = new BooleanQuery.Builder().Add(new ConstantScoreQuery(new TermQuery(new Term("key", "foo"))), Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("key", "bar"))), Occur.FILTER).Build();
        topDocs = @is.Search(query, c);
        AssertEquals(11, topDocs.totalHits.value);
        AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }
}