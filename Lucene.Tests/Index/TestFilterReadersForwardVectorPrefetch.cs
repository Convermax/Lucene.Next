using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Codecs.Lucene104;
using Lucene.Search;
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
/// Filter readers that wrap {@link KnnVectorValues} have to forward {@link
/// KnnVectorValues#prefetch(int, int)} along with everything else. A wrapper that forwards {@code
/// vectorValue()} but not {@code prefetch()} inherits the no-op default, so prefetching silently
/// stops reaching the store and reads go back to one at a time. Nothing else changes, which is why
/// this needs asserting rather than eyeballing.
/// </summary>
public class TestFilterReadersForwardVectorPrefetch : LuceneTestCase
{
    private static readonly string FIELD = "vector";
    private static readonly string SORT_FIELD = "sort";
    private static readonly int DIMS = 4;

    public virtual void TestExitableDirectoryReaderForwardsPrefetch()
    {
        using (PrefetchCountingDirectory dir = NewIndex())
        {
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                // A timeout that never fires: the wrapping, not the timeout, is what is under test.
                DirectoryReader exitable = new ExitableDirectoryReader(reader, () => false);
                LeafReader leaf = GetOnlyLeafReader(exitable);
                AssertPrefetchReachesStore("ExitableDirectoryReader", dir, leaf);
            }
        }
    }

    public virtual void TestSortingCodecReaderForwardsPrefetch()
    {
        using (PrefetchCountingDirectory dir = NewIndex())
        {
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                Sort sort = new Sort(new SortField(SORT_FIELD, SortField.Type.LONG, true));
                CodecReader sorting = SortingCodecReader.Wrap(SlowCodecReaderWrapper.Wrap(GetOnlyLeafReader(reader)), sort);
                AssertPrefetchReachesStore("SortingCodecReader", dir, sorting);
            }
        }
    }

    public virtual void TestFullPrecisionRescoringWorksThroughExitableReader()
    {
        // Prefetching runs over a second copy() of the vector values, so a wrapper whose copy() throws
        // breaks rescoring outright rather than just losing the prefetch. A search carrying a timeout
        // goes through ExitableDirectoryReader, so this is the common case, not an exotic one.
        using (PrefetchCountingDirectory dir = NewIndex())
        {
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                DirectoryReader exitable = new ExitableDirectoryReader(reader, () => false);
                IndexSearcher searcher = new IndexSearcher(exitable);
                float[] target = new float[DIMS];
                target[0] = 1F;
                Query knn = new KnnFloatVectorQuery(FIELD, target, 8);
                TopDocs topDocs = searcher.Search(RescoreTopNQuery.CreateFullPrecisionRescorerQuery(knn, target, FIELD, 4), 4);
                AssertEquals(4, topDocs.scoreDocs.Length);
            }
        }
    }

    public virtual void TestUnwrappedReaderPrefetchesForComparison()
    {
        // Guards the test itself: if the plain reader stopped prefetching, the assertions above would
        // pass or fail for reasons that have nothing to do with the wrappers.
        using (PrefetchCountingDirectory dir = NewIndex())
        {
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertPrefetchReachesStore("unwrapped reader", dir, GetOnlyLeafReader(reader));
            }
        }
    }

    private static void AssertPrefetchReachesStore(string what, PrefetchCountingDirectory dir, LeafReader leaf)
    {
        FloatVectorValues values = leaf.GetFloatVectorValues(FIELD);
        AssertNotNull(what + " has no vector values", values);
        int before = dir.PrefetchCount(".vec");
        values.Prefetch(0, 2);
        AssertTrue(what + " dropped prefetch: no read was started on the raw vector file. Counted prefetches " + "per extension: " + dir.counts, dir.PrefetchCount(".vec") > before);
    }

    private PrefetchCountingDirectory NewIndex()
    {
        PrefetchCountingDirectory dir = new PrefetchCountingDirectory(new ByteBuffersDirectory());
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene104HnswScalarQuantizedVectorsFormat()));
        // Attribute prefetches to the vector file itself rather than to an enclosing .cfs, and keep
        // everything in one segment so getOnlyLeafReader() applies.
        config.SetUseCompoundFile(false);
        config.SetMaxBufferedDocs(64);
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config))
        {
            for (int i = 0; i < 16; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                float[] vector = new float[DIMS];
                vector[i % DIMS] = 1F;
                doc.Add(new KnnFloatVectorField(FIELD, vector, VectorSimilarityFunction.DOT_PRODUCT));
                doc.Add(new NumericDocValuesField(SORT_FIELD, i));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
        }

        return dir;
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
            string extension = dot < 0 ? name : name.Substring(dot);
            AtomicInt32 counter = counts.ComputeIfAbsent(extension, _ => new AtomicInt32());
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
            // The count, not the return value, is what the assertions look at: ByteBuffersDirectory does
            // not implement prefetch, so the delegate reports false even though the call arrived.
            return @in.Prefetch(offset, length);
        }

        public override IndexInput Clone()
        {
            return new CountingIndexInput(@in.Clone(), counter);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            return new CountingIndexInput(@in.Slice(sliceDescription, offset, length), counter);
        }
    }
}
