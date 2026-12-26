using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using DocsAndCost = Lucene.Facet.DrillSidewaysScorer.DocsAndCost;
using Strategy = Lucene.Facet.DrillSidewaysScorer.Strategy;

namespace Lucene.Facet;

/// <summary>
/// Tests that each strategy of <see cref="DrillSidewaysScorer"/> collects the expected hits and
/// near-misses, and returns accurate next docs, when a leaf is scored at once or in ranges like with
/// intra-segment concurrency and timeouts.
/// </summary>
public class TestDrillSidewaysScorer : LuceneTestCase
{
    private static readonly int Chunk = 2048;

    public virtual void TestQueryFirstSingleDim()
    {
        DoTestStrategy(0.02, 0.5, 1, false, Strategy.QueryFirst);
    }

    public virtual void TestQueryFirstMultipleDims()
    {
        DoTestStrategy(0.02, 0.5, TestUtil.NextInt(Random(), 2, 4), false, Strategy.QueryFirst);
    }

    public virtual void TestQueryFirstForcedByScoreSubDocsAtOnce()
    {
        // the costs alone would choose UNION
        DoTestStrategy(0.3, 0.3, TestUtil.NextInt(Random(), 1, 4), true, Strategy.QueryFirst);
    }

    public virtual void TestDrillDownAdvance()
    {
        DoTestStrategy(0.9, 0.05, TestUtil.NextInt(Random(), 2, 3), false, Strategy.DrillDownAdvance);
    }

    public virtual void TestUnion()
    {
        DoTestStrategy(0.3, 0.3, TestUtil.NextInt(Random(), 1, 4), false, Strategy.Union);
    }

    private void DoTestStrategy(double baseProbability, double dimProbability, int numDims, bool scoreSubDocsAtOnce, Strategy expectedStrategy)
    {
        // an empty dim leaves no hits, only its near-misses, and needs another dim for the costs to
        // still choose the expected strategy
        int emptyDim = numDims > 1 && Random().NextBoolean() ? Random().NextInt(numDims) : -1;
        double deletedProbability = Random().NextInt(3) * 0.25;
        using (Directory dir = NewDirectory())
        {
            // a single segment covering several windows of the windowed strategies
            int numDocs = TestUtil.NextInt(Random(), 5_000, 20_000);
            // computed from the indexed docs, which keep their doc IDs in the single segment
            IList<int> expectedHits = new List<int>();
            IList<IList<int>> expectedSideways = new List<IList<int>>();
            for (int dim = 0; dim < numDims; dim++)
            {
                expectedSideways.Add(new List<int>());
            }

            IndexWriterConfig iwc = new IndexWriterConfig() { MergePolicy = NoMergePolicy.Instance, MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush, RAMBufferSizeMB = 256 };
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Document doc = new Document();
                    // doc 0 is a hit or a near-miss of the empty dim, so that there is always something to
                    // collect, and windows starting at doc 0 fill their first slot
                    bool firstDoc = i == 0;
                    bool matchesBase = firstDoc || Random().NextDouble() < baseProbability;
                    if (matchesBase)
                    {
                        doc.Add(new StringField("base", "yes", Field.Store.No));
                    }

                    int numMissingDims = 0;
                    int missingDim = -1;
                    for (int dim = 0; dim < numDims; dim++)
                    {
                        if (dim != emptyDim && (firstDoc || Random().NextDouble() < dimProbability))
                        {
                            doc.Add(new StringField("dim" + dim, "yes", Field.Store.No));
                        }
                        else
                        {
                            numMissingDims++;
                            missingDim = dim;
                        }
                    }

                    bool deleted = firstDoc == false && Random().NextDouble() < deletedProbability;
                    if (deleted)
                    {
                        doc.Add(new StringField("deleted", "yes", Field.Store.No));
                    }

                    w.AddDocument(doc);

                    if (matchesBase && deleted == false)
                    {
                        if (numMissingDims == 0)
                        {
                            expectedHits.Add(i);
                            foreach (IList<int> sideways in expectedSideways)
                            {
                                sideways.Add(i);
                            }
                        }
                        else if (numMissingDims == 1)
                        {
                            expectedSideways[missingDim].Add(i);
                        }
                    }
                }

                w.Commit();
                w.DeleteDocuments(new Term("deleted", "yes"));
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(1, reader.Leaves.Count);
                LeafReaderContext context = reader.Leaves.GetFirst();
                IndexSearcher searcher = new IndexSearcher(reader);
                Weight @base = CreateWeight(searcher, new TermQuery(new Term("base", "yes")));
                Weight[] drillDowns = new Weight[numDims];
                for (int dim = 0; dim < numDims; dim++)
                {
                    drillDowns[dim] = CreateWeight(searcher, new TermQuery(new Term("dim" + dim, "yes")));
                }

                IBits liveDocs = context.Reader.LiveDocs;
                AssertEquals(deletedProbability == 0, liveDocs == null);
                int maxDoc = context.Reader.MaxDoc;

                Recorder expected = new Recorder(numDims);
                DrillSidewaysScorer scorer = NewScorer(context, @base, drillDowns, expected, scoreSubDocsAtOnce);
                AssertEquals(expectedStrategy, scorer.strategy);
                AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.Score(expected.main, liveDocs, 0, DocIdSetIterator.NoMoreDocs));
                expected.AssertDocs(expectedHits, expectedSideways);
                TreeSet<int> expectedDocs = expected.AllDocs();

