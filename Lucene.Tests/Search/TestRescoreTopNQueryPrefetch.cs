using System.Collections.Concurrent;
using Lucene.Codecs.Lucene104;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;

namespace Lucene.Search;

/// <summary>
/// Verifies that full-precision rescoring actually reaches {@link IndexInput#prefetch} on the raw
/// vector file. The prefetch has to travel from {@link RescoreTopNQuery} through {@link
/// DoubleValues} and the quantized {@code FloatVectorValues} wrapper down to the store; a missing
/// override anywhere on that path silently degrades rescoring to one outstanding read at a time,
/// which is invisible in correctness tests.
/// </summary>
public class TestRescoreTopNQueryPrefetch : LuceneTestCase
{
    private static readonly string FieldName = "vector";
    private static readonly int Dims = 8;
    private static readonly VectorSimilarityFunction similarity = VectorSimilarityFunction.DotProduct;

    public virtual void TestRescoringPrefetchesRawVectors()
    {
        Random random = Random();
        Dictionary<int, float[]> vectors = new Dictionary<int, float[]>();
        PrefetchCountingDirectory dir = new PrefetchCountingDirectory(new ByteBuffersDirectory());
        try
        {
            IndexWriterConfig config = new IndexWriterConfig();
            config.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene104HnswScalarQuantizedVectorsFormat()));
            // Keep files uncompounded so prefetches can be attributed to the raw vector file itself
            // rather than to the enclosing .cfs.
            config.SetUseCompoundFile(false);
            int perSegment = 60;
            int segments = 3;
            using (IndexWriter writer = new IndexWriter(dir, config))
            {
                for (int s = 0; s < segments; s++)
                {
                    for (int i = 0; i < perSegment; i++)
                    {
                        int id = s * perSegment + i;
                        float[] vector = RandomVector(random);
                        Document doc = new Document();
                        doc.Add(new IntField("id", id, Field.Store.Yes));
                        doc.Add(new KnnFloatVectorField(FieldName, vector, similarity));
                        writer.AddDocument(doc);
                        vectors.Put(id, vector);
                    }

                    writer.Flush();
                }
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                float[] target = RandomVector(random);
                int k = 10;
                int shortlist = k * 5;

                // Baseline: the first-phase query alone must not touch the raw vectors at all.
                KnnFloatVectorQuery knnQuery = new KnnFloatVectorQuery(FieldName, target, shortlist);
                searcher.Search(knnQuery, shortlist);
                int afterFirstPhase = dir.PrefetchCount(".vec");

                Query rescored = RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knnQuery, target, FieldName, k);
                TopDocs topDocs = searcher.Search(rescored, k);

                int prefetched = dir.PrefetchCount(".vec") - afterFirstPhase;
                AssertTrue("rescoring issued no prefetch on the raw vector file; counted prefetches per extension: " + JavaText.Format(dir.counts) + ". A missing prefetch override on the rescore path leaves the store at one " + "outstanding read per candidate.", prefetched > 0);

                // Rescoring reads one raw vector per candidate, so prefetches should scale with the
                // shortlist rather than being a token few.
                AssertTrue("expected prefetches to scale with the rescored candidate count, got " + prefetched, prefetched >= topDocs.ScoreDocs.Length);

                // Deferring the scoring behind the prefetch window must not change the scores.
                foreach (ScoreDoc scoreDoc in topDocs.ScoreDocs)
                {
                    Document doc = searcher.GetStoredFields().GetDocument(scoreDoc.Doc);
                    int id = doc.GetField("id").NumericValue.IntValue;
                    float[] docVector = vectors.GetValueOrDefault(id);
                    AssertNotNull("vector for id " + id + " not found", docVector);
                    AssertEquals("score does not match full-precision similarity for id " + id, similarity.Compare(target, docVector), scoreDoc.Score, 1e-5);
                }
            }
        }
        finally
        {
            dir.Dispose();
        }
    }

    private static float[] RandomVector(Random random)
    {
        float[] v = new float[Dims];
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = random.NextFloat() - 0.5F;
        }

        VectorUtilSupport.Normalize(v);
        return v;
    }

    /// <summary>
    /// Normalizes so DotProduct stays in range.
    /// </summary>
    private class VectorUtilSupport
    {
        internal static void Normalize(float[] v)
        {
            double sum = 0;
            foreach (float f in v)
            {
                sum += (double)f * f;
            }

            float norm = (float)Math.Sqrt(sum);
            if (norm == 0)
            {
                v[0] = 1F;
                return;
            }

            for (int i = 0; i < v.Length; i++)
            {
                v[i] /= norm;
            }
        }
    }

    /// <summary>
    /// Counts {@link IndexInput#prefetch} calls per file extension, including through slices.
    /// </summary>
    private class PrefetchCountingDirectory : FilterDirectory
    {
        internal readonly IDictionary<string, AtomicInt32> counts = new ConcurrentDictionary<string, AtomicInt32>();

        internal PrefetchCountingDirectory(Directory @in) : base(@in)
        {
        }

        internal virtual int PrefetchCount(string extension)
        {
            AtomicInt32 counter = counts.GetValueOrDefaultNullable(extension);
            return counter is null ? 0 : counter.Get();
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            IndexInput @in = base.OpenInput(name, context);
            int dot = name.LastIndexOf('.');
            if (dot < 0)
            {
                return @in;
            }

            AtomicInt32 counter = counts.ComputeIfAbsent(name.Substring(dot), _ => new AtomicInt32());
            return new CountingIndexInput(@in, counter);
        }
    }

    private class CountingIndexInput : FilterIndexInput
    {
        private readonly AtomicInt32 counter;

        internal CountingIndexInput(IndexInput @in, AtomicInt32 counter) : base("CountingIndexInput(" + @in + ")", @in)
        {
            this.counter = counter;
        }

        public override bool Prefetch(long offset, long length)
        {
            counter.IncrementAndGet();
            return @in.Prefetch(offset, length);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            return new CountingIndexInput(@in.Slice(sliceDescription, offset, length), counter);
        }

        public override IndexInput Clone()
        {
            return new CountingIndexInput(@in.Clone(), counter);
        }
    }
}
