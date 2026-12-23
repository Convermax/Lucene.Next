using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Codecs.Lucene104;
using Lucene.Document;
using Lucene.Store;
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
/// <summary>
/// The float16 counterpart of {@link TestRescoreTopNQueryPrefetch}: verifies that full-precision
/// rescoring of a float16 field also reaches {@link IndexInput#prefetch} on the raw vector file.
///
/// <p>Both float32 and float16 rescoring inherit {@code DoubleValues#prefetch} from {@code
/// AbstractFullPrecisionVectorSimilarityValuesSource}, so one test passing while the other fails
/// would mean the shared implementation is reached on only one of the two paths. A missing override
/// anywhere along it silently degrades rescoring to a single outstanding read per candidate, which
/// no correctness test can detect.
/// </summary>
public class TestRescoreTopNQueryFloat16Prefetch : LuceneTestCase
{
    private static readonly string FIELD = "vector";
    private static readonly int DIMS = 8;
    private static readonly VectorSimilarityFunction SIMILARITY = VectorSimilarityFunction.DOT_PRODUCT;

    public virtual void TestFloat16RescoringPrefetchesRawVectors()
    {
        Dictionary<int, short[]> vectors = new Dictionary<int, short[]>();
        PrefetchCountingDirectory dir = new PrefetchCountingDirectory(new ByteBuffersDirectory());
        try
        {
            Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
            config.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene104HnswScalarQuantizedVectorsFormat()));
            // Keep files uncompounded so prefetches can be attributed to the raw vector file itself
            // rather than to the enclosing .cfs.
            config.SetUseCompoundFile(false);
            int perSegment = 60;
            int segments = 3;
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config))
            {
                for (int s = 0; s < segments; s++)
                {
                    for (int i = 0; i < perSegment; i++)
                    {
                        int id = s * perSegment + i;
                        short[] vector = TestVectorUtil.RandomVectorFloat16(DIMS);
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new IntField("id", id, Field.Store.YES));
                        doc.Add(new KnnFloat16VectorField(FIELD, vector, SIMILARITY));
                        writer.AddDocument(doc);
                        vectors.Put(id, vector);
                    }

                    writer.Flush();
                }
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                short[] target = TestVectorUtil.RandomVectorFloat16(DIMS);
                int k = 10;
                int shortlist = k * 5;

                // Baseline: the first-phase query alone must not touch the raw vectors at all.
                KnnFloat16VectorQuery knnQuery = new KnnFloat16VectorQuery(FIELD, target, shortlist);
                searcher.Search(knnQuery, shortlist);
                int afterFirstPhase = dir.PrefetchCount(".vec");

                Query rescored = RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knnQuery, target, FIELD, k);
                TopDocs topDocs = searcher.Search(rescored, k);

                int prefetched = dir.PrefetchCount(".vec") - afterFirstPhase;
                AssertTrue("float16 rescoring issued no prefetch on the raw vector file; counted prefetches per " + "extension: " + dir.counts + ". A missing prefetch override on the float16 rescore path leaves the store at " + "one outstanding read per candidate.", prefetched > 0);

                // Rescoring reads one raw vector per candidate, so prefetches should scale with the
                // shortlist rather than being a token few.
                AssertTrue("expected prefetches to scale with the rescored candidate count, got " + prefetched, prefetched >= topDocs.scoreDocs.Length);

                // Deferring the scoring behind the prefetch window must not change the scores.
                foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
                {
                    Lucene.Document.Document doc = searcher.StoredFields().Document(scoreDoc.doc);
                    int id = doc.GetField("id").NumericValue().IntValue();
                    short[] docVector = vectors.GetValueOrDefault(id);
                    AssertNotNull("vector for id " + id + " not found", docVector);
                    AssertEquals("score does not match full-precision similarity for id " + id, SIMILARITY.Compare(target, docVector), scoreDoc.score, 1e-5);
                }
            }
        }
        finally
        {
            dir.Dispose();
        }
    }

    /// <summary>
    /// Counts {@link IndexInput#prefetch} calls per file extension, including through slices.
    /// </summary>
    private class PrefetchCountingDirectory : FilterDirectory
    {
        internal readonly IDictionary<string, AtomicInt32> counts = new ConcurrentDictionary<string, AtomicInt32>();

        internal PrefetchCountingDirectory(Lucene.Store.Directory @in) : base(@in)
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
