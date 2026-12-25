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
public abstract class OffHeapByteVectorValues : ByteVectorValues, IHasIndexSlice
{
    protected readonly int dimension;
    protected readonly int size;
    protected readonly IndexInput slice;
    protected int lastOrd = -1;
    protected readonly byte[] binaryValue;
    protected readonly ByteBuffer byteBuffer;
    protected readonly int byteSize;
    protected readonly VectorSimilarityFunction similarityFunction;
    protected readonly IFlatVectorsScorer flatVectorsScorer;
    internal OffHeapByteVectorValues(int dimension, int size, IndexInput slice, int byteSize, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction)
    {
        this.dimension = dimension;
        this.size = size;
        this.slice = slice;
        this.byteSize = byteSize;
        byteBuffer = ByteBuffer.Wrap(new byte[byteSize]);
        binaryValue = byteBuffer.Array;
        this.similarityFunction = similarityFunction;
        this.flatVectorsScorer = flatVectorsScorer;
    }

    public override int Dimension()
    {
        return dimension;
    }

    public override int Size()
    {
        return size;
    }

    public override byte[] VectorValue(int targetOrd)
    {
        if (lastOrd != targetOrd)
        {
            ReadValue(targetOrd);
            lastOrd = targetOrd;
        }

        return binaryValue;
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

    public virtual IndexInput GetSlice()
    {
        return slice;
    }

    private void ReadValue(int targetOrd)
    {
        slice.Seek((long)targetOrd * byteSize);
        slice.ReadBytes(byteBuffer.Array, byteBuffer.ArrayOffset, byteSize);
    }

    public static OffHeapByteVectorValues Load(VectorSimilarityFunction vectorSimilarityFunction, IFlatVectorsScorer flatVectorsScorer, OrdToDocDISIReaderConfiguration configuration, VectorEncoding vectorEncoding, int dimension, long vectorDataOffset, long vectorDataLength, IndexInput vectorData)
    {
        if (configuration.IsEmpty() || vectorEncoding != VectorEncoding.Byte)
        {
            return new EmptyOffHeapVectorValues(dimension, flatVectorsScorer, vectorSimilarityFunction);
        }

        IndexInput bytesSlice = vectorData.Slice("vector-data", vectorDataOffset, vectorDataLength);
        if (configuration.IsDense())
        {
            return new DenseOffHeapVectorValues(dimension, configuration.size, bytesSlice, dimension, flatVectorsScorer, vectorSimilarityFunction);
        }
        else
        {
            return new SparseOffHeapVectorValues(configuration, vectorData, bytesSlice, dimension, dimension, flatVectorsScorer, vectorSimilarityFunction);
        }
    }

    /// <summary>
    /// Dense vector values that are stored off-heap. This is the most common case when every doc has a
    /// vector.
    /// </summary>
    public class DenseOffHeapVectorValues : OffHeapByteVectorValues
    {
        public DenseOffHeapVectorValues(int dimension, int size, IndexInput slice, int byteSize, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction vectorSimilarityFunction) : base(dimension, size, slice, byteSize, flatVectorsScorer, vectorSimilarityFunction)
        {
        }

        public override DenseOffHeapVectorValues Copy()
        {
            return new DenseOffHeapVectorValues(dimension, size, slice.Clone(), byteSize, flatVectorsScorer, similarityFunction);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return acceptDocs;
        }

        public override IVectorScorer Scorer(byte[] query)
        {
            DenseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            IRandomVectorScorer scorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer : IVectorScorer
        {
            public float Score()
            {
                return scorer.Score(iterator.DocID());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public IVectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return IVectorScorer.BulkClass.FromRandomScorerDense(scorer, iterator, matchingDocs);
            }

            private readonly IRandomVectorScorer scorer;
            private readonly DocIndexIterator iterator;
            public AnonymousVectorScorer(IRandomVectorScorer scorer, DocIndexIterator iterator)
            {
                this.scorer = scorer;
                this.iterator = iterator;
            }
        }
    }

    private class SparseOffHeapVectorValues : OffHeapByteVectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        // used to create a new IndexedDISI for each #iterator()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;
        public SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, IndexInput dataIn, IndexInput slice, int dimension, int byteSize, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction vectorSimilarityFunction) : base(dimension, configuration.size, slice, byteSize, flatVectorsScorer, vectorSimilarityFunction)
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

        public override DocIndexIterator GetEnumerator()
        {
            return IndexedDISI.AsDocIndexIterator(new IndexedDISI(dataIn, configuration.docsWithFieldOffset, configuration.docsWithFieldLength, configuration.jumpTableEntryCount, configuration.denseRankPower, configuration.size));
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

        public override IVectorScorer Scorer(byte[] query)
        {
            SparseOffHeapVectorValues copy = Copy();
            IRandomVectorScorer scorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            DocIndexIterator iterator = copy.GetEnumerator();
            return new AnonymousVectorScorer1(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer1 : IVectorScorer
        {
            public float Score()
            {
                return scorer.Score(iterator.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public IVectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return IVectorScorer.BulkClass.FromRandomScorerSparse(scorer, iterator, matchingDocs);
            }

            private readonly IRandomVectorScorer scorer;
            private readonly DocIndexIterator iterator;
            public AnonymousVectorScorer1(IRandomVectorScorer scorer, DocIndexIterator iterator)
            {
                this.scorer = scorer;
                this.iterator = iterator;
            }
        }
    }

    private class EmptyOffHeapVectorValues : OffHeapByteVectorValues
    {
        public EmptyOffHeapVectorValues(int dimension, IFlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction vectorSimilarityFunction) : base(dimension, 0, null, 0, flatVectorsScorer, vectorSimilarityFunction)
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

        public override byte[] VectorValue(int ord)
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override EmptyOffHeapVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override int OrdToDoc(int ord)
        {
            throw new NotSupportedException();
        }

        public override IBits GetAcceptOrds(IBits acceptDocs)
        {
            return null;
        }

        public override IVectorScorer Scorer(byte[] query)
        {
            return null;
        }
    }
}
