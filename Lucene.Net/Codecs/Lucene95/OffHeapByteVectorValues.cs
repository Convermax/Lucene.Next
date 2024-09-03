using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene90;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using Org.Apache.Lucene.Util.Packed;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene95;
public abstract class OffHeapByteVectorValues : ByteVectorValues, RandomAccessVectorValues.Bytes
{
    protected readonly int dimension;
    protected readonly int size;
    protected readonly IndexInput slice;
    protected int lastOrd = -1;
    protected readonly byte[] binaryValue;
    protected readonly ByteBuffer byteBuffer;
    protected readonly int byteSize;
    protected readonly VectorSimilarityFunction similarityFunction;
    protected readonly FlatVectorsScorer flatVectorsScorer;
    internal OffHeapByteVectorValues(int dimension, int size, IndexInput slice, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction)
    {
        this.dimension = dimension;
        this.size = size;
        this.slice = slice;
        this.byteSize = byteSize;
        byteBuffer = ByteBuffer.Allocate(byteSize);
        binaryValue = byteBuffer.Array();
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

    public virtual byte[] VectorValue(int targetOrd)
    {
        if (lastOrd != targetOrd)
        {
            ReadValue(targetOrd);
            lastOrd = targetOrd;
        }

        return binaryValue;
    }

    public virtual IndexInput GetSlice()
    {
        return slice;
    }

    private void ReadValue(int targetOrd)
    {
        slice.Seek((long)(targetOrd) * byteSize);
        slice.ReadBytes(byteBuffer.Array(), byteBuffer.ArrayOffset(), byteSize);
    }

    public static OffHeapByteVectorValues Load(VectorSimilarityFunction vectorSimilarityFunction, FlatVectorsScorer flatVectorsScorer, OrdToDocDISIReaderConfiguration configuration, VectorEncoding vectorEncoding, int dimension, long vectorDataOffset, long vectorDataLength, IndexInput vectorData)
    {
        if (configuration.IsEmpty() || vectorEncoding != VectorEncoding.BYTE)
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
        private int doc = -1;
        public DenseOffHeapVectorValues(int dimension, int size, IndexInput slice, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction vectorSimilarityFunction) : base(dimension, size, slice, byteSize, flatVectorsScorer, vectorSimilarityFunction)
        {
        }

        public override byte[] VectorValue()
        {
            return VectorValue(doc);
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target >= size)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = target;
        }

        public override DenseOffHeapVectorValues Copy()
        {
            return new DenseOffHeapVectorValues(dimension, size, slice.Clone(), byteSize, flatVectorsScorer, similarityFunction);
        }

        public virtual Bits GetAcceptOrds(Bits acceptDocs)
        {
            return acceptDocs;
        }

        public override VectorScorer Scorer(byte[] query)
        {
            DenseOffHeapVectorValues copy = Copy();
            RandomVectorScorer scorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer(scorer, copy);
        }

        private sealed class AnonymousVectorScorer : VectorScorer
        {
            public float Score()
            {
                return scorer.Score(copy.doc);
            }

            public DocIdSetIterator GetEnumerator()
            {
                return copy;
            }

            private readonly RandomVectorScorer scorer;
            private readonly DenseOffHeapVectorValues copy;
            public AnonymousVectorScorer(RandomVectorScorer scorer, DenseOffHeapVectorValues copy)
            {
                this.scorer = scorer;
                this.copy = copy;
            }
        }

        public override int GetVectorByteLength()
        {
            throw new NotImplementedException();
        }
    }

