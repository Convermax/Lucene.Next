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
public abstract class OffHeapFloatVectorValues : FloatVectorValues, RandomAccessVectorValues.Floats
{
    protected readonly int dimension;
    protected readonly int size;
    protected readonly IndexInput slice;
    protected readonly int byteSize;
    protected int lastOrd = -1;
    protected readonly float[] value;
    protected readonly VectorSimilarityFunction similarityFunction;
    protected readonly FlatVectorsScorer flatVectorsScorer;
    internal OffHeapFloatVectorValues(int dimension, int size, IndexInput slice, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction)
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

    public virtual float[] VectorValue(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return value;
        }

        slice.Seek((long)(targetOrd) * byteSize);
        slice.ReadFloats(value, 0, value.Length);
        lastOrd = targetOrd;
        return value;
    }

    public static OffHeapFloatVectorValues Load(VectorSimilarityFunction vectorSimilarityFunction, FlatVectorsScorer flatVectorsScorer, OrdToDocDISIReaderConfiguration configuration, VectorEncoding vectorEncoding, int dimension, long vectorDataOffset, long vectorDataLength, IndexInput vectorData)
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
        private int doc = -1;
        public DenseOffHeapVectorValues(int dimension, int size, IndexInput slice, int byteSize, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, size, slice, byteSize, flatVectorsScorer, similarityFunction)
        {
        }

        public override float[] VectorValue()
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

        public override VectorScorer Scorer(float[] query)
        {
            DenseOffHeapVectorValues copy = Copy();
            RandomVectorScorer randomVectorScorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer(randomVectorScorer, copy);
        }

        private sealed class AnonymousVectorScorer : VectorScorer
        {
            public float Score()
            {
                return randomVectorScorer.Score(copy.doc);
            }

            public DocIdSetIterator GetEnumerator()
            {
                return copy;
            }

            private readonly RandomVectorScorer randomVectorScorer;
            private readonly DenseOffHeapVectorValues copy;
            public AnonymousVectorScorer(RandomVectorScorer randomVectorScorer, DenseOffHeapVectorValues copy)
            {
                this.randomVectorScorer = randomVectorScorer;
                this.copy = copy;
            }
        }

        public override int GetVectorByteLength()
        {
            throw new NotImplementedException();
        }
    }

    private class SparseOffHeapVectorValues : OffHeapFloatVectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        private readonly IndexedDISI disi;
        // dataIn was used to init a new IndexedDIS for #randomAccess()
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

        public override float[] VectorValue()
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

        public override VectorScorer Scorer(float[] query)
        {
            SparseOffHeapVectorValues copy = Copy();
            RandomVectorScorer randomVectorScorer = flatVectorsScorer.GetRandomVectorScorer(similarityFunction, copy, query);
            return new AnonymousVectorScorer1(randomVectorScorer, copy);
        }

        private sealed class AnonymousVectorScorer1 : VectorScorer
        {
            public float Score()
            {
                return randomVectorScorer.Score(copy.disi.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return copy;
            }

            private readonly RandomVectorScorer randomVectorScorer;
            private readonly SparseOffHeapVectorValues copy;
            public AnonymousVectorScorer1(RandomVectorScorer randomVectorScorer, SparseOffHeapVectorValues copy)
            {
                this.randomVectorScorer = randomVectorScorer;
                this.copy = copy;
            }
        }

        public override int GetVectorByteLength()
        {
            throw new NotImplementedException();
        }

        private readonly OffHeapFloatVectorValues pclass;
    }

    private class EmptyOffHeapVectorValues : OffHeapFloatVectorValues
    {
        public EmptyOffHeapVectorValues(int dimension, FlatVectorsScorer flatVectorsScorer, VectorSimilarityFunction similarityFunction) : base(dimension, 0, null, 0, flatVectorsScorer, similarityFunction)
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

        public override float[] VectorValue()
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

        public override float[] VectorValue(int targetOrd)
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

        public override VectorScorer Scorer(float[] query)
        {
            return null;
        }

        public override int GetVectorByteLength()
        {
            throw new NotImplementedException();
        }
    }

    public abstract Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Floats Copy();
    public abstract Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues Copy();
    public abstract int GetVectorByteLength();
}