using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using static Lucene.Codecs.Hnsw.FlatVectorsWriter;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util.Hnsw;
using Lucene.Util.Quantization;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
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

namespace Lucene.Codecs.Lucene104;
/// <summary>
/// Tests writer-produced merge scorer data for asymmetric scalar encodings. The writer creates
/// query-side records while writing merged vectors, avoiding the reader's second quantization pass.
///
/// <p>The tests pin that the read-back is gone, compare both paths' output, and verify that handoff
/// files do not outlive their merge. {@code TestHnswMergeAbort#testRollbackDuringQuantizedMerge}
/// covers aborts after the scorer supplier takes ownership.
/// </summary>
public class TestLucene104ScalarQuantizedMergeScorer : LuceneTestCase
{
    private static readonly int DIM = 64;

    private static readonly int DOCS_PER_SEGMENT = 50;

    /// <summary>
    /// Segment size that stays below the default HNSW graph threshold when two segments merge.
    /// </summary>
    private static readonly int TINY_SEGMENT_DOCS = 200;

    private static readonly int MAX_CONN = 16;
    private static readonly int BEAM_WIDTH = 32;

    /// <summary>
    /// A threshold of 0 makes every merge build a graph, so the merge scorer is always requested.
    /// </summary>
    private static readonly int ALWAYS_GRAPH = 0;

    private static readonly FlatVectorsFormat RAW_FORMAT = new Lucene99FlatVectorsFormat(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());
    private static readonly Lucene104ScalarQuantizedVectorScorer QUANTIZED_SCORER = new Lucene104ScalarQuantizedVectorScorer(FlatVectorScorerUtil.GetLucene99FlatVectorsScorer());

    private static IList<ScalarEncoding> AsymmetricEncodings()
    {
        IList<ScalarEncoding> encodings = new List<ScalarEncoding>();
        foreach (ScalarEncoding encoding in Enum.GetValues<ScalarEncoding>())
        {
            if (encoding.IsAsymmetric())
            {
                encodings.Add(encoding);
            }
        }

        AssertFalse("no asymmetric encoding to test", encodings.IsEmpty());
        return encodings;
    }

    /// <summary>
    /// The shipped format: the writer prepares the merge scorer's records.
    /// </summary>
    private static KnnVectorsFormat WriterPathFormat(ScalarEncoding encoding, int threshold)
    {
        return new Lucene104HnswScalarQuantizedVectorsFormat(encoding, MAX_CONN, BEAM_WIDTH, 1, null, threshold);
    }

    /// <summary>
    /// Returns the same on-disk format with writer preparation disabled, forcing the {@code
    /// QuantizedVectorsReader} fallback. Tests use it as a read-back control and to retain fallback
    /// coverage.
    /// </summary>
    private static KnnVectorsFormat ReaderPathFormat(ScalarEncoding encoding, int threshold)
    {
        return new HnswOverFlatFormat(new NoPrepareFlatFormat(encoding), threshold);
    }

    /// <summary>
    /// Verifies that the writer path does not read the merged raw float vectors back; the graph build
    /// still streams the merged quantized records. Opening the merged reader still reads the raw
    /// vector header and checksum, so the limit is one vector rather than zero bytes.
    ///
    /// <p>The reader fallback is a positive control and must stream the entire merged raw vector file.
    /// </summary>
    public virtual void TestMergeDoesNotReadMergedVectorsBack()
    {
        foreach (ScalarEncoding encoding in AsymmetricEncodings())
        {
            foreach (VectorSimilarityFunction similarity in new VectorSimilarityFunction[] { VectorSimilarityFunction.EUCLIDEAN, VectorSimilarityFunction.COSINE })
            {
                MergeCounts counts = RunMerge(WriterPathFormat(encoding, ALWAYS_GRAPH), similarity, true, true);
                AssertTrue("the merge read the merged vectors back: " + counts.mergedRawBytesRead + " bytes of " + encoding + "/" + similarity, counts.mergedRawBytesRead < (long)DIM * sizeof(float));
            }

            MergeCounts fallback = RunMerge(ReaderPathFormat(encoding, ALWAYS_GRAPH), VectorSimilarityFunction.EUCLIDEAN, true, true);
            AssertTrue("the reader fallback did not stream the merged vectors back: " + fallback.mergedRawBytesRead + " bytes for " + encoding, fallback.mergedRawBytesRead >= (long)DIM * sizeof(float) * 2 * DOCS_PER_SEGMENT);
        }
    }

