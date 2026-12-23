using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using static Lucene.Codecs.Lucene104.Lucene104ScalarQuantizedVectorsWriter;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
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
/// Quantizing merged vectors on any number of workers writes the records of a one-at-a-time loop.
/// </summary>
public class TestParallelMergeQuantization : LuceneTestCase
{
    private ExecutorService executor;

    public override void SetUp()
    {
        base.SetUp();
        executor = Executors.NewFixedThreadPool(4, new NamedThreadFactory("merge-quantize-test"));
    }

    public override void TearDown()
    {
        executor.Shutdown();
        AssertTrue(executor.AwaitTermination(1, TimeUnit.MINUTES));
        base.TearDown();
    }

    /// <summary>
    /// Same records as a one-at-a-time loop, for any encoding and merge order, one write per block.
    /// </summary>
    public virtual void TestSameBytesAsSerial()
    {
        int dim = 1 + Random().NextInt(200);
        VectorSimilarityFunction sim = RandomSimilarity();
        int blockSize = 1 + Random().NextInt(300);
        IList<float[]> vectors = RandomVectors(1 + Random().NextInt(3000), dim, sim);
        float[] centroid = RandomVectors(1, dim, sim)[0]; // any centroid will do
        int workers = Random().NextBoolean() ? 1 : 2 + Random().NextInt(7);
        // 3 segments, concatenated or interleaved as by an index sort, with deleted docs (-1)
        bool sorted = Random().NextBoolean();
        IList<IList<int>> segmentDocs = ListUtils.Of<IList<int>>(new List<int>(), new List<int>(), new List<int>());
        for (int i = 0; i < vectors.Count; i++)
        {
            // interleaved: any segment; concatenated: the first, second or last third of the vectors
            int segment = sorted ? Random().NextInt(3) : 3 * i / vectors.Count;
            IList<int> docs = segmentDocs[segment];
            if (Random().NextInt(5) == 0)
            {
                docs.Add(-1);
            }

            docs.Add(i);
        }

        IList<FloatVectorValues> segmentValues = new List<FloatVectorValues>();
        foreach (IList<int> docs in segmentDocs)
        {
            // a deleted doc's vector is never read, so any vector will do
            IList<float[]> segment = docs.Select(d => vectors[Math.Max(d, 0)]).ToList();
            FloatVectorValues values = FloatVectorValues.FromFloats(segment, dim);
            if (workers == 1)
            {
                // a single task reads the source values themselves, so it must not copy them
                values = NoCopy(values);
            }

            segmentValues.Add(values);
        }

        OptimizedScalarQuantizer quantizer = new OptimizedScalarQuantizer(sim);
        foreach (ScalarEncoding encoding in Enum.GetValues<ScalarEncoding>())
        {
            bool queries = encoding.IsAsymmetric() && Random().NextBoolean();
            using (Lucene.Store.Directory dir = NewDirectory())
            {
                using (Lucene.Store.IndexOutput index = dir.CreateOutput("serial.index", IOContext.DEFAULT))
                using (Lucene.Store.IndexOutput queryFile = dir.CreateOutput("serial.query", IOContext.DEFAULT))
                {
                    // the records of the vectors in merged order, one at a time
                    Lucene.Store.IndexOutput query = queries ? queryFile : null;
                    foreach (float[] v in vectors)
                    {
                        EncodeOne(quantizer, encoding, centroid, (float[])v.Clone(), index, query);
                    }
                }

                using (Lucene.Store.IndexOutput vectorData = dir.CreateOutput("parallel.index", IOContext.DEFAULT))
                using (Lucene.Store.IndexOutput queryFile = dir.CreateOutput("parallel.query", IOContext.DEFAULT))
                {
                    Lucene.Store.IndexOutput queryData = queries ? queryFile : null;
                    // a merger consumes its sources, so each writer gets its own
                    IList<SourceIterator> sources = new List<SourceIterator>();
                    for (int s = 0; s < segmentValues.Count; s++)
                    {
                        IList<int> docs = segmentDocs[s];
                        sources.Add(new SourceIterator(docID => docs[docID], s, segmentValues[s]));
                    }

                    TaskExecutor taskExecutor = new TaskExecutor(executor);
                    MergedRecordWriter records = new MergedRecordWriter(taskExecutor, workers, sources, sorted, quantizer, encoding, centroid, blockSize);
                    DocsWithFieldSet docsWithField = new DocsWithFieldSet();
                    records.Write(vectorData, queryData, docsWithField);
                    // every live document, in merged order
                    DocIdSetIterator written = docsWithField.GetEnumerator();
                    for (int doc = 0; doc < vectors.Count; doc++)
                    {
                        AssertEquals(doc, written.NextDoc());
                    }

                    AssertEquals(DocIdSetIterator.NO_MORE_DOCS, written.NextDoc());
                }

                string message = encoding + " queries=" + JavaText.Format(queries) + " sorted=" + JavaText.Format(sorted) + " workers=" + workers;
                AssertArrayEquals(message, ReadAll(dir, "serial.index"), ReadAll(dir, "parallel.index"));
                AssertArrayEquals(message, ReadAll(dir, "serial.query"), ReadAll(dir, "parallel.query"));
            }
        }
    }