                // split the leaf in partitions that are each scored by a new scorer like when searching
                // with intra-segment concurrency, and score each partition in random windows
                Recorder actual = new Recorder(numDims);
                int partitionMin = 0;
                foreach (int partitionMax in PartitionBounds(maxDoc, new List<int>(expectedDocs)))
                {
                    BulkScorer partitionScorer = AssertingBulkScorer.Wrap(Random(), new CheckingBulkScorer(NewScorer(context, @base, drillDowns, actual, scoreSubDocsAtOnce), expectedDocs, maxDoc), maxDoc);
                    partitionScorer.Score(actual.main, liveDocs, partitionMin, partitionMax);
                    partitionMin = partitionMax;
                }

                actual.AssertDocs(expectedHits, expectedSideways);
                AssertEquals(expected.main.scores, actual.main.scores);

                // nothing to score after the last doc
                Recorder afterLastDoc = new Recorder(numDims);
                AssertEquals(DocIdSetIterator.NoMoreDocs, NewScorer(context, @base, drillDowns, afterLastDoc, scoreSubDocsAtOnce).Score(afterLastDoc.main, liveDocs, maxDoc, DocIdSetIterator.NoMoreDocs));
                AssertTrue(afterLastDoc.AllDocs().IsEmpty);
            }
        }
    }

    /// <summary>
    /// Returns the upper bounds of random partitions of the leaf, which may start or end on the bounds
    /// of the windows of the windowed strategies or on matches, or be empty.
    /// </summary>
    private static IList<int> PartitionBounds(int maxDoc, IList<int> matches)
    {
        TreeSet<int> bounds = new TreeSet<int>();
        int numBounds = Random().NextInt(5);
        for (int i = 0; i < numBounds; i++)
        {
            int bound = (Random().NextInt(4)) switch
            {
                0 => Random().NextInt(maxDoc),
                1 => Random().NextInt(maxDoc / Chunk + 1) * Chunk,
                2 => Random().NextInt(maxDoc / Chunk + 1) * Chunk + Random().NextInt(3) - 1,
                _ => matches[Random().NextInt(matches.Count)] + Random().NextInt(2)
            };
            bounds.Add(Math.Clamp(bound, 0, maxDoc));
        }

        IList<int> partitionMaxs = new List<int>(bounds);
        if (Random().NextInt(10) == 0 && partitionMaxs.IsEmpty() == false)
        {
            // an empty partition
            partitionMaxs.Add(partitionMaxs.GetLast());
        }

        partitionMaxs.Add(DocIdSetIterator.NoMoreDocs);
        return partitionMaxs;
    }

    private Weight CreateWeight(IndexSearcher searcher, Query query)
    {
        if (Random().NextBoolean())
        {
            query = new RandomApproximationQuery(query, Random());
        }

        return searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.Complete, 1);
    }

    /// <summary>
    /// Creates a scorer the same way as <see cref="DrillSidewaysQuery"/>.
    /// </summary>
    private static DrillSidewaysScorer NewScorer(LeafReaderContext context, Weight @base, Weight[] drillDowns, Recorder recorder, bool scoreSubDocsAtOnce)
    {
        DocsAndCost[] dims = new DocsAndCost[drillDowns.Length];
        for (int dim = 0; dim < dims.Length; dim++)
        {
            Scorer scorer = drillDowns[dim].GetScorer(context);
            if (scorer == null)
            {
                scorer = new ConstantScoreScorer(0F, ScoreMode.CompleteNoScores, DocIdSetIterator.Empty());
            }

            dims[dim] = new DocsAndCost(scorer, recorder.sideways[dim]);
        }

        Array.Sort(dims, Comparer<DocsAndCost>.Create((a, b) => a.approximation.Cost.CompareTo(b.approximation.Cost)));
        return new DrillSidewaysScorer(context, @base.GetScorer(context), dims, scoreSubDocsAtOnce);
    }

    /// <summary>
    /// Checks the values returned by <see cref="DrillSidewaysScorer.Score"/>, and sometimes scores an empty
    /// range first.
    /// </summary>
    private class CheckingBulkScorer : BulkScorer
    {
        private readonly BulkScorer @in;
        private readonly TreeSet<int> expectedDocs;
        private readonly int maxDoc;

        internal CheckingBulkScorer(BulkScorer @in, TreeSet<int> expectedDocs, int maxDoc)
        {
            this.@in = @in;
            this.expectedDocs = expectedDocs;
            this.maxDoc = maxDoc;
        }

        public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
        {
            if (Random().NextInt(10) == 0)
            {
                CheckNext(min, @in.Score(collector, acceptDocs, min, min));
            }

            return CheckNext(max, @in.Score(collector, acceptDocs, min, max));
        }

        private int CheckNext(int max, int next)
        {
            AssertTrue("next=" + next + " is before max=" + max, next >= max);
            if (max >= maxDoc)
            {
                AssertEquals(DocIdSetIterator.NoMoreDocs, next);
            }
            // the next hit or near-miss must not be skipped
            int? expectedNext = expectedDocs.Count > 0 && max <= expectedDocs.Max ? expectedDocs.Ceiling(max) : null;
            if (expectedNext != null)
            {
                AssertTrue("next=" + next + " is after the next match=" + expectedNext, next <= expectedNext);
            }

            return next;
        }

        public override long Cost => @in.Cost;
    }

    private class Recorder
    {
        internal readonly RecordingLeafCollector main = new RecordingLeafCollector();
        internal readonly IList<RecordingLeafCollector> sideways = new List<RecordingLeafCollector>();

        internal Recorder(int numDims)
        {
            for (int dim = 0; dim < numDims; dim++)
            {
                sideways.Add(new RecordingLeafCollector());
            }
        }

        internal virtual void AssertDocs(IList<int> hits, IList<IList<int>> sidewaysDocs)
        {
            AssertEquals(hits, main.docs);
            for (int dim = 0; dim < sideways.Count; dim++)
            {
                AssertEquals("dim " + dim, sidewaysDocs[dim], sideways[dim].docs);
            }
        }

        /// <summary>
        /// Returns the docs of all hits and near-misses.
        /// </summary>
        internal virtual TreeSet<int> AllDocs()
        {
            TreeSet<int> docs = new TreeSet<int>(main.docs);
            foreach (RecordingLeafCollector collector in sideways)
            {
                docs.AddAll(collector.docs);
            }

            return docs;
        }
    }

    private class RecordingLeafCollector : ILeafCollector
    {
        internal readonly IList<int> docs = new List<int>();
        internal readonly IList<float> scores = new List<float>();
        private Scorable scorer;

        public virtual void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public virtual void Collect(int doc)
        {
            if (docs.IsEmpty() == false)
            {
                AssertTrue("out of order: " + doc + " after " + docs.GetLast(), doc > docs.GetLast());
            }

            docs.Add(doc);
            scores.Add(scorer.Score());
        }
    }
}