    /// <summary>
    /// Verifies that a reader wrapping this format's reader still consumes the hand-off, as long as it
    /// unwraps to it: the merge does not read the merged vectors back.
    /// </summary>
    public virtual void TestHandOffServesAWrappingReader()
    {
        ScalarEncoding encoding = RandomAsymmetricEncoding();
        MergeCounts counts = RunMerge(new HnswOverFlatFormat(new WrappingFlatFormat(encoding), ALWAYS_GRAPH), VectorSimilarityFunction.EUCLIDEAN, true, true);
        AssertTrue("the merge read the merged vectors back through the wrapper: " + counts.mergedRawBytesRead + " bytes for " + encoding, counts.mergedRawBytesRead < (long)DIM * sizeof(float));
    }

    /// <summary>
    /// Verifies that writer and reader paths produce identical quantized vector data and HNSW graphs.
    /// One {@code multiScalarQuantize} call must match separate index-side and query-side {@code
    /// scalarQuantize} calls.
    ///
    /// <p>The sorted index and sparse second vector field exercise non-dense merged order. Non-unit
    /// COSINE vectors exercise query-side normalization.
    /// </summary>
    public virtual void TestGraphIsIdenticalToTheReaderFallback()
    {
        foreach (ScalarEncoding encoding in AsymmetricEncodings())
        {
            foreach (VectorSimilarityFunction similarity in Enum.GetValues<VectorSimilarityFunction>())
            {
                AssertBothPathsWriteTheSameFiles(encoding, similarity, ListUtils.Of<string>(), VECTOR_EXTENSIONS);
            }
        }
    }

    /// <summary>
    /// Verifies that writer and reader paths produce identical vector records when deletions change
    /// merged ordinals.
    ///
    /// <p>The graph is excluded because HNSW output is not reproducible across otherwise identical
    /// merges that drop documents.
    /// </summary>
    public virtual void TestMergedRecordsAreIdenticalWithDeletions()
    {
        foreach (ScalarEncoding encoding in AsymmetricEncodings())
        {
            VectorSimilarityFunction similarity = RandomPicks.RandomFrom(Random(), Enum.GetValues<VectorSimilarityFunction>());
            IList<string> deleted = new List<string>();
            for (int i = 0; i < 2 * DOCS_PER_SEGMENT; i++)
            {
                if (Random().NextInt(10) == 0)
                {
                    deleted.Add(Convert.ToString(i));
                }
            }

            AssertBothPathsWriteTheSameFiles(encoding, similarity, deleted, RECORD_EXTENSIONS);
        }
    }

    private void AssertBothPathsWriteTheSameFiles(ScalarEncoding encoding, VectorSimilarityFunction similarity, IList<string> deleted, HashSet<string> compared)
    {
        long savedSeed = HnswGraphBuilder.randSeed;
        try
        {
            float[][] vectors = RandomVectors(2 * DOCS_PER_SEGMENT, similarity);
            long seed = Random().NextLong();
            HnswGraphBuilder.randSeed = seed;
            Dictionary<string, byte[]> writerPath = MergedVectorFiles(WriterPathFormat(encoding, ALWAYS_GRAPH), vectors, similarity, deleted);
            HnswGraphBuilder.randSeed = seed;
            Dictionary<string, byte[]> readerPath = MergedVectorFiles(ReaderPathFormat(encoding, ALWAYS_GRAPH), vectors, similarity, deleted);
            AssertEquals("different files were written for " + encoding + "/" + similarity, writerPath.KeySet(), readerPath.KeySet());
            foreach (string extension in compared)
            {
                AssertArrayEquals("the body of the merged ." + extension + " file, header and footer aside, differs for " + encoding + "/" + similarity, writerPath.GetValueOrDefault(extension), readerPath.GetValueOrDefault(extension));
            }
        }
        finally
        {
            HnswGraphBuilder.randSeed = savedSeed;
        }
    }

    /// <summary>
    /// Verifies that a merge with no graph never creates a handoff file. This covers an HNSW merge
    /// rejected by the graph-size predicate and a flat merge that supplies no predicate to the
    /// two-argument merge method.
    ///
    /// <p>The file must never be created, not merely cleaned up.
    /// </summary>
    public virtual void TestNoHandOffWhenNoGraphIsBuilt()
    {
        foreach (ScalarEncoding encoding in AsymmetricEncodings())
        {
            MergeCounts belowThreshold = RunMerge(WriterPathFormat(encoding, Lucene99HnswVectorsFormat.HNSW_GRAPH_THRESHOLD), VectorSimilarityFunction.EUCLIDEAN, false, true, TINY_SEGMENT_DOCS);
            AssertEquals("a hand-off file was created for a merge that builds no graph: " + belowThreshold.handOffs, ListUtils.Of<string>(), belowThreshold.handOffs);

            MergeCounts flatOnly = RunMerge(new Lucene104ScalarQuantizedVectorsFormat(encoding), VectorSimilarityFunction.EUCLIDEAN, false, false);
            AssertEquals("the flat format prepared merge scorer data nobody can ask for: " + flatOnly.handOffs, ListUtils.Of<string>(), flatOnly.handOffs);
        }
    }

    /// <summary>
    /// Verifies that {@link IndexWriter#addIndexes(CodecReader...)} merges readers whose field numbers
    /// differ from their underlying segments. The flat writer must resolve the field by name.
    /// </summary>
    public virtual void TestMergeOfRenumberedCodecReaders()
    {
        ScalarEncoding encoding = RandomAsymmetricEncoding();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(WriterPathFormat(encoding, ALWAYS_GRAPH))).SetUseCompoundFile(false);
        config.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        using (Lucene.Store.Directory source = NewDirectory())
        using (Lucene.Store.Directory target = NewDirectory())
        {
            float[][] vectors = RandomVectors(2 * DOCS_PER_SEGMENT, VectorSimilarityFunction.EUCLIDEAN);
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(source, config))
            {
                for (int i = 0; i < vectors.Length; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    for (int f = 0; f < 5; f++)
                    {
                        doc.Add(new StringField("s" + f, Convert.ToString(i % 7), Field.Store.NO));
                    }

                    doc.Add(new KnnFloatVectorField("v", vectors[i], VectorSimilarityFunction.EUCLIDEAN));
                    writer.AddDocument(doc);
                    if (i == DOCS_PER_SEGMENT - 1)
                    {
                        writer.Commit();
                    }
                }

                writer.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(source))
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(target, new Lucene.Index.IndexWriterConfig().SetCodec(config.GetCodec()).SetUseCompoundFile(false)))
            {
                IList<CodecReader> readers = new List<CodecReader>();
                foreach (LeafReaderContext context in reader.Leaves())
                {
                    readers.Add(Renumbered((CodecReader)context.Reader()));
                }

                AssertEquals(2, readers.Count);
                writer.AddIndexes(readers.ToArray());
                writer.ForceMerge(1);
            }

            AssertNoTempFiles(target);
            using (DirectoryReader reader = DirectoryReader.Open(target))
            {
                AssertEquals(vectors.Length, reader.NumDocs());
                KnnVectorsReader vectorsReader = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader().UnwrapReaderForField("v");
                HnswGraph graph = ((HnswGraphProvider)vectorsReader).GetGraph("v");
                AssertNotNull("the merged segment has no graph", graph);
                AssertEquals(vectors.Length, graph.Size());
            }
        }
    }

    /// <summary>
    /// Verifies that each handoff supplies at most one scorer. Closing it after transfer is a no-op,
    /// and later supplier requests fail.
    /// </summary>
    public virtual void TestHandOffIsSingleUse()
    {
        ScalarEncoding encoding = RandomAsymmetricEncoding();
        IList<MergeScorerData> handles = new List<MergeScorerData>();
        RunMerge(new HnswOverFlatFormat(new CapturingFlatFormat(encoding, handles), ALWAYS_GRAPH), VectorSimilarityFunction.EUCLIDEAN, true, true);
        AssertEquals("the merge prepared no hand-off to test", 1, handles.Count);
        MergeScorerData handle = handles[0];
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => handle.ScorerSupplier(null));
        handle.Dispose();
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => handle.ScorerSupplier(null));
    }

    /// <summary>
    /// Verifies that a phase-one failure releases an earlier field's unconsumed handoff. The second
    /// field fails before the first field's deferred graph work runs, so closing the handle must
    /// remove its temporary file.
    /// </summary>
    public virtual void TestPhaseOneFailureLeavesNoHandOff()
    {
        ScalarEncoding encoding = RandomAsymmetricEncoding();
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory())
        {
            AssertMergeFailsWithoutLeftovers(dir, encoding, false);
        }
    }

    private sealed class AnonymousFilterDirectory() : FilterDirectory(NewDirectory())
    {
        private readonly AtomicBoolean firstHandOff = new AtomicBoolean(true);

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
        {
            if ("queries".Equals(suffix) && firstHandOff.CompareAndSet(true, false) == false)
            {
                throw new System.IO.IOException("simulated failure creating the second hand-off file");
            }

            return base.CreateTempOutput(prefix, suffix, context);
        }
    }

    /// <summary>
    /// Verifies that failure while reopening merged quantized vectors releases the handoff before its
    /// scorer supplier consumes it.
    /// </summary>
    public virtual void TestHandOffIsReleasedWhenItIsNeverConsumed()
    {
        ScalarEncoding encoding = RandomAsymmetricEncoding();
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory1())
        {
            AssertMergeFailsWithoutLeftovers(dir, encoding, true);
        }
    }

    private sealed class AnonymousFilterDirectory1() : FilterDirectory(NewDirectory())
    {
        private readonly AtomicBoolean handedOff = new AtomicBoolean();

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
        {
            Lucene.Store.IndexOutput @out = base.CreateTempOutput(prefix, suffix, context);
            if ("queries".Equals(suffix))
            {
                handedOff.Set(true);
            }

            return @out;
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            // the merged quantized vectors are opened when the graph build reopens the segment,
            // which is before the handle is asked for anything
            if (handedOff.Get() && name.EndsWith("." + Lucene104ScalarQuantizedVectorsFormat.VECTOR_DATA_EXTENSION))
            {
                throw new System.IO.IOException("simulated failure reopening the merged quantized vectors");
            }

            return base.OpenInput(name, context);
        }
    }

    /// <summary>
    /// Verifies that the handoff is deleted when its scorer cannot open the temporary file.
    /// </summary>
    public virtual void TestPhaseTwoFailureLeavesNoHandOff()
    {
        ScalarEncoding encoding = RandomAsymmetricEncoding();
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory2())
        {
            AssertMergeFailsWithoutLeftovers(dir, encoding, true);
        }
    }

    private sealed class AnonymousFilterDirectory2() : FilterDirectory(NewDirectory())
    {
        public override IndexInput OpenInput(string name, IOContext context)
        {
            if (name.Contains("queries"))
            {
                throw new System.IO.IOException("simulated failure opening the hand-off file");
            }

            return base.OpenInput(name, context);
        }
    }

    /// <summary>
    /// Verifies that a metadata-write failure deletes the handoff after its records are written but
    /// before it is returned to {@link Lucene99HnswVectorsWriter}. Only the flat writer knows the
    /// temporary file exists in this interval.
    /// </summary>
    public virtual void TestMetaFailureLeavesNoHandOff()
    {
        ScalarEncoding encoding = RandomAsymmetricEncoding();
        using (Lucene.Store.Directory dir = new AnonymousFilterDirectory3())
        {
            AssertMergeFailsWithoutLeftovers(dir, encoding, true);
        }
    }

    private sealed class AnonymousFilterDirectory3() : FilterDirectory(NewDirectory())
    {
        private readonly AtomicBoolean handedOff = new AtomicBoolean();

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
        {
            Lucene.Store.IndexOutput @out = base.CreateTempOutput(prefix, suffix, context);
            if ("queries".Equals(suffix))
            {
                // Start failing metadata writes only after the handoff file has been created.
                handedOff.Set(true);
            }

            return @out;
        }

        public override Lucene.Store.IndexOutput CreateOutput(string name, IOContext context)
        {
            Lucene.Store.IndexOutput @out = base.CreateOutput(name, context);
            if (name.EndsWith("." + Lucene104ScalarQuantizedVectorsFormat.META_EXTENSION) == false)
            {
                return @out;
            }

            return new AnonymousFilterIndexOutput(this, name, @out);
        }

        private sealed class AnonymousFilterIndexOutput(AnonymousFilterDirectory3 pclass, string name, Lucene.Store.IndexOutput @out) : FilterIndexOutput("failing quantized meta", name, @out)
        {
            public override void WriteByte(byte b)
            {
                FailIfHandedOff();
                base.WriteByte(b);
            }

            public override void WriteBytes(byte[] b, int offset, int length)
            {
                FailIfHandedOff();
                base.WriteBytes(b, offset, length);
            }

            private void FailIfHandedOff()
            {
                if (pclass.handedOff.Get())
                {
                    throw new System.IO.IOException("simulated failure writing the quantized meta");
                }
            }
        }
    }

    /// <summary>
    /// Runs a failing merge of one or two vector fields and verifies that the simulated failure is the
    /// one raised and that no temporary files remain.
    /// </summary>
    private void AssertMergeFailsWithoutLeftovers(Lucene.Store.Directory dir, ScalarEncoding encoding, bool singleField)
    {
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(WriterPathFormat(encoding, ALWAYS_GRAPH))).SetMergeScheduler(new SerialMergeScheduler()).SetUseCompoundFile(false);
        config.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        try
        {
            float[][] vectors = RandomVectors(2 * DOCS_PER_SEGMENT, VectorSimilarityFunction.EUCLIDEAN);
            for (int i = 0; i < vectors.Length; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField("v", vectors[i], VectorSimilarityFunction.EUCLIDEAN));
                if (singleField == false)
                {
                    doc.Add(new KnnFloatVectorField("w", vectors[vectors.Length - 1 - i], VectorSimilarityFunction.EUCLIDEAN));
                }

                writer.AddDocument(doc);
                if (i == DOCS_PER_SEGMENT - 1)
                {
                    writer.Commit();
                }
            }

            writer.Commit();
            Exception failure = ExpectThrows<Exception>(typeof(Exception), () => writer.ForceMerge(1));
            bool simulated = false;
            for (Exception t = failure; t != null && simulated == false; t = t.GetCause())
            {
                simulated = Convert.ToString(t.GetMessage()).Contains("simulated failure");
            }

            AssertTrue("unexpected merge failure: " + failure, simulated);
            // Check before rollback. When no tragedy is recorded, rollback sweeps unreferenced temporary
            // files and could hide a merge cleanup failure.
            AssertNoTempFiles(dir);
        }
        finally
        {
            // the writer may already be unusable after the failed merge, so this is best effort
            IOUtils.CloseWhileHandlingException(WrapperUtils.Create(writer.Rollback));
        }
    }

    private ScalarEncoding RandomAsymmetricEncoding()
    {
        IList<ScalarEncoding> encodings = AsymmetricEncodings();
        return encodings[Random().NextInt(encodings.Count)];
    }

    private static void AssertNoTempFiles(Lucene.Store.Directory dir)
    {
        foreach (string file in dir.ListAll())
        {
            AssertFalse("a temporary file outlived the merge: " + file, file.EndsWith(".tmp"));
        }
    }

    /// <summary>
    /// Returns the same leaf with every field assigned a number unused by its segment.
    /// </summary>
    private static CodecReader Renumbered(CodecReader reader)
    {
        IList<FieldInfo> renumbered = new List<FieldInfo>();
        foreach (FieldInfo info in reader.GetFieldInfos())
        {
            renumbered.Add(new FieldInfo(info.name, info.number + 100, info.HasTermVectors(), info.OmitsNorms(), info.HasPayloads(), info.GetIndexOptions(), info.GetDocValuesType(), info.DocValuesSkipIndexType(), info.GetDocValuesGen(), info.Attributes(), info.GetPointDimensionCount(), info.GetPointIndexDimensionCount(), info.GetPointNumBytes(), info.GetVectorDimension(), info.GetVectorEncoding(), info.GetVectorSimilarityFunction(), info.IsSoftDeletesField(), info.IsParentField()));
        }

        FieldInfos fieldInfos = new FieldInfos(renumbered.ToArray());
        return new AnonymousFilterCodecReader(fieldInfos, reader);
    }

    private sealed class AnonymousFilterCodecReader(FieldInfos fieldInfos, CodecReader reader) : FilterCodecReader(reader)
    {
        public override FieldInfos GetFieldInfos()
        {
            return fieldInfos;
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    private record MergeCounts(long mergedRawBytesRead, IList<string> handOffs)
    {
    }

    private MergeCounts RunMerge(KnnVectorsFormat format, VectorSimilarityFunction similarity, bool expectGraph, bool hnsw)
    {
        return RunMerge(format, similarity, expectGraph, hnsw, DOCS_PER_SEGMENT);
    }

    /// <summary>
    /// Indexes two segments, merges them, and reports what the merge read and what it created.
    /// </summary>
    /// <param name = "expectGraph">whether the merge is expected to build a graph</param>
    /// <param name = "hnsw">whether the format is an HNSW format at all (a flat format builds no graph and has
    /// no reader to ask about one)</param>
    private MergeCounts RunMerge(KnnVectorsFormat format, VectorSimilarityFunction similarity, bool expectGraph, bool hnsw, int docsPerSegment)
    {
        float[][] vectors = RandomVectors(2 * docsPerSegment, similarity);
        using (ReadCountingDirectory dir = new ReadCountingDirectory(NewDirectory()))
        {
            Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(format)) /* keep the raw vector file a file of its own rather than a region of a .cfs */ .SetUseCompoundFile(false);
            config.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config))
            {
                for (int i = 0; i < vectors.Length; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("v", vectors[i], similarity));
                    writer.AddDocument(doc);
                    if (i == docsPerSegment - 1)
                    {
                        writer.Commit();
                    }
                }

                writer.Commit();
                SegmentInfos beforeMerge = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals("expected two segments to merge", 2, beforeMerge.Size());
                long sourceRawBytes = 0;
                foreach (SegmentCommitInfo info in beforeMerge)
                {
                    foreach (string file in info.Files())
                    {
                        if (file.EndsWith(".vec"))
                        {
                            sourceRawBytes += dir.FileLength(file);
                        }
                    }
                }

                dir.ResetCounts();

                writer.ForceMerge(1);
                writer.Commit();

                SegmentInfos afterMerge = SegmentInfos.ReadLatestCommit(dir);
                AssertEquals("expected one segment after the merge", 1, afterMerge.Size());
                SegmentCommitInfo merged = afterMerge.Info(0);
                string mergedRaw = null;
                foreach (string file in merged.Files())
                {
                    AssertFalse("a temporary file became a segment file: " + file, file.EndsWith(".tmp"));
                    if (file.EndsWith(".vec"))
                    {
                        mergedRaw = file;
                    }
                }

                AssertNotNull("the merged segment has no raw vector file", mergedRaw);
                AssertNoTempFiles(dir);

                long sourceRead = 0;
                foreach (SegmentCommitInfo info in beforeMerge)
                {
                    foreach (string file in info.Files())
                    {
                        if (file.EndsWith(".vec"))
                        {
                            sourceRead += dir.BytesRead(file);
                        }
                    }
                }
                // positive control for the counter: the merge did read the source vectors, in full
                AssertTrue("the byte counter saw no read of the source vectors: " + sourceRead, sourceRead >= sourceRawBytes);

                if (hnsw)
                {
                    using (DirectoryReader reader = DirectoryReader.Open(writer))
                    {
                        KnnVectorsReader vectorsReader = ((CodecReader)GetOnlyLeafReader(reader)).GetVectorReader().UnwrapReaderForField("v");
                        HnswGraph graph = ((HnswGraphProvider)vectorsReader).GetGraph("v");
                        AssertEquals("graph presence", expectGraph, graph != null && graph.Size() > 0);
                    }
                }

                return new MergeCounts(dir.BytesRead(mergedRaw), dir.HandOffsCreated());
            }
        }
    }

    /// <summary>
    /// Merges two segments and returns merged vector-file bodies keyed by extension. Headers and
    /// footers are omitted because random segment IDs and their checksums differ between equivalent
    /// indexes.
    ///
    /// <p>The index is sorted, a second vector field is sparse, and documents named by {@code deleted}
    /// are removed before the merge.
    /// </summary>
    private Dictionary<string, byte[]> MergedVectorFiles(KnnVectorsFormat format, float[][] vectors, VectorSimilarityFunction similarity, IList<string> deleted)
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(format)).SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG))) /* the two arms have to meet the same segments, so nothing may merge in the background */ .SetMergeScheduler(new SerialMergeScheduler()).SetUseCompoundFile(false);
            config.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config))
            {
                for (int i = 0; i < vectors.Length; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
                    doc.Add(new NumericDocValuesField("sort", (i * 7919L) % 1000));
                    doc.Add(new KnnFloatVectorField("v", vectors[i], similarity));
                    if (i % 3 == 0)
                    {
                        doc.Add(new KnnFloatVectorField("w", vectors[vectors.Length - 1 - i], similarity));
                    }

                    writer.AddDocument(doc);
                    if (i == vectors.Length / 2 - 1)
                    {
                        writer.Commit();
                    }
                }

                writer.Commit();
                foreach (string id in deleted)
                {
                    writer.DeleteDocuments(new Term("id", id));
                }

                writer.Commit();
                writer.ForceMerge(1);
                writer.Commit();
            }

            SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, infos.Size());
            Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
            foreach (string file in infos.Info(0).Files())
            {
                string extension = file.Substring(file.LastIndexOf('.') + 1);
                if (VECTOR_EXTENSIONS.Contains(extension))
                {
                    files.Put(extension, FileBody(dir, file));
                }
            }

            AssertTrue("no raw vectors were written", files.ContainsKey("vec"));
            AssertTrue("no quantized vectors were written", files.ContainsKey("veq"));
            AssertTrue("no graph was written, so this compares nothing", files.GetValueOrDefault("vex").Length > 0);
            return files;
        }
    }

    /// <summary>
    /// Vector record files, excluding the HNSW graph.
    /// </summary>
    private static readonly HashSet<string> RECORD_EXTENSIONS = Set.Of("vec", "veq", "vemq");

    private static readonly HashSet<string> VECTOR_EXTENSIONS = Set.Of("vec", "veq", "vemq", "vex");

    /// <summary>
    /// The bytes of a codec file between its index header and its footer.
    /// </summary>
    private static byte[] FileBody(Lucene.Store.Directory dir, string file)
    {
        using (IndexInput @in = dir.OpenInput(file, IOContext.READONCE))
        {
            @in.ReadInt(); // magic
            @in.ReadString(); // codec name
            @in.ReadInt(); // version
            @in.SkipBytes(StringHelper.ID_LENGTH);
            @in.SkipBytes(@in.ReadByte() & 0xFF); // segment suffix
            long start = @in.GetFilePointer();
            long length = @in.Length() - CodecUtil.FooterLength() - start;
            byte[] body = new byte[MathUtils.ToIntExact(length)];
            @in.ReadBytes(body, 0, body.Length);
            return body;
        }
    }

    private float[][] RandomVectors(int count, VectorSimilarityFunction similarity)
    {
        float[][] vectors = new float[count][];
        for (int i = 0; i < count; i++)
        {
            float[] vector = new float[DIM];
            for (int j = 0; j < DIM; j++)
            {
                vector[j] = Random().NextFloat() * 2 - 1;
            }

            if (similarity == VectorSimilarityFunction.DOT_PRODUCT)
            {
                // DOT_PRODUCT requires unit vectors; leave COSINE non-unit to exercise normalization.
                VectorUtil.L2normalize(vector);
            }
            else if (similarity == VectorSimilarityFunction.COSINE)
            {
                for (int j = 0; j < DIM; j++)
                {
                    vector[j] *= 5F;
                }
            }

            vectors[i] = vector;
        }

        return vectors;
    }

    /// <summary>
    /// Counts every byte read from every file, through clones and slices, and names files created.
    /// </summary>
    private class ReadCountingDirectory : FilterDirectory
    {
        private readonly IDictionary<string, long> bytesRead = new ConcurrentDictionary<string, long>();
        private readonly ISet<string> created = Collections.SynchronizedSet(new HashSet<string>());

        internal ReadCountingDirectory(Lucene.Store.Directory @in) : base(@in)
        {
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            return new CountingIndexInput(base.OpenInput(name, context), read => bytesRead.Merge(name, read, (a, b) => a + b));
        }

        public override Lucene.Store.IndexOutput CreateOutput(string name, IOContext context)
        {
            created.Add(name);
            return base.CreateOutput(name, context);
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
        {
            Lucene.Store.IndexOutput output = base.CreateTempOutput(prefix, suffix, context);
            created.Add(output.GetName());
            return output;
        }

        internal virtual void ResetCounts()
        {
            bytesRead.Clear();
            created.Clear();
        }

        internal virtual long BytesRead(string name)
        {
            return bytesRead.GetOrDefault(name, 0L);
        }

        /// <summary>
        /// Returns query-data files created by either merge-scorer path.
        /// </summary>
        internal virtual IList<string> HandOffsCreated()
        {
            return created.Stream().Filter(name => name.Contains("queries")).Sorted().ToList();
        }
    }

    /// <summary>
    /// Reports every byte read through it, and through everything cloned or sliced off it.
    /// </summary>
    private class CountingIndexInput : FilterIndexInput
    {
        private readonly LongConsumer bytesRead;

        internal CountingIndexInput(IndexInput @in, LongConsumer bytesRead) : base(@in.ToString(), @in)
        {
            this.bytesRead = bytesRead;
        }

        public override IndexInput Clone()
        {
            return new CountingIndexInput(@in.Clone(), bytesRead);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            return new CountingIndexInput(@in.Slice(sliceDescription, offset, length), bytesRead);
        }

        public override byte ReadByte()
        {
            bytesRead(1);
            return @in.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            bytesRead(len);
            @in.ReadBytes(b, offset, len);
        }
    }

    /// <summary>
    /// An HNSW format backed by a caller-supplied flat format. It writes Lucene104 bytes and reuses
    /// the registered name so test segments reopen through SPI with the shipped format.
    /// </summary>
    private sealed class HnswOverFlatFormat : KnnVectorsFormat
    {
        private static readonly KnnVectorsFormat READ_FORMAT = new Lucene104HnswScalarQuantizedVectorsFormat();

        private readonly FlatVectorsFormat flatVectorsFormat;
        private readonly int tinySegmentsThreshold;

        internal HnswOverFlatFormat(FlatVectorsFormat flatVectorsFormat, int tinySegmentsThreshold) : base(Lucene104HnswScalarQuantizedVectorsFormat.NAME)
        {
            this.flatVectorsFormat = flatVectorsFormat;
            this.tinySegmentsThreshold = tinySegmentsThreshold;
        }

        public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            return new Lucene99HnswVectorsWriter(state, MAX_CONN, BEAM_WIDTH, flatVectorsFormat, flatVectorsFormat.FieldsWriter(state), 1, null, tinySegmentsThreshold);
        }

        public override KnnVectorsReader FieldsReader(SegmentReadState state)
        {
            return READ_FORMAT.FieldsReader(state);
        }

        public override int GetMaxDimensions(string fieldName)
        {
            return 1024;
        }
    }

    /// <summary>
    /// Lucene104 flat format whose writer uses the default no-preparation merge path.
    /// </summary>
    private sealed class NoPrepareFlatFormat : Lucene104ScalarQuantizedVectorsFormat
    {
        private readonly ScalarEncoding encoding;

        internal NoPrepareFlatFormat(ScalarEncoding encoding) : base(encoding)
        {
            this.encoding = encoding;
        }

        public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            return new AnonymousLucene104ScalarQuantizedVectorsWriter(this, state);
        }

        private sealed class AnonymousLucene104ScalarQuantizedVectorsWriter(NoPrepareFlatFormat pclass, SegmentWriteState state) : Lucene104ScalarQuantizedVectorsWriter(state, pclass.encoding, RAW_FORMAT.FieldsWriter(state), QUANTIZED_SCORER)
        {
            public override MergeScorerData MergeOneFlatVectorFieldForMergeScorer(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
            {
                MergeOneFlatVectorField(fieldInfo, mergeState);
                return null;
            }
        }
    }

    /// <summary>
    /// The shipped flat format, keeping every hand-off it prepares for the test to inspect.
    /// </summary>
    private sealed class CapturingFlatFormat : Lucene104ScalarQuantizedVectorsFormat
    {
        private readonly ScalarEncoding encoding;
        private readonly IList<MergeScorerData> handles;

        internal CapturingFlatFormat(ScalarEncoding encoding, IList<MergeScorerData> handles) : base(encoding)
        {
            this.encoding = encoding;
            this.handles = handles;
        }

        public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            return new AnonymousLucene104ScalarQuantizedVectorsWriter1(this, state);
        }

        private sealed class AnonymousLucene104ScalarQuantizedVectorsWriter1(CapturingFlatFormat pclass, SegmentWriteState state) : Lucene104ScalarQuantizedVectorsWriter(state, pclass.encoding, RAW_FORMAT.FieldsWriter(state), QUANTIZED_SCORER)
        {
            public override MergeScorerData MergeOneFlatVectorFieldForMergeScorer(FieldInfo fieldInfo, MergeState mergeState, IntPredicate needsMergeScorer)
            {
                MergeScorerData handle = base.MergeOneFlatVectorFieldForMergeScorer(fieldInfo, mergeState, needsMergeScorer);
                if (handle != null)
                {
                    pclass.handles.Add(handle);
                }

                return handle;
            }
        }
    }

    /// <summary>
    /// The shipped flat format behind a reader wrapper that unwraps to the shipped reader.
    /// </summary>
    private sealed class WrappingFlatFormat : FlatVectorsFormat
    {
        private readonly FlatVectorsFormat @delegate;

        internal WrappingFlatFormat(ScalarEncoding encoding) : base("WrappingFlatFormat")
        {
            this.@delegate = new Lucene104ScalarQuantizedVectorsFormat(encoding);
        }

        public override FlatVectorsWriter FieldsWriter(SegmentWriteState state)
        {
            return @delegate.FieldsWriter(state);
        }

        public override FlatVectorsReader FieldsReader(SegmentReadState state)
        {
            return new WrappingFlatReader(@delegate.FieldsReader(state));
        }

        public override int GetMaxDimensions(string fieldName)
        {
            return @delegate.GetMaxDimensions(fieldName);
        }
    }

    /// <summary>
    /// Forwards everything, and unwraps to the reader it wraps, which the hand-off relies on.
    /// </summary>
    private sealed class WrappingFlatReader : FlatVectorsReader
    {
        private readonly FlatVectorsReader @delegate;

        internal WrappingFlatReader(FlatVectorsReader @delegate)
        {
            this.@delegate = @delegate;
        }

        public override KnnVectorsReader UnwrapReaderForField(string field)
        {
            return @delegate.UnwrapReaderForField(field);
        }

        public override FlatVectorsScorer GetFlatVectorScorer(string field)
        {
            return @delegate.GetFlatVectorScorer(field);
        }

        public override RandomVectorScorer GetRandomVectorScorer(string field, float[] target)
        {
            return @delegate.GetRandomVectorScorer(field, target);
        }

        public override RandomVectorScorer GetRandomVectorScorer(string field, byte[] target)
        {
            return @delegate.GetRandomVectorScorer(field, target);
        }

        public override RandomVectorScorer GetRandomVectorScorer(string field, short[] target)
        {
            return @delegate.GetRandomVectorScorer(field, target);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            return @delegate.GetFloatVectorValues(field);
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            return @delegate.GetByteVectorValues(field);
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            return @delegate.GetFloat16VectorValues(field);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override long RamBytesUsed()
        {
            return @delegate.RamBytesUsed();
        }
    }
}
