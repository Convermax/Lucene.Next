using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene90;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Util.Packed;
using Lucene.Util.Quantization;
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
public abstract class OffHeapScalarQuantizedVectorValues : QuantizedByteVectorValues
{
    internal readonly int dimension;
    internal readonly int size;
    internal readonly VectorSimilarityFunction similarityFunction;
    internal readonly FlatVectorsScorer vectorsScorer;
    internal readonly IndexInput slice;
    internal readonly byte[] vectorValue;
    internal readonly ByteBuffer byteBuffer;
    internal readonly int byteSize;
    private int lastOrd = -1;
    internal readonly float[] correctiveValues;
    internal int quantizedComponentSum;
    internal readonly OptimizedScalarQuantizer quantizer;
    internal readonly ScalarEncoding encoding;
    internal readonly float[] centroid;
    internal readonly float centroidDp;
    internal readonly bool isQuerySide;
    internal OffHeapScalarQuantizedVectorValues(int dimension, int size, float[] centroid, float centroidDp, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : this(false, dimension, size, centroid, centroidDp, quantizer, encoding, similarityFunction, vectorsScorer, slice)
    {
    }

    internal OffHeapScalarQuantizedVectorValues(bool isQuerySide, int dimension, int size, float[] centroid, float centroidDp, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice)
    {
        if (!(isQuerySide == false || encoding.IsAsymmetric()))
            throw new InvalidOperationException("isQuerySide==false||encoding.IsAsymmetric()");
        this.isQuerySide = isQuerySide;
        this.dimension = dimension;
        this.size = size;
        this.similarityFunction = similarityFunction;
        this.vectorsScorer = vectorsScorer;
        this.slice = slice;
        this.centroid = centroid;
        this.centroidDp = centroidDp;
        this.correctiveValues = new float[3];
        this.encoding = encoding;
        int docPackedLength = isQuerySide ? encoding.GetQueryPackedLength(dimension) : encoding.GetDocPackedLength(dimension);
        this.byteSize = docPackedLength + (sizeof(float) * 3) + sizeof(int);
        this.byteBuffer = ByteBuffer.Wrap(new byte[docPackedLength]);
        this.vectorValue = byteBuffer.Array;
        this.quantizer = quantizer;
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
        if (lastOrd == targetOrd)
        {
            return vectorValue;
        }

        slice.Seek((long)(targetOrd) * byteSize);
        slice.ReadBytes(byteBuffer.Array, byteBuffer.ArrayOffset, vectorValue.Length);
        slice.ReadFloats(correctiveValues, 0, 3);
        quantizedComponentSum = slice.ReadInt();
        lastOrd = targetOrd;
        return vectorValue;
    }

    public override IndexInput GetSlice()
    {
        return slice;
    }

    public override float GetCentroidDP()
    {
        return centroidDp;
    }

    public override OptimizedScalarQuantizer.QuantizationResult GetCorrectiveTerms(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return new OptimizedScalarQuantizer.QuantizationResult(correctiveValues[0], correctiveValues[1], correctiveValues[2], quantizedComponentSum);
        }

        slice.Seek(((long)(targetOrd) * byteSize) + vectorValue.Length);
        slice.ReadFloats(correctiveValues, 0, 3);
        quantizedComponentSum = slice.ReadInt();
        return new OptimizedScalarQuantizer.QuantizationResult(correctiveValues[0], correctiveValues[1], correctiveValues[2], quantizedComponentSum);
    }

    public override OptimizedScalarQuantizer GetQuantizer()
    {
        return quantizer;
    }

    public override ScalarEncoding GetScalarEncoding()
    {
        return encoding;
    }

    public override float[] GetCentroid()
    {
        return centroid;
    }

    public override int GetVectorByteLength()
    {
        return vectorValue.Length;
    }

    /// <summary>
    /// Packs two 4-bit values per output byte: the upper half holds {@code unpacked[i]}.
    /// </summary>