    /// <summary>
    /// A force merge with merge workers, through the format's executor or the merge's own, stores the
    /// same quantized vectors and centroid as a merge without them, with deleted documents and a
    /// source segment that has the field but no vectors.
    /// </summary>
    public virtual void TestForceMergeWithWorkersStoresSameVectors()
    {
        int dim = 1 + Random().NextInt(16);
        // more than one block of live vectors, so that the merge quantizes in parallel
        int numDocs = 2 * Lucene104ScalarQuantizedVectorsWriter.QUANTIZE_BLOCK_SIZE + Random().NextInt(500);
        VectorSimilarityFunction sim = RandomSimilarity();
        IList<float[]> vectors = RandomVectors(numDocs, dim, sim);
        ScalarEncoding encoding = RandomPicks.RandomFrom(Random(), Enum.GetValues<ScalarEncoding>());
        bool formatExecutor = Random().NextBoolean();
        // fp16 is read through Float16AsFloatVectorValues and its copies on the workers
        bool float16 = Random().NextBoolean();
        using (Lucene.Store.Directory serial = NewDirectory())
        using (Lucene.Store.Directory parallel = NewDirectory())
        {
            // the same documents and deletions in both indexes; only the number of merge workers differs
            Index(serial, encoding, 1, null, vectors, sim, float16);
            // null: the merge's own executor
            ExecutorService mergeExec = formatExecutor ? executor : null;
            Index(parallel, encoding, 4, mergeExec, vectors, sim, float16);
            using (IndexReader a = DirectoryReader.Open(serial))
            using (IndexReader b = DirectoryReader.Open(parallel))
            {
                QuantizedByteVectorValues x = QuantizedValues(GetOnlyLeafReader(a));
                QuantizedByteVectorValues y = QuantizedValues(GetOnlyLeafReader(b));
                // every 10th document was deleted, and the empty segment adds no vectors
                AssertEquals(numDocs - (numDocs + 9) / 10, x.Size());
                AssertEquals(x.Size(), y.Size());
                // the deletions make both merges recompute the centroid, which must have the same bits
                AssertArrayEquals(x.GetCentroid(), y.GetCentroid(), 0F);
                for (int ord = 0; ord < x.Size(); ord++)
                {
                    AssertArrayEquals("ord " + ord, x.VectorValue(ord), y.VectorValue(ord));
                    AssertEquals("ord " + ord, x.GetCorrectiveTerms(ord), y.GetCorrectiveTerms(ord));
                }
            }
        }
    }

