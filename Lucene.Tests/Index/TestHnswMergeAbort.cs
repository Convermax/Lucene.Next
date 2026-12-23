using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Codecs;
using Lucene.Codecs.Lucene99;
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

namespace Lucene.Index;
/// <summary>
/// Tests that aborting a merge (e.g. via {@link IndexWriter#rollback()}) promptly interrupts HNSW
/// graph construction instead of blocking until the entire graph is built.
/// </summary>
public class TestHnswMergeAbort : LuceneTestCase
{
    private static readonly int DIM = 96;
    private static readonly int SEGMENTS = 4;
    private static readonly int DOCS_PER_SEGMENT = 12_000;
    private static readonly int BEAM_WIDTH = 250;

    /// <summary>
    /// Every segment carries more than {@code IncrementalHnswGraphMerger#DELETE_PCT_THRESHOLD}
    /// deletions, so no source graph is eligible as a base and the merged graph is rebuilt from
    /// scratch via {@code HnswGraphBuilder#addVectors}.
    /// </summary>
    public virtual void TestRollbackDuringFullRebuildMerge()
    {
        DoTestRollbackDuringMerge(true, new Lucene99HnswVectorsFormat(16, BEAM_WIDTH));
    }

    /// <summary>
    /// All segments are deletion-free, so the merged graph is produced by joining the source graphs
    /// via {@code MergingHnswGraphBuilder}.
    /// </summary>
    public virtual void TestRollbackDuringGraphJoinMerge()
    {
        DoTestRollbackDuringMerge(false, new Lucene99HnswVectorsFormat(16, BEAM_WIDTH));
    }

    /// <summary>
    /// The merged graph is built by {@code HnswConcurrentMergeBuilder} workers ({@code numMergeWorkers
    /// > 1}), which must forward the abort check to every worker.
    /// </summary>
    public virtual void TestRollbackDuringConcurrentMerge()
    {
        ExecutorService mergeExec = Executors.NewFixedThreadPool(2, new NamedThreadFactory("hnsw-merge-worker"));
        try
        {
            DoTestRollbackDuringMerge(true, new Lucene99HnswVectorsFormat(16, BEAM_WIDTH, 2, mergeExec));
        }
        finally
        {
            mergeExec.Shutdown();
            AssertTrue(mergeExec.AwaitTermination(30, TimeUnit.SECONDS));
        }
    }

    private void DoTestRollbackDuringMerge(bool withDeletes, KnnVectorsFormat format)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig cfg = new Lucene.Index.IndexWriterConfig();
            cfg.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
            cfg.SetMergePolicy(NoMergePolicy.INSTANCE);
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, cfg))
            {
                Random r = Random();
                int id = 0;
                for (int s = 0; s < SEGMENTS; s++)
                {
                    for (int i = 0; i < DOCS_PER_SEGMENT; i++, id++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new StringField("id", Convert.ToString(id), Field.Store.NO));
                        float[] v = new float[DIM];
                        for (int j = 0; j < DIM; j++)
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
            InfoStream latching = new AnonymousInfoStream(buildStarted);

            Lucene.Index.IndexWriterConfig cfg2 = new Lucene.Index.IndexWriterConfig();
            cfg2.SetCodec(TestUtil.AlwaysKnnVectorsFormat(format));
            cfg2.SetMergeScheduler(new ConcurrentMergeScheduler());
            cfg2.SetInfoStream(latching);
            Lucene.Index.IndexWriter w2 = new Lucene.Index.IndexWriter(dir, cfg2);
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
            try
            {
                AssertTrue("HNSW graph construction never started", buildStarted.Await(120, TimeUnit.SECONDS));
                long t0 = DummySystem.NanoTime();
                w2.Rollback();
                long rollbackMillis = (DummySystem.NanoTime() - t0) / 1_000_000;
                AssertTrue("rollback() blocked for " + rollbackMillis + " ms waiting for HNSW graph construction to finish", rollbackMillis < 10_000);
            }
            finally
            {
                merger.Join(TimeUnit.MINUTES.ToMillis(5));
                AssertFalse("merge thread did not terminate", merger.IsAlive());
            }
        }
    }

    private sealed class AnonymousInfoStream(CountDownLatch buildStarted) : InfoStream
    {
        public override void Message(string component, string message)
        {
            if ("HNSW".Equals(component) && message.StartsWith("build graph"))
            {
                buildStarted.CountDown();
            }
        }

        public override bool IsEnabled(string component)
        {
            return "HNSW".Equals(component);
        }

        public override void Dispose()
        {
        }
    }
}
