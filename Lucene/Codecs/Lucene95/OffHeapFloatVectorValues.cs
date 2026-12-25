using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene90;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Packed;

namespace Lucene.Codecs.Lucene95;

/// <summary>
/// Read the vector values from the index input. This supports both iterated and random access.
/// </summary>
public abstract class OffHeapFloatVectorValues : FloatVectorValues, IHasIndexSlice
{
    protected readonly int dimension;
    protected readonly int size;
    protected readonly IndexInput slice;
    protected readonly int byteSize;
    protected int lastOrd = -1;
    protected readonly float[] value;
    protected readonly VectorSimilarityFunction similarityFunction;
    protected readonly IFlatVectorsScorer flatVectorsScorer;
    internal OffHeapFloatVectorValues(int dimension, int size, IndexInput slice, int byteSize, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction)
    {
        this.dimension = dimension;
        this.size = size;
        this.slice = slice;
        this.byteSize = byteSize;
        this.similarityFunction = similarityFunction;
        this.flatVectorsScorer = flatVectorsScorer;
        value = new float[dimension];
    }

    public override int Dimension()
    {
        return dimension;
    }

    public override int Size()
    {
        return size;
    }

    public virtual IndexInput GetSlice()
    {
        return slice;
    }

    public override float[] VectorValue(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return value;
        }

