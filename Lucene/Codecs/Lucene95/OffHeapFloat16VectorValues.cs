using Lucene.Store;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene90;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Packed;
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

namespace Lucene.Codecs.Lucene95;
/// <summary>
/// Read the vector values from the index input. This supports both iterated and random access.
/// </summary>
public abstract class OffHeapFloat16VectorValues : Float16VectorValues, HasIndexSlice
{
    protected readonly int dimension;
    protected readonly int size;
    protected readonly IndexInput slice;
    protected readonly int byteSize;
    protected int lastOrd = -1;
    protected readonly short[] value;
    protected readonly VectorSimilarityFunction similarityFunction;
    protected readonly FlatVectorsScorer flatVectorsScorer;

    internal OffHeapFloat16VectorValues(int dimension, int size, IndexInput slice, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction)
    {
        this.dimension = dimension;
        this.size = size;
        this.slice = slice;
        this.byteSize = byteSize;
        this.similarityFunction = similarityFunction;
        this.flatVectorsScorer = flatVectorsScorer;
        value = new short[dimension];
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

    public override short[] VectorValue(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return value;
        }

        slice.Seek((long)targetOrd * byteSize);
        slice.ReadShorts(value, 0, dimension);
        lastOrd = targetOrd;
        return value;
    }

    public override VectorEncoding GetEncoding()
    {
        return VectorEncoding.FLOAT16;
    }

    public override void Prefetch(int[] ordsToPrefetch, int numOrds)
    {
        if (ordsToPrefetch == null)
        {
            return;
        }

        int finalNumOrds = Math.Min(numOrds, ordsToPrefetch.Length);
        if (finalNumOrds <= 1)
        {
            return;
        }

        // calculate offset and prefetch immediately
        for (int i = 0; i < finalNumOrds; i++)
        {
            long offset = (long)ordsToPrefetch[i] * byteSize;
            slice.Prefetch(offset, byteSize);
        }
    }

    public static OffHeapFloat16VectorValues Load(VectorSimilarityFunction vectorSimilarityFunction, FlatVectorsScorer flatVectorsScorer, OrdToDocDISIReaderConfiguration configuration, VectorEncoding vectorEncoding, int dimension, long vectorDataOffset, long vectorDataLength, IndexInput vectorData)
    {
        if (configuration.docsWithFieldOffset == -2 || vectorEncoding != VectorEncoding.FLOAT16)
        {
            return new EmptyOffHeapVectorValues(dimension, flatVectorsScorer, vectorSimilarityFunction);
        }

        IndexInput bytesSlice = vectorData.Slice("vector-data", vectorDataOffset, vectorDataLength);
        int byteSize = dimension * sizeof(short);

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
    /// Dense vector values that are stored off-heap. This is the case when every doc has a vector.
    /// </summary>
    public class DenseOffHeapVectorValues : OffHeapFloat16VectorValues
    {
        public DenseOffHeapVectorValues(int dimension, int size, IndexInput slice, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, size, slice, byteSize, flatVectorsScorer, similarityFunction)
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

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return acceptDocs;
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override VectorScorer Scorer(short[] query)
        {
            DenseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer randomVectorScorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer(randomVectorScorer, iterator);
        }

        private sealed class AnonymousVectorScorer(RandomVectorScorer randomVectorScorer, DocIndexIterator iterator) : VectorScorer
        {
            public float Score()
            {
                return randomVectorScorer.Score(iterator.DocID());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public VectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return VectorScorer.BulkClass.FromRandomScorerDense(randomVectorScorer, iterator, matchingDocs);
            }
        }
    }

    private class SparseOffHeapVectorValues : OffHeapFloat16VectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        private readonly IndexedDISI disi;
        // dataIn was used to init a new IndexedDISI for #randomAccess()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;

        public SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, IndexInput dataIn, IndexInput slice, int dimension, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, configuration.size, slice, byteSize, flatVectorsScorer, similarityFunction)
        {
            this.configuration = configuration;
            RandomAccessInput addressesData = dataIn.RandomAccessSlice(configuration.addressesOffset, configuration.addressesLength);
            this.dataIn = dataIn;
            this.ordToDoc = DirectMonotonicReader.GetInstance(configuration.meta, addressesData);
            this.disi = new IndexedDISI(dataIn, configuration.docsWithFieldOffset, configuration.docsWithFieldLength, configuration.jumpTableEntryCount, configuration.denseRankPower, configuration.size);
        }

        public override SparseOffHeapVectorValues Copy()
        {
            return new SparseOffHeapVectorValues(configuration, dataIn, slice.Clone(), dimension, byteSize, flatVectorsScorer, similarityFunction);
        }

        public override int OrdToDoc(int ord)
        {
            return (int)(ordToDoc[ord]);
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            if (acceptDocs == null)
            {
                return null;
            }

            return new AnonymousBits(this, acceptDocs);
        }

        private sealed class AnonymousBits(SparseOffHeapVectorValues pclass, Bits acceptDocs) : Bits
        {
            public bool Get(int index)
            {
                return acceptDocs[pclass.OrdToDoc(index)];
            }

            public int Length()
            {
                return pclass.size;
            }
        }

        public override DocIndexIterator GetEnumerator()
        {
            return IndexedDISI.AsDocIndexIterator(disi);
        }

        public override VectorScorer Scorer(short[] query)
        {
            SparseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer randomVectorScorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer1(randomVectorScorer, iterator);
        }

        private sealed class AnonymousVectorScorer1(RandomVectorScorer randomVectorScorer, DocIndexIterator iterator) : VectorScorer
        {
            public float Score()
            {
                return randomVectorScorer.Score(iterator.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public VectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return VectorScorer.BulkClass.FromRandomScorerSparse(randomVectorScorer, iterator, matchingDocs);
            }
        }
    }

    private class EmptyOffHeapVectorValues : OffHeapFloat16VectorValues
    {
        public EmptyOffHeapVectorValues(int dimension, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, 0, null, 0, flatVectorsScorer, similarityFunction)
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

        public override short[] VectorValue(int targetOrd)
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return null;
        }

        public override VectorScorer Scorer(short[] query)
        {
            return null;
        }
    }
}