    private class SparseOffHeapVectorValues : OffHeapByteVectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        private readonly IndexedDISI disi;
        // dataIn was used to init a new IndexedDIS for #randomAccess()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;
        public SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, IndexInput dataIn, IndexInput slice, int dimension, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction vectorSimilarityFunction) : base(dimension, configuration.size, slice, byteSize, flatVectorsScorer, vectorSimilarityFunction)
        {
            this.configuration = configuration;
            RandomAccessInput addressesData = dataIn.RandomAccessSlice(configuration.addressesOffset, configuration.addressesLength);
            this.dataIn = dataIn;
            this.ordToDoc = DirectMonotonicReader.GetInstance(configuration.meta, addressesData);
            this.disi = new IndexedDISI(dataIn, configuration.docsWithFieldOffset, configuration.docsWithFieldLength, configuration.jumpTableEntryCount, configuration.denseRankPower, configuration.size);
        }

        public override byte[] VectorValue()
        {
            return VectorValue(disi.Index());
        }

        public override int DocID()
        {
            return disi.DocID();
        }

        public override int NextDoc()
        {
            return disi.NextDoc();
        }

        public override int Advance(int target)
        {
            return disi.Advance(target);
        }

        public override SparseOffHeapVectorValues Copy()
        {
            return new SparseOffHeapVectorValues(configuration, dataIn, slice.Clone(), dimension, byteSize, flatVectorsScorer, similarityFunction);
        }

        public virtual int OrdToDoc(int ord)
        {
            return (int)(ordToDoc[ord]);
        }

        public virtual Bits GetAcceptOrds(Bits acceptDocs)
        {
            if (acceptDocs == null)
            {
                return null;
            }

            return new AnonymousBits(this, acceptDocs);
        }

        private sealed class AnonymousBits : Bits
        {
            public bool Get(int index)
            {
                return acceptDocs[this.pclass.OrdToDoc(index)];
            }

            public int Length()
            {
                return this.pclass.pclass.size;
            }

            private readonly SparseOffHeapVectorValues pclass;
            private readonly Bits acceptDocs;
            public AnonymousBits(SparseOffHeapVectorValues pclass, Bits acceptDocs)
            {
                this.pclass = pclass;
                this.acceptDocs = acceptDocs;
            }
        }

        public override VectorScorer Scorer(byte[] query)
        {
            SparseOffHeapVectorValues copy = Copy();
            RandomVectorScorer scorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer1(scorer, copy);
        }

        private sealed class AnonymousVectorScorer1 : VectorScorer
        {
            public float Score()
            {
                return scorer.Score(copy.disi.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return copy;
            }

            private readonly RandomVectorScorer scorer;
            private readonly SparseOffHeapVectorValues copy;
            public AnonymousVectorScorer1(RandomVectorScorer scorer, SparseOffHeapVectorValues copy)
            {
                this.scorer = scorer;
                this.copy = copy;
            }
        }

        public override int GetVectorByteLength()
        {
            throw new NotImplementedException();
        }

        private readonly OffHeapByteVectorValues pclass;
    }

    private class EmptyOffHeapVectorValues : OffHeapByteVectorValues
    {
        public EmptyOffHeapVectorValues(int dimension, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction vectorSimilarityFunction) : base(dimension, 0, null, 0, flatVectorsScorer, vectorSimilarityFunction)
        {
        }

        private int doc = -1;
        public override int Dimension()
        {
            return base.Dimension();
        }

        public override int Size()
        {
            return 0;
        }

        public override byte[] VectorValue()
        {
            throw new NotSupportedException();
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            return doc = NO_MORE_DOCS;
        }

        public override EmptyOffHeapVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override byte[] VectorValue(int targetOrd)
        {
            throw new NotSupportedException();
        }

        public virtual int OrdToDoc(int ord)
        {
            throw new NotSupportedException();
        }

        public virtual Bits GetAcceptOrds(Bits acceptDocs)
        {
            return null;
        }

        public override VectorScorer Scorer(byte[] query)
        {
            return null;
        }

        public override int GetVectorByteLength()
        {
            throw new NotImplementedException();
        }
    }

    public abstract Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Bytes Copy();
    public abstract Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues Copy();
    public abstract int GetVectorByteLength();
}