    public static void PackNibbles(byte[] unpacked, byte[] packed)
    {
        if (!(unpacked.Length == packed.Length * 2))
            throw new InvalidOperationException("unpacked.length==packed.length*2");
        for (int i = 0; i < packed.Length; i++)
        {
            int x = unpacked[i] << 4 | unpacked[packed.Length + i];
            packed[i] = (byte)(x);
        }
    }

    /// <summary>
    /// Unpacks two 4-bit values per input byte, the reverse of {@link #packNibbles}.
    /// </summary>

    public static void UnpackNibbles(byte[] packed, byte[] unpacked)
    {
        if (!(unpacked.Length == packed.Length * 2))
            throw new InvalidOperationException("unpacked.length==packed.length*2");
        for (int i = 0; i < packed.Length; i++)
        {
            unpacked[i] = (byte)(((packed[i] >> 4) & 0x0F));
            unpacked[packed.Length + i] = (byte)((packed[i] & 0x0F));
        }
    }

    internal static OffHeapScalarQuantizedVectorValues Load(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, float[] centroid, float centroidDp, long quantizedVectorDataOffset, long quantizedVectorDataLength, IndexInput vectorData)
    {
        if (configuration.IsEmpty())
        {
            return new EmptyOffHeapVectorValues(dimension, similarityFunction, vectorsScorer);
        }

        if (!(centroid != null))
            throw new InvalidOperationException("centroid!=null");
        IndexInput bytesSlice = vectorData.Slice("quantized-vector-data", quantizedVectorDataOffset, quantizedVectorDataLength);
        if (configuration.IsDense())
        {
            return new DenseOffHeapVectorValues(dimension, size, centroid, centroidDp, quantizer, encoding, similarityFunction, vectorsScorer, bytesSlice);
        }
        else
        {
            return new SparseOffHeapVectorValues(configuration, dimension, size, centroid, centroidDp, quantizer, encoding, vectorData, similarityFunction, vectorsScorer, bytesSlice);
        }
    }

    /// <summary>
    /// Dense off-heap scalar quantized vector values
    /// </summary>
    public class DenseOffHeapVectorValues : OffHeapScalarQuantizedVectorValues
    {
        internal DenseOffHeapVectorValues(int dimension, int size, float[] centroid, float centroidDp, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, centroid, centroidDp, quantizer, encoding, similarityFunction, vectorsScorer, slice)
        {
        }

        /// <summary>
        /// Creates dense off-heap scalar quantized vector values over the given slice.
        /// </summary>