        slice.Seek((long)targetOrd * byteSize);
        slice.ReadFloats(value, 0, value.Length);
        lastOrd = targetOrd;
        return value;
    }

    public override bool Prefetch(int ord, int count)
    {
        if (ord < 0 || ord >= size || count <= 0)
        {
            return false;
        }

        // Vectors are laid out contiguously by ordinal, so a run of them is a single read.
        int runLength = Math.Min(count, size - ord);
        return slice.Prefetch((long)ord * byteSize, (long)runLength * byteSize);
    }

    public static OffHeapFloatVectorValues Load(VectorSimilarityFunction vectorSimilarityFunction, IFlatVectorsScorer flatVectorsScorer, OrdToDocDISIReaderConfiguration configuration, VectorEncoding vectorEncoding, int dimension, long vectorDataOffset, long vectorDataLength, IndexInput vectorData)
    {
        if (configuration.docsWithFieldOffset == -2 || vectorEncoding != VectorEncoding.FLOAT32)
        {
            return new EmptyOffHeapVectorValues(dimension, flatVectorsScorer, vectorSimilarityFunction);
        }

        IndexInput bytesSlice = vectorData.Slice("vector-data", vectorDataOffset, vectorDataLength);
        int byteSize = dimension * sizeof(float);
        if (configuration.docsWithFieldOffset == -1)
        {
            return new DenseOffHeapVectorValues(dimension, configuration.size, bytesSlice, byteSize, flatVectorsScorer, vectorSimilarityFunction);
        }
        else
        {
            return new SparseOffHeapVectorValues(configuration, vectorData, bytesSlice, dimension, byteSize, flatVectorsScorer, vectorSimilarityFunction);
        }
    }

    /// <summary>
    /// Dense vector values that are stored off-heap. This is the most common case when every doc has a
    /// vector.
    /// </summary>
    public class DenseOffHeapVectorValues : OffHeapFloatVectorValues
    {
        public DenseOffHeapVectorValues(int dimension, int size, IndexInput slice, int byteSize, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, size, slice, byteSize, flatVectorsScorer, similarityFunction)
        {
        }

        public override DenseOffHeapVectorValues Copy()
        {
            return new DenseOffHeapVectorValues(dimension, size, slice.Clone(), byteSize, flatVectorsScorer, similarityFunction);
        }

        public override int OrdToDoc(int ord)
        {
            return ord;
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return acceptDocs;
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override IVectorScorer Scorer(float[] query)
        {
            DenseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            IRandomVectorScorer randomVectorScorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer(randomVectorScorer, iterator);
        }

        private sealed class AnonymousVectorScorer : IVectorScorer
        {
            public float Score()
            {
                return randomVectorScorer.Score(iterator.DocID());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public IVectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return IVectorScorer.BulkClass.FromRandomScorerDense(randomVectorScorer, iterator, matchingDocs);
            }

            private readonly IRandomVectorScorer randomVectorScorer;
            private readonly DocIndexIterator iterator;
            public AnonymousVectorScorer(IRandomVectorScorer randomVectorScorer, DocIndexIterator iterator)
            {
                this.randomVectorScorer = randomVectorScorer;
                this.iterator = iterator;
            }
        }
    }

    private class SparseOffHeapVectorValues : OffHeapFloatVectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        // used to create a new IndexedDISI for each #iterator()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;
        public SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, IndexInput dataIn, IndexInput slice, int dimension, int byteSize, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, configuration.size, slice, byteSize, flatVectorsScorer, similarityFunction)
        {
            this.configuration = configuration;
            IRandomAccessInput addressesData = dataIn.RandomAccessSlice(configuration.addressesOffset, configuration.addressesLength);
            this.dataIn = dataIn;
            this.ordToDoc = DirectMonotonicReader.GetInstance(configuration.meta, addressesData);
        }

        public override SparseOffHeapVectorValues Copy()
        {
            return new SparseOffHeapVectorValues(configuration, dataIn, slice.Clone(), dimension, byteSize, flatVectorsScorer, similarityFunction);
        }

        public override int OrdToDoc(int ord)
        {
            return (int)ordToDoc[ord];
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            if (acceptDocs == null)
            {
                return null;
            }

            return new AnonymousBits(this, acceptDocs);
        }

        private sealed class AnonymousBits : IBits
        {
            public bool Get(int index)
            {
                return acceptDocs[this.pclass.OrdToDoc(index)];
            }

            public int Length()
            {
                return this.pclass.size;
            }

            private readonly SparseOffHeapVectorValues pclass;
            private readonly IBits acceptDocs;
            public AnonymousBits(SparseOffHeapVectorValues pclass, IBits acceptDocs)
            {
                this.pclass = pclass;
                this.acceptDocs = acceptDocs;
            }
        }

        public override DocIndexIterator GetEnumerator()
        {
            return IndexedDISI.AsDocIndexIterator(new IndexedDISI(dataIn, configuration.docsWithFieldOffset, configuration.docsWithFieldLength, configuration.jumpTableEntryCount, configuration.denseRankPower, configuration.size));
        }

        public override IVectorScorer Scorer(float[] query)
        {
            SparseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            IRandomVectorScorer randomVectorScorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer1(randomVectorScorer, iterator);
        }

        private sealed class AnonymousVectorScorer1 : IVectorScorer
        {
            public float Score()
            {
                return randomVectorScorer.Score(iterator.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public IVectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return IVectorScorer.BulkClass.FromRandomScorerSparse(randomVectorScorer, iterator, matchingDocs);
            }

            private readonly IRandomVectorScorer randomVectorScorer;
            private readonly DocIndexIterator iterator;
            public AnonymousVectorScorer1(IRandomVectorScorer randomVectorScorer, DocIndexIterator iterator)
            {
                this.randomVectorScorer = randomVectorScorer;
                this.iterator = iterator;
            }
        }
    }

    private class EmptyOffHeapVectorValues : OffHeapFloatVectorValues
    {
        public EmptyOffHeapVectorValues(int dimension, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, 0, null, 0, flatVectorsScorer, similarityFunction)
        {
        }

        public override int Dimension()
        {
            return base.Dimension();
        }

        public override int Size()
        {
            return 0;
        }

        public override EmptyOffHeapVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override float[] VectorValue(int targetOrd)
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return null;
        }

        public override IVectorScorer Scorer(float[] query)
        {
            return null;
        }
    }
}