    /// <summary>
    /// The centroid sums skip deleted vectors, match a plain double sum across chunk boundaries, and
    /// have the same bits for any number of workers.
    /// </summary>
    public virtual void TestSumVectorsSkipsDeletedAcrossChunks()
    {
        int dim = 1 + Random().NextInt(32);
        int count = 3 * Lucene104ScalarQuantizedVectorsWriter.CENTROID_CHUNK_SIZE + Random().NextInt(100);
        IList<float[]> vectors = RandomVectors(count, dim, VectorSimilarityFunction.EUCLIDEAN);
        FixedBitSet liveDocs = new FixedBitSet(count);
        double[] expected = new double[dim];
        int live = 0;
        for (int i = 0; i < count; i++)
        {
            if (Random().NextInt(4) != 0)
            {
                liveDocs.Set(i);
                live++;
                for (int d = 0; d < dim; d++)
                {
                    expected[d] += vectors[i][d];
                }
            }
        }

        FloatVectorValues values = FloatVectorValues.FromFloats(vectors, dim);
        double[] serial = new double[dim];
        double[] parallel = new double[dim];
        TaskExecutor sameThread = new TaskExecutor(WrapperUtils.Create((Runnable r) => r()));
        TaskExecutor taskExecutor = new TaskExecutor(executor);
        int workers = 2 + Random().NextInt(3);
        AssertEquals(live, Lucene104ScalarQuantizedVectorsWriter.SumVectors(values, liveDocs, serial, sameThread, 1));
        AssertEquals(live, Lucene104ScalarQuantizedVectorsWriter.SumVectors(values, liveDocs, parallel, taskExecutor, workers));
        AssertArrayEquals(serial, parallel, 0);
        AssertArrayEquals(expected, serial, 1e-9);
    }