        public DenseOffHeapVectorValues(bool isQuerySide, int dimension, int size, float[] centroid, float centroidDp, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(isQuerySide, dimension, size, centroid, centroidDp, quantizer, encoding, similarityFunction, vectorsScorer, slice)
        {
        }

        public override OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues Copy()
        {
            return new OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues(isQuerySide, dimension, size, centroid, centroidDp, quantizer, encoding, similarityFunction, vectorsScorer, slice.Clone());
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return acceptDocs;
        }

        public override VectorScorer Scorer(float[] target)
        {
            if (!(isQuerySide == false))
                throw new InvalidOperationException("isQuerySide==false");
            OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer scorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer : VectorScorer
        {
            public float Score()
            {
                return scorer.Score(iterator.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public VectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return VectorScorer.BulkClass.FromRandomScorerDense(scorer, iterator, matchingDocs);
            }

            private readonly RandomVectorScorer scorer;
            private readonly DocIndexIterator iterator;
            public AnonymousVectorScorer(RandomVectorScorer scorer, DocIndexIterator iterator)
            {
                this.scorer = scorer;
                this.iterator = iterator;
            }
        }

        public override VectorScorer Scorer(short[] target)
        {
            if (!(isQuerySide == false))
                throw new InvalidOperationException("isQuerySide==false");
            OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer scorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer2(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer2(RandomVectorScorer scorer, DocIndexIterator iterator) : VectorScorer
        {
            public float Score()
            {
                return scorer.Score(iterator.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public VectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return VectorScorer.BulkClass.FromRandomScorerDense(scorer, iterator, matchingDocs);
            }
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }
    }

    /// <summary>
    /// Sparse off-heap scalar quantized vector values
    /// </summary>
    private class SparseOffHeapVectorValues : OffHeapScalarQuantizedVectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        private readonly IndexedDISI disi;
        // dataIn was used to init a new IndexedDIS for #randomAccess()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;
        internal SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, float[] centroid, float centroidDp, OptimizedScalarQuantizer quantizer, ScalarEncoding encoding, IndexInput dataIn, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, centroid, centroidDp, quantizer, encoding, similarityFunction, vectorsScorer, slice)
        {
            if (!(isQuerySide == false))
                throw new InvalidOperationException("isQuerySide==false");
            this.configuration = configuration;
            this.dataIn = dataIn;
            this.ordToDoc = configuration.GetDirectMonotonicReader(dataIn);
            this.disi = configuration.GetIndexedDISI(dataIn);
        }

        public override SparseOffHeapVectorValues Copy()
        {
            if (!(isQuerySide == false))
                throw new InvalidOperationException("isQuerySide==false");
            return new SparseOffHeapVectorValues(configuration, dimension, size, centroid, centroidDp, quantizer, encoding, dataIn, similarityFunction, vectorsScorer, slice.Clone());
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

        private sealed class AnonymousBits : Bits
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
            private readonly Bits acceptDocs;
            public AnonymousBits(SparseOffHeapVectorValues pclass, Bits acceptDocs)
            {
                this.pclass = pclass;
                this.acceptDocs = acceptDocs;
            }
        }

        public override DocIndexIterator GetEnumerator()
        {
            return IndexedDISI.AsDocIndexIterator(disi);
        }

        public override VectorScorer Scorer(float[] target)
        {
            if (!(isQuerySide == false))
                throw new InvalidOperationException("isQuerySide==false");
            SparseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer scorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer1(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer1 : VectorScorer
        {
            public float Score()
            {
                return scorer.Score(iterator.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public VectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return VectorScorer.BulkClass.FromRandomScorerSparse(scorer, iterator, matchingDocs);
            }

            private readonly RandomVectorScorer scorer;
            private readonly DocIndexIterator iterator;
            public AnonymousVectorScorer1(RandomVectorScorer scorer, DocIndexIterator iterator)
            {
                this.scorer = scorer;
                this.iterator = iterator;
            }
        }

        public override VectorScorer Scorer(short[] target)
        {
            if (!(isQuerySide == false))
                throw new InvalidOperationException("isQuerySide==false");
            SparseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer scorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer3(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer3(RandomVectorScorer scorer, DocIndexIterator iterator) : VectorScorer
        {
            public float Score()
            {
                return scorer.Score(iterator.Index());
            }

            public DocIdSetIterator GetEnumerator()
            {
                return iterator;
            }

            public VectorScorer.BulkClass Bulk(DocIdSetIterator matchingDocs)
            {
                return VectorScorer.BulkClass.FromRandomScorerSparse(scorer, iterator, matchingDocs);
            }
        }

    }

    private class EmptyOffHeapVectorValues : OffHeapScalarQuantizedVectorValues
    {
        internal EmptyOffHeapVectorValues(int dimension, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer) : base(dimension, 0, null, float.NaN, null, ScalarEncoding.UNSIGNED_BYTE, similarityFunction, vectorsScorer, null)
        {
            if (!(isQuerySide == false))
                throw new InvalidOperationException("isQuerySide==false");
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override OffHeapScalarQuantizedVectorValues.DenseOffHeapVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return null;
        }

        public override VectorScorer Scorer(float[] target)
        {
            return null;
        }

        public override VectorScorer Scorer(short[] target)
        {
            return null;
        }
    }
}