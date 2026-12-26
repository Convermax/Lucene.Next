using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Search;

public class TestConstantScoreScorer : LuceneTestCase
{
    private static readonly string FieldName = "f";
    private static readonly string[] values = new string[]
    {
        "foo",
        "bar",
        "foo bar",
        "bar foo",
        "foo not bar",
        "bar foo bar",
        "azerty"
    };
    private static readonly Query termQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term(FieldName, "foo")), Occur.Must).Add(new TermQuery(new Term(FieldName, "bar")), Occur.Must).Build();
    private static readonly Query phraseQuery = new PhraseQuery(FieldName, "foo", "bar");
    public virtual void TestMatching_ScoreMode_COMPLETE()
    {
        TestMatching(ScoreMode.Complete);
    }

    public virtual void TestMatching_ScoreMode_COMPLETE_NO_SCORES()
    {
        TestMatching(ScoreMode.CompleteNoScores);
    }

    private void TestMatching(ScoreMode scoreMode)
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(termQuery, 1F, scoreMode);
            // "foo bar" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // should not reset iterator
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID);
            AssertEquals(doc, scorer.GetIterator().DocID);
            AssertEquals(1F, scorer.Score(), 0);
            // "bar foo" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(3, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // "foo not bar" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(4, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // "foo bar foo" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(5, doc);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(NoMoreDocs, doc);
        }
    }

    public virtual void TestMatching_ScoreMode_TOP_SCORES()
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(termQuery, 1F, ScoreMode.TopScores);
            // "foo bar" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID);
            AssertEquals(doc, scorer.GetIterator().DocID);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(NoMoreDocs, doc);
        }
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_COMPLETE()
    {
        TestTwoPhaseMatching(ScoreMode.Complete);
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_COMPLETE_NO_SCORES()
    {
        TestTwoPhaseMatching(ScoreMode.CompleteNoScores);
    }

    private void TestTwoPhaseMatching(ScoreMode scoreMode)
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(phraseQuery, 1F, scoreMode);
            // "foo bar" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            // should not reset iterator
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID);
            AssertEquals(doc, scorer.GetIterator().DocID);
            AssertEquals(1F, scorer.Score(), 0);
            // "foo not bar" will match the approximation but not the two phase iterator
            // "foo bar foo" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(5, doc);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(NoMoreDocs, doc);
        }
    }

    public virtual void TestTwoPhaseMatching_ScoreMode_TOP_SCORES()
    {
        using (TestConstantScoreScorerIndex index = new TestConstantScoreScorerIndex())
        {
            int doc;
            ConstantScoreScorer scorer = index.ConstantScoreScorer(phraseQuery, 1F, ScoreMode.TopScores);
            // "foo bar" match
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(2, doc);
            AssertEquals(1F, scorer.Score(), 0);
            scorer.SetMinCompetitiveScore(2F);
            AssertEquals(doc, scorer.DocID);
            AssertEquals(doc, scorer.GetIterator().DocID);
            AssertEquals(1F, scorer.Score(), 0);
            doc = scorer.GetIterator().NextDoc();
            AssertEquals(NoMoreDocs, doc);
        }
    }

    internal class TestConstantScoreScorerIndex : IDisposable
    {
        private readonly Directory directory;
        private readonly RandomIndexWriter writer;
        private readonly IndexReader reader;
        internal TestConstantScoreScorerIndex()
        {
            directory = NewDirectory();
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            writer = new RandomIndexWriter(Random(), directory, iwc);
            writer.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
            foreach (string VALUE in values)
            {
                Document doc = new Document();
                doc.Add(NewTextField(FieldName, VALUE, Field.Store.Yes));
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
            IList<LeafReaderContext> leaves = searcher.IndexReader.Leaves;
            AssertEquals(1, leaves.Count);
            LeafReaderContext context = leaves[0];
            Scorer scorer = weight.GetScorer(context);
            if (scorer.GetTwoPhaseIterator() == null)
            {
                return new ConstantScoreScorer(score, scoreMode, scorer.GetIterator());
            }
            else
            {
                return new ConstantScoreScorer(score, scoreMode, scorer.GetTwoPhaseIterator());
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
        IBits liveDocs = new AnonymousBits(firstLiveDoc, maxDoc);

        foreach (ScoreMode scoreMode in new ScoreMode[] { ScoreMode.Complete, ScoreMode.TopScores })
        {
            foreach (bool disjunction in new bool[] { false, true })
            {
                DocIdSetIterator disi;
                if (disjunction)
                {
                    disi = DisjunctionDISIApproximation.Of(ListUtils.Of(new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.CompleteNoScores, DocIdSetIterator.Range(0, 5_000)), false), new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.CompleteNoScores, DocIdSetIterator.Range(5_000, maxDoc)), false)), maxDoc);
                }
                else
                {
                    disi = DocIdSetIterator.All(maxDoc);
                }

                ConstantScoreScorer scorer = new ConstantScoreScorer(2F, scoreMode, disi);
                AssertEquals(0, scorer.GetIterator().NextDoc());

                DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
                IList<int> collected = new List<int>();
                for (scorer.NextDocsAndScores(maxDoc, liveDocs, buffer); buffer.Size > 0; scorer.NextDocsAndScores(maxDoc, liveDocs, buffer))
                {
                    for (int i = 0; i < buffer.Size; ++i)
                    {
                        collected.Add(buffer.Docs[i]);
                        AssertEquals(2F, buffer.Features[i], 0F);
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

    private sealed class AnonymousBits(int firstLiveDoc, int maxDoc) : IBits
    {
        public bool Get(int index)
        {
            return index >= firstLiveDoc;
        }

        public int Length => maxDoc;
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
                    subs.Add(new DisiWrapper(new ConstantScoreScorer(1F, ScoreMode.CompleteNoScores, new BitSetIterator(subSet, subSet.Cardinality())), false));
                }

                disi = DisjunctionDISIApproximation.Of(subs, maxDoc);
            }
            else
            {
                disi = new BitSetIterator(matches, matches.Cardinality());
            }

            ScoreMode scoreMode = Random().NextBoolean() ? ScoreMode.Complete : ScoreMode.TopScores;
            Scorer scorer = AssertingScorer.Wrap(new ConstantScoreScorer(2F, scoreMode, disi), true, false);
            scorer.GetIterator().NextDoc();

            DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
            IList<int> collected = new List<int>();
            for (scorer.NextDocsAndScores(maxDoc, liveDocs, buffer); buffer.Size > 0; scorer.NextDocsAndScores(maxDoc, liveDocs, buffer))
            {
                for (int i = 0; i < buffer.Size; ++i)
                {
                    collected.Add(buffer.Docs[i]);
                    AssertEquals(2F, buffer.Features[i], 0F);
                }
            }

            AssertEquals(expected, collected);
        }
    }

    public virtual void TestEarlyTermination()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = 2;
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter iw = new IndexWriter(dir, iwc);
        int numDocs = 50;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            Field f = NewTextField("key", i % 2 == 0 ? "foo bar" : "baz", Field.Store.Yes);
            doc.Add(f);
            iw.AddDocument(doc);
        }

        IndexReader ir = DirectoryReader.Open(iw);
        // Don't use threads so that we can assert on the number of visited hits
        IndexSearcher @is = NewSearcher(ir, true, true, false);
        TopScoreDocCollectorManager c = new TopScoreDocCollectorManager(10, 10);
        TopDocs topDocs = @is.Search(new ConstantScoreQuery(new TermQuery(new Term("key", "foo"))), c);
        AssertEquals(11, topDocs.TotalHits.Value);
        AssertEquals(TotalHitsRelation.GreaterThanOrEqualTo, topDocs.TotalHits.Relation);
        c = new TopScoreDocCollectorManager(10, 10);
        Query query = new BooleanQuery.Builder().Add(new ConstantScoreQuery(new TermQuery(new Term("key", "foo"))), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("key", "bar"))), Occur.Filter).Build();
        topDocs = @is.Search(query, c);
        AssertEquals(11, topDocs.TotalHits.Value);
        AssertEquals(TotalHitsRelation.GreaterThanOrEqualTo, topDocs.TotalHits.Relation);
        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }
}