    private static void Index(Lucene.Store.Directory dir, ScalarEncoding encoding, int workers, ExecutorService mergeExec, IList<float[]> vectors, VectorSimilarityFunction sim, bool float16)
    {
        var format = new Lucene104HnswScalarQuantizedVectorsFormat(encoding, 8, 20, workers, mergeExec);
        // three segments of whole flushes and no merge until forceMerge
        LogDocMergePolicy mergePolicy = new LogDocMergePolicy();
        mergePolicy.SetMergeFactor(1000);
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(format)).SetMergePolicy(mergePolicy).SetMaxBufferedDocs(vectors.Count / 3 + 1);
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config))
        {
            for (int i = 0; i < vectors.Count; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(VectorField(vectors[i], sim, float16));
                doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
                w.AddDocument(doc);
            }
            // deleted documents: the merge must skip their vectors and recompute the centroid
            for (int i = 0; i < vectors.Count; i += 10)
            {
                w.DeleteDocuments(new Term("id", Convert.ToString(i)));
            }
            // a fourth segment that has the field but no vectors; its vector values cannot be copied
            using (Lucene.Store.Directory empty = EmptyVectorSegment(vectors[0].Length, sim, float16))
            {
                w.AddIndexes(empty);
            }

            w.ForceMerge(1);
        }
    }

    /// <summary>
    /// Returns an index of one segment that has the field "f" but no vectors. Its only vector is
    /// deleted, and the force merge drops it, while the document without a vector keeps the segment.
    /// </summary>
    private static Lucene.Store.Directory EmptyVectorSegment(int dim, VectorSimilarityFunction sim, bool float16)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene104HnswScalarQuantizedVectorsFormat()));
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config))
        {
            float[] vector = new float[dim];
            vector[0] = 1;
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(VectorField(vector, sim, float16));
            doc.Add(new StringField("id", "gone", Field.Store.NO));
            w.AddDocument(doc);
            w.AddDocument(new Lucene.Document.Document());
            w.DeleteDocuments(new Term("id", "gone"));
            w.ForceMerge(1);
        }

        return dir;
    }

    /// <summary>
    /// Writes the records of one vector, quantizing it in place.
    /// </summary>
    private static void EncodeOne(OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, float[] centroid, float[] vector, DataOutput index, DataOutput query)
    {
        int dims = encoding.GetDiscreteDimensions(vector.Length);
        byte[] indexQuantized = new byte[dims];
        byte[] queryQuantized = new byte[dims];
        OptimizedScalarQuantizer.QuantizationResult indexCorrections;
        if (query == null)
        {
            indexCorrections = quantizer.ScalarQuantize(vector, indexQuantized, encoding.GetBits(), centroid);
        }
        else
        {
            byte[][] destinations = new byte[][] { indexQuantized, queryQuantized };
            byte[] bits = new byte[] { encoding.GetBits(), encoding.GetQueryBits() };
            OptimizedScalarQuantizer.QuantizationResult[] corrections = quantizer.MultiScalarQuantize(vector, destinations, bits, centroid);
            indexCorrections = corrections[0];
            byte[] queryPacked = new byte[encoding.GetQueryPackedLength(dims)];
            Lucene104ScalarQuantizedVectorsFormat.WriteQueryRecord(query, queryQuantized, queryPacked, corrections[1]);
        }

        byte[] indexPacked = encoding switch
        {
            ScalarEncoding.UNSIGNED_BYTE or ScalarEncoding.SEVEN_BIT => indexQuantized,
            ScalarEncoding.PACKED_NIBBLE or ScalarEncoding.SINGLE_BIT_QUERY_NIBBLE or ScalarEncoding.DIBIT_QUERY_NIBBLE => new byte[encoding.GetDocPackedLength(dims)]
        };
        Lucene104ScalarQuantizedVectorsWriter.PackIndexRecord(encoding, indexQuantized, indexPacked);
        index.WriteBytes(indexPacked, indexPacked.Length);
        Lucene104ScalarQuantizedVectorsFormat.WriteCorrections(index, indexCorrections);
    }

    /// <summary>
    /// A view of {@code values} that cannot be copied.
    /// </summary>
    private static FloatVectorValues NoCopy(FloatVectorValues values)
    {
        return new AnonymousFloatVectorValues(values);
    }

    private sealed class AnonymousFloatVectorValues(FloatVectorValues values) : FloatVectorValues
    {
        public override float[] VectorValue(int ord)
        {
            return values.VectorValue(ord);
        }

        public override int Dimension()
        {
            return values.Dimension();
        }

        public override int Size()
        {
            return values.Size();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return values.GetEnumerator();
        }

        public override FloatVectorValues Copy()
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// A vector field "f", stored as fp16 or as fp32.
    /// </summary>
    private static Lucene.Document.Field VectorField(float[] vector, VectorSimilarityFunction sim, bool float16)
    {
        if (float16 == false)
        {
            return new KnnFloatVectorField("f", vector, sim);
        }

        short[] halves = new short[vector.Length];
        for (int d = 0; d < vector.Length; d++)
        {
            halves[d] = FloatUtils.FloatToFloat16(vector[d]);
        }

        return new KnnFloat16VectorField("f", halves, sim);
    }

    private static QuantizedByteVectorValues QuantizedValues(LeafReader reader)
    {
        KnnVectorsReader vectorsReader = ((CodecReader)reader).GetVectorReader().UnwrapReaderForField("f");
        FlatVectorsReader flatReader = ((Lucene99HnswVectorsReader)vectorsReader).GetFlatVectorsReader();
        return ((Lucene104ScalarQuantizedVectorsReader)flatReader).GetQuantizedVectorValues("f");
    }

    private static VectorSimilarityFunction RandomSimilarity()
    {
        return RandomPicks.RandomFrom(Random(), Enum.GetValues<VectorSimilarityFunction>());
    }

    /// <summary>
    /// Random vectors, unit length for COSINE, as the quantizer expects them.
    /// </summary>
    private static IList<float[]> RandomVectors(int count, int dim, VectorSimilarityFunction sim)
    {
        IList<float[]> vectors = new List<float[]>(count);
        for (int i = 0; i < count; i++)
        {
            float[] v = new float[dim];
            for (int d = 0; d < dim; d++)
            {
                v[d] = Random().NextFloat() * 2 - 1;
            }

            if (sim == VectorSimilarityFunction.COSINE)
            {
                VectorUtil.L2normalize(v);
            }

            vectors.Add(v);
        }

        return vectors;
    }

    private static byte[] ReadAll(Lucene.Store.Directory dir, string name)
    {
        using (IndexInput @in = dir.OpenInput(name, IOContext.DEFAULT))
        {
            byte[] b = new byte[(int)@in.Length()];
            @in.ReadBytes(b, 0, b.Length);
            return b;
        }
    }
}
