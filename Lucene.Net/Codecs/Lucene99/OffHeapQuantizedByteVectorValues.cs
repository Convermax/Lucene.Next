using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene90;
using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using Org.Apache.Lucene.Util.Packed;
using Org.Apache.Lucene.Util.Quantization;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public abstract class OffHeapQuantizedByteVectorValues : QuantizedByteVectorValues, RandomAccessQuantizedByteVectorValues
{
    protected readonly int dimension;
    protected readonly int size;
    protected readonly int numBytes;
    protected readonly ScalarQuantizer scalarQuantizer;
    protected readonly VectorSimilarityFunction similarityFunction;
    protected readonly FlatVectorsScorer vectorsScorer;
    protected readonly bool compress;
    protected readonly IndexInput slice;
    protected readonly byte[] binaryValue;
    protected readonly ByteBuffer byteBuffer;
    protected readonly int byteSize;
    protected int lastOrd = -1;
    protected readonly float[] scoreCorrectionConstant = new float[1];
    internal static void DecompressBytes(byte[] compressed, int numBytes)
    {
        if (numBytes == compressed.Length)
        {
            return;
        }

        if (numBytes << 1 != compressed.Length)
        {
            throw new ArgumentException("numBytes: " + numBytes + " does not match compressed length: " + compressed.Length);
        }

        for (int i = 0; i < numBytes; ++i)
        {
            compressed[numBytes + i] = (byte)((compressed[i] & 0x0F));
            compressed[i] = (byte)(((compressed[i] & 0xFF) >> 4));
        }
    }

    internal static byte[] CompressedArray(int dimension, byte bits)
    {
        if (bits <= 4)
        {
            return new byte[(dimension + 1) >> 1];
        }
        else
        {
            return null;
        }
    }

    internal static void CompressBytes(byte[] raw, byte[] compressed)
    {
        if (compressed.Length != ((raw.Length + 1) >> 1))
        {
            throw new ArgumentException("compressed length: " + compressed.Length + " does not match raw length: " + raw.Length);
        }

        for (int i = 0; i < compressed.Length; ++i)
        {
            int v = (raw[i] << 4) | raw[compressed.Length + i];
            compressed[i] = (byte)(v);
        }
    }

    internal OffHeapQuantizedByteVectorValues(int dimension, int size, ScalarQuantizer scalarQuantizer, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, bool compress, IndexInput slice)
    {
        this.dimension = dimension;
        this.size = size;
        this.slice = slice;
        this.scalarQuantizer = scalarQuantizer;
        this.compress = compress;
        if (scalarQuantizer.GetBits() <= 4 && compress)
        {
            this.numBytes = (dimension + 1) >> 1;
        }
        else
        {
            this.numBytes = dimension;
        }

        this.byteSize = this.numBytes + sizeof(float);
        byteBuffer = ByteBuffer.Allocate(dimension);
        binaryValue = byteBuffer.Array();
        this.similarityFunction = similarityFunction;
        this.vectorsScorer = vectorsScorer;
    }

    public virtual ScalarQuantizer GetScalarQuantizer()
    {
        return scalarQuantizer;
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
        if (lastOrd == targetOrd)
        {
            return binaryValue;
        }

        slice.Seek((long)(targetOrd) * byteSize);
        slice.ReadBytes(byteBuffer.Array(), byteBuffer.ArrayOffset(), numBytes);
        slice.ReadFloats(scoreCorrectionConstant, 0, 1);
        DecompressBytes(binaryValue, numBytes);
        lastOrd = targetOrd;
        return binaryValue;
    }

    public override float GetScoreCorrectionConstant()
    {
        return scoreCorrectionConstant[0];
    }

    public virtual float GetScoreCorrectionConstant(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return scoreCorrectionConstant[0];
        }

        slice.Seek(((long)(targetOrd) * byteSize) + numBytes);
        slice.ReadFloats(scoreCorrectionConstant, 0, 1);
        return scoreCorrectionConstant[0];
    }

    public virtual IndexInput GetSlice()
    {
        return slice;
    }

    public virtual int GetVectorByteLength()
    {
        return numBytes;
    }

    public static OffHeapQuantizedByteVectorValues Load(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, ScalarQuantizer scalarQuantizer, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, bool compress, long quantizedVectorDataOffset, long quantizedVectorDataLength, IndexInput vectorData)
    {
        if (configuration.IsEmpty())
        {
            return new EmptyOffHeapVectorValues(dimension, similarityFunction, vectorsScorer);
        }

        IndexInput bytesSlice = vectorData.Slice("quantized-vector-data", quantizedVectorDataOffset, quantizedVectorDataLength);
        if (configuration.IsDense())
        {
            return new DenseOffHeapVectorValues(dimension, size, scalarQuantizer, compress, similarityFunction, vectorsScorer, bytesSlice);
        }
        else
        {
            return new SparseOffHeapVectorValues(configuration, dimension, size, scalarQuantizer, compress, vectorData, similarityFunction, vectorsScorer, bytesSlice);
        }
    }

    /// <summary>
    /// Dense vector values that are stored off-heap. This is the most common case when every doc has a
    /// vector.
    /// </summary>
    public class DenseOffHeapVectorValues : OffHeapQuantizedByteVectorValues
    {
        private int doc = -1;
        public DenseOffHeapVectorValues(int dimension, int size, ScalarQuantizer scalarQuantizer, bool compress, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, scalarQuantizer, similarityFunction, vectorsScorer, compress, slice)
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
            return new DenseOffHeapVectorValues(dimension, size, scalarQuantizer, compress, similarityFunction, vectorsScorer, slice.Clone());
        }

        public virtual Bits GetAcceptOrds(Bits acceptDocs)
        {
            return acceptDocs;
        }

        public override VectorScorer Scorer(float[] target)
        {
            DenseOffHeapVectorValues copy = Copy();
            RandomVectorScorer vectorScorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer(vectorScorer, copy);
        }

        private sealed class AnonymousVectorScorer : VectorScorer
        {
            public float Score()
            {
                return vectorScorer.Score(copy.doc);
            }

            public DocIdSetIterator GetEnumerator()
            {
                return copy;
            }

            private readonly RandomVectorScorer vectorScorer;
            private readonly DenseOffHeapVectorValues copy;
            public AnonymousVectorScorer(RandomVectorScorer vectorScorer, DenseOffHeapVectorValues copy)
            {
                this.vectorScorer = vectorScorer;
                this.copy = copy;
            }
        }
    }

    private class SparseOffHeapVectorValues : OffHeapQuantizedByteVectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        private readonly IndexedDISI disi;
        // dataIn was used to init a new IndexedDIS for #randomAccess()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;
        public SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, ScalarQuantizer scalarQuantizer, bool compress, IndexInput dataIn, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, scalarQuantizer, similarityFunction, vectorsScorer, compress, slice)
        {
            this.configuration = configuration;
            this.dataIn = dataIn;
            this.ordToDoc = configuration.GetDirectMonotonicReader(dataIn);
            this.disi = configuration.GetIndexedDISI(dataIn);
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
            return new SparseOffHeapVectorValues(configuration, dimension, size, scalarQuantizer, compress, dataIn, similarityFunction, vectorsScorer, slice.Clone());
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

        public override VectorScorer Scorer(float[] target)
        {
            SparseOffHeapVectorValues copy = Copy();
            RandomVectorScorer vectorScorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer1(vectorScorer, copy);
        }

        private sealed class AnonymousVectorScorer1 : VectorScorer
        {
            public float Score()
            {
                return vectorScorer.Score(copy.disi.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return copy;
            }

            private readonly RandomVectorScorer vectorScorer;
            private readonly SparseOffHeapVectorValues copy;
            public AnonymousVectorScorer1(RandomVectorScorer vectorScorer, SparseOffHeapVectorValues copy)
            {
                this.vectorScorer = vectorScorer;
                this.copy = copy;
            }
        }

        private readonly OffHeapQuantizedByteVectorValues pclass;
    }

    private class EmptyOffHeapVectorValues : OffHeapQuantizedByteVectorValues
    {
        public EmptyOffHeapVectorValues(int dimension, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer) : base(dimension, 0, new ScalarQuantizer(-1, 1, (byte)(7)), similarityFunction, vectorsScorer, false, null)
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

        public override VectorScorer Scorer(float[] target)
        {
            return null;
        }
    }

    public abstract Org.Apache.Lucene.Util.Quantization.RandomAccessQuantizedByteVectorValues Copy();
    public abstract Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Bytes Copy();
    public abstract Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues Copy();
}