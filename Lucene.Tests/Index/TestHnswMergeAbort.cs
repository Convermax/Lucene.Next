using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene99;
using Lucene.Documents;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Quantization;

namespace Lucene.Index;

/// <summary>
/// Tests that aborting a merge (e.g. via {@link IndexWriter#rollback()}) interrupts HNSW graph
/// construction instead of building the entire graph.
///
/// <p>The merge thread is held at the start of the graph build until the merge is marked aborted,
/// and the test then asserts that the build never ran to completion, which holds at any segment
/// size. The abort exception is deliberately not asserted on: it is swallowed as expected control
/// flow, and a small unchecked build can finish without ever throwing.
/// </summary>
public class TestHnswMergeAbort : LuceneTestCase
{
    private static readonly int Dim = 96;
    private static readonly int Segments = 4;
    private static readonly int DocsPerSegment = 1_000;
    private static readonly int BeamWidth = 100;
    // always build a graph, no matter how small the segment is
    private static readonly int TinySegmentsThreshold = 0;
    private static readonly int LiveDocsAfterDeletes = Segments * DocsPerSegment / 2;

    /// <summary>
    /// Every segment carries more than {@code IncrementalHnswGraphMerger#DeletePctThreshold}
    /// deletions, so no source graph is eligible as a base and the merged graph is rebuilt from
    /// scratch via {@code HnswGraphBuilder#addVectors}.
    /// </summary>
    public virtual void TestRollbackDuringFullRebuildMerge()
    {
        DoTestRollbackDuringMerge(true, new Lucene99HnswVectorsFormat(16, BeamWidth, TinySegmentsThreshold), "build graph from " + LiveDocsAfterDeletes + " vectors");
    }

    /// <summary>
    /// All segments are deletion-free, so the merged graph is produced by joining the source graphs
    /// via {@code MergingHnswGraphBuilder}.
    /// </summary>
    public virtual void TestRollbackDuringGraphJoinMerge()
    {
        DoTestRollbackDuringMerge(false, new Lucene99HnswVectorsFormat(16, BeamWidth, TinySegmentsThreshold), "build graph from merging " + Segments + " graphs");
    }

    /// <summary>
    /// The merged graph is built by {@code HnswConcurrentMergeBuilder} workers ({@code numMergeWorkers
    /// > 1}), which must forward the abort check to every worker. The first worker to insert a node
    /// trips the forwarded check.
    /// </summary>
    public virtual void TestRollbackDuringConcurrentMerge()
    {
        ExecutorService mergeExec = Executors.NewFixedThreadPool(2, new NamedThreadFactory("hnsw-merge-worker"));
        try
        {
            DoTestRollbackDuringMerge(true, new Lucene99HnswVectorsFormat(16, BeamWidth, 2, mergeExec, TinySegmentsThreshold), "build graph from " + LiveDocsAfterDeletes + " vectors, with 2 workers");
        }
        finally
        {
            mergeExec.Shutdown();
            AssertTrue(mergeExec.AwaitTermination(30, TimeUnit.Seconds));
        }
    }

    /// <summary>
    /// Verifies that aborting an asymmetric scalar merge releases the query-side temporary file
    /// prepared for its graph scorer.
    /// </summary>
    public virtual void TestRollbackDuringQuantizedMerge()
    {
        DoTestRollbackDuringMerge(true, new Lucene104HnswScalarQuantizedVectorsFormat(ScalarEncoding.SingleBitQueryNibble, 16, BeamWidth, 1, null, TinySegmentsThreshold), "build graph from " + LiveDocsAfterDeletes + " vectors");
    }

    private void DoTestRollbackDuringMerge(bool withDeletes, KnnVectorsFormat format, string expectedBuildStart)
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig cfg = new IndexWriterConfig();
            cfg.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
            cfg.SetMergePolicy(NoMergePolicy.Instance);
            using (IndexWriter w = new IndexWriter(dir, cfg))
            {
                Random r = Random();
                int id = 0;
                for (int s = 0; s < Segments; s++)
                {
                    for (int i = 0; i < DocsPerSegment; i++, id++)
                    {
                        Document doc = new Document();
                        doc.Add(new StringField("id", Convert.ToString(id), Field.Store.No));
                        float[] v = new float[Dim];
                        for (int j = 0; j < Dim; j++)
                        {
                            v[j] = r.NextFloat();
                        }

                        doc.Add(new KnnFloatVectorField("v", v));
                        w.AddDocument(doc);
                    }

                    w.Flush();
                }

                if (withDeletes)
                {
                    // delete half of every segment, above the 40% base-graph eligibility threshold
                    for (int d = 0; d < id; d += 2)
                    {
                        w.DeleteDocuments(new Term("id", Convert.ToString(d)));
                    }
                }

                w.Commit();
            }

            CountDownLatch buildStarted = new CountDownLatch(1);
            CountDownLatch mergeAborted = new CountDownLatch(1);
            AtomicBoolean releasedAfterAbort = new AtomicBoolean();
            IList<string> hnswMessages = new List<string>();
            InfoStream latching = new AnonymousInfoStream(hnswMessages, buildStarted, releasedAfterAbort, mergeAborted);

            IndexWriterConfig cfg2 = new IndexWriterConfig();
            cfg2.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
            cfg2.SetMergeScheduler(new ConcurrentMergeScheduler());
            cfg2.SetInfoStream(latching);
            IndexWriter w2 = new IndexWriter(dir, cfg2);
            AtomicReference<Exception> mergeFailure = new AtomicReference<Exception>();
            ThreadWrapper merger = new ThreadWrapper(() =>
            {
                try
                {
                    w2.ForceMerge(1);
                }
                catch (Exception t)
                {
                    mergeFailure.Set(t);
                }
            });
            merger.Start();
            IList<string> midMerge = ListUtils.Of<string>();
            try
            {
                AssertTrue("HNSW graph construction never started", buildStarted.Await(120, TimeUnit.Seconds));
                // Capture the handoff while the graph build is parked. If no tragedy is recorded, rollback
                // can delete an unreferenced temporary file, so the final listing alone cannot prove
                // cleanup. MockDirectoryWrapper also fails on close if the handoff remains open.
                midMerge = TempFiles(dir);
                if (format is Lucene104HnswScalarQuantizedVectorsFormat)
                {
                    AssertFalse("the quantized merge wrote no hand-off file for the abort to release", midMerge.IsEmpty());
                }

                w2.Rollback();
                AssertTrue("merge thread was not released by the abort signal", releasedAfterAbort.Get());
                lock (hnswMessages)
                {
                    string buildStart = null;
                    foreach (string message in hnswMessages)
                    {
                        if (message.StartsWith("build graph"))
                        {
                            buildStart = message;
                            break;
                        }
                    }

                    AssertNotNull("no graph build started", buildStart);
                    AssertTrue("merge took an unexpected graph build path: " + buildStart, buildStart.StartsWith(expectedBuildStart));
                    foreach (string message in hnswMessages)
                    {
                        AssertFalse("HNSW graph build ran to completion despite the aborted merge: " + message, message.StartsWith("addVectors [") || message.StartsWith("merge completed:"));
                    }
                }
            }
            finally
            {
                merger.Join(TimeUnit.Minutes.ToMillis(5));
                AssertFalse("merge thread did not terminate", merger.IsAlive());
            }

            AssertEquals("a temporary file outlived the aborted merge, which had " + JavaText.Format(midMerge) + " mid-build", ListUtils.Of<string>(), TempFiles(dir));
        }
    }

    private sealed class AnonymousInfoStream(IList<string> hnswMessages, CountDownLatch buildStarted, AtomicBoolean releasedAfterAbort, CountDownLatch mergeAborted) : InfoStream
    {
        public override void Message(string component, string message)
        {
            if ("HNSW".Equals(component))
            {
                lock (hnswMessages)
                {
                    hnswMessages.Add(message);
                }

                if (message.StartsWith("build graph") && buildStarted.GetCount() > 0)
                {
                    buildStarted.CountDown();
                    // hold the merge thread until the merge is marked aborted, so the abort
                    // always lands mid-build
                    try
                    {
                        releasedAfterAbort.Set(mergeAborted.Await(2, TimeUnit.Minutes));
                    }
                    catch (System.Threading.ThreadInterruptedException e)
                    {
                        throw new Lucene.Util.ThreadInterruptedException(e);
                    }
                }
            }
            else if ("IW".Equals(component) && message.StartsWith("now wait for"))
            {
                // IndexWriter#abortMerges emits this after marking every running merge aborted
                mergeAborted.CountDown();
            }
        }

        public override bool IsEnabled(string component)
        {
            return "HNSW".Equals(component) || "IW".Equals(component);
        }

        public override void Dispose()
        {
        }
    }

    private static IList<string> TempFiles(Directory dir)
    {
        IList<string> temps = new List<string>();
        foreach (string file in dir.ListAll())
        {
            if (file.EndsWith(".tmp"))
            {
                temps.Add(file);
            }
        }

        return temps;
    }
}
