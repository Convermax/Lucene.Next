using static Lucene.Util.Quantization.OptimizedScalarQuantizer;
using static Lucene.Util.Quantization.QuantizedByteVectorValues.ScalarEncoding;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Util;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene90;
using Lucene.Codecs.Lucene95;
using Lucene.Index;
using Lucene.Search;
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
/// <summary>
/// Reads quantized vector values from the index input and returns float16 vector values after
/// dequantizing them.
///
/// <p>Used for read-only indexes whose raw float16 vectors have been dropped to save storage: only
/// the scalar-quantized bytes remain, so {@link #vectorValue(int)} reconstructs float16 values by
/// dequantizing them, with some precision loss relative to the original float16 vectors.
/// </summary>
/// <remarks>@lucene.internal</remarks>
internal abstract class OffHeapScalarQuantizedFloat16VectorValues : Float16VectorValues, HasIndexSlice
{
    internal readonly int dimension;
    internal readonly int size;
    internal readonly VectorSimilarityFunction similarityFunction;
    internal readonly FlatVectorsScorer vectorsScorer;

    internal readonly IndexInput slice;
    internal readonly short[] vectorValue;
    internal readonly byte[] byteValue;
    internal readonly ByteBuffer byteBuffer;
    internal readonly byte[] unpackedByteVectorValue;
    internal readonly int byteSize;
    private int lastOrd = -1;
    internal readonly float[] correctiveValues;
    internal int quantizedComponentSum;
    internal readonly ScalarEncoding encoding;
    internal readonly float[] centroid;

    internal OffHeapScalarQuantizedFloat16VectorValues(int dimension, int size, float[] centroid, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice)
    {
        this.dimension = dimension;
        this.size = size;
        this.similarityFunction = similarityFunction;
        this.vectorsScorer = vectorsScorer;
        this.slice = slice;
        this.centroid = centroid;
        this.correctiveValues = new float[3];
        this.encoding = encoding;
        int docPackedLength = encoding.GetDocPackedLength(dimension);
        // Each vector is stored as its packed quantized bytes, then three corrective floats (lower
        // interval, upper interval, additional correction) and the quantized component sum.
        this.byteSize = docPackedLength + (sizeof(float) * 3) + sizeof(int);
        this.byteBuffer = ByteBuffer.Allocate(docPackedLength);
        this.vectorValue = new short[dimension];
        this.byteValue = byteBuffer.Array;
        this.unpackedByteVectorValue = new byte[dimension];
    }

    public override int Dimension()
    {
        return dimension;
    }

    public override int Size()
    {
        return size;
    }

    public override short[] VectorValue(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return vectorValue;
        }

        // read quantized byte vector, correctiveValues and quantizedComponentSum
        slice.Seek((long)targetOrd * byteSize);
        slice.ReadBytes(byteBuffer.Array, byteBuffer.ArrayOffset, byteValue.Length);
        slice.ReadFloats(correctiveValues, 0, 3);
        quantizedComponentSum = slice.ReadInt();

        DeQuantize(UnpackStoredBytes(), vectorValue, encoding.GetBits(), correctiveValues[0], correctiveValues[1], centroid);

        lastOrd = targetOrd;
        return vectorValue;
    }

    /// <summary>
    /// Expands the quantized bytes in {@link #byteValue} to one byte per dimension. Encodings that
    /// already store one byte per dimension return {@link #byteValue} itself.
    /// </summary>
    private byte[] UnpackStoredBytes()
    {
        switch (encoding)
        {
            case PACKED_NIBBLE:
                OffHeapScalarQuantizedVectorValues.UnpackNibbles(byteValue, unpackedByteVectorValue);
                break;
            case SINGLE_BIT_QUERY_NIBBLE:
                OptimizedScalarQuantizer.UnpackBinary(byteValue, unpackedByteVectorValue);
                break;
            case DIBIT_QUERY_NIBBLE:
                OptimizedScalarQuantizer.UntransposeDibit(byteValue, unpackedByteVectorValue);
                break;
                // one byte per dimension, so the stored bytes are already unpacked
            case UNSIGNED_BYTE:
            case SEVEN_BIT:
                {
                    return byteValue;
                }
        }

        return unpackedByteVectorValue;
    }

    public virtual OptimizedScalarQuantizer.QuantizationResult GetCorrectiveTerms(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return new OptimizedScalarQuantizer.QuantizationResult(correctiveValues[0], correctiveValues[1], correctiveValues[2], quantizedComponentSum);
        }

        slice.Seek(((long)targetOrd * byteSize) + byteValue.Length);
        slice.ReadFloats(correctiveValues, 0, 3);
        quantizedComponentSum = slice.ReadInt();
        return new OptimizedScalarQuantizer.QuantizationResult(correctiveValues[0], correctiveValues[1], correctiveValues[2], quantizedComponentSum);
    }

    public override int GetVectorByteLength()
    {
        // Length of the packed quantized vector payload, excluding the corrective terms stored after
        // it. This differs from the logical dimension for packed encodings such as PACKED_NIBBLE.
        return byteValue.Length;
    }

    public virtual IndexInput GetSlice()
    {
        return slice;
    }

    internal static OffHeapScalarQuantizedFloat16VectorValues Load(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, float[] centroid, long quantizedVectorDataOffset, long quantizedVectorDataLength, IndexInput vectorData)
    {
        if (configuration.IsEmpty())
        {
            return new OffHeapScalarQuantizedFloat16VectorValues.EmptyOffHeapVectorValues(dimension, similarityFunction, vectorsScorer);
        }

        if (!(centroid != null))
            throw new InvalidOperationException("centroid!=null");
        IndexInput bytesSlice = vectorData.Slice("scalar-quantized-float16-vector-data", quantizedVectorDataOffset, quantizedVectorDataLength);
        if (configuration.IsDense())
        {
            return new OffHeapScalarQuantizedFloat16VectorValues.DenseOffHeapVectorValues(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, bytesSlice);
        }
        else
        {
            return new OffHeapScalarQuantizedFloat16VectorValues.SparseOffHeapVectorValues(configuration, dimension, size, centroid, encoding, vectorData, similarityFunction, vectorsScorer, bytesSlice);
        }
    }

    /// <summary>
    /// Dense off-heap scalar quantized vector values
    /// </summary>
    private class DenseOffHeapVectorValues : OffHeapScalarQuantizedFloat16VectorValues
    {
        internal DenseOffHeapVectorValues(int dimension, int size, float[] centroid, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, slice)
        {
        }

        public override OffHeapScalarQuantizedFloat16VectorValues.DenseOffHeapVectorValues Copy()
        {
            return new OffHeapScalarQuantizedFloat16VectorValues.DenseOffHeapVectorValues(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, slice.Clone());
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return acceptDocs;
        }

        public override VectorScorer Scorer(short[] target)
        {
            OffHeapScalarQuantizedFloat16VectorValues.DenseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer scorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer(RandomVectorScorer scorer, DocIndexIterator iterator) : VectorScorer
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
    private class SparseOffHeapVectorValues : OffHeapScalarQuantizedFloat16VectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        private readonly IndexedDISI disi;
        // dataIn was used to init a new IndexedDISI for #randomAccess()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;

        internal SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, float[] centroid, ScalarEncoding encoding, IndexInput dataIn, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, slice)
        {
            this.configuration = configuration;
            this.dataIn = dataIn;
            this.ordToDoc = configuration.GetDirectMonotonicReader(dataIn);
            this.disi = configuration.GetIndexedDISI(dataIn);
        }

        public override OffHeapScalarQuantizedFloat16VectorValues.SparseOffHeapVectorValues Copy()
        {
            return new OffHeapScalarQuantizedFloat16VectorValues.SparseOffHeapVectorValues(configuration, dimension, size, centroid, encoding, dataIn, similarityFunction, vectorsScorer, slice.Clone());
        }

        public override int OrdToDoc(int ord)
        {
            return (int)ordToDoc.Get(ord);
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
                return acceptDocs.Get(pclass.OrdToDoc(index));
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

        public override VectorScorer Scorer(short[] target)
        {
            OffHeapScalarQuantizedFloat16VectorValues.SparseOffHeapVectorValues copy = Copy();
            DocIndexIterator iterator = copy.GetEnumerator();
            RandomVectorScorer scorer = vectorsScorer.GetRandomVectorScorer(similarityFunction, copy, target);
            return new AnonymousVectorScorer1(scorer, iterator);
        }

        private sealed class AnonymousVectorScorer1(RandomVectorScorer scorer, DocIndexIterator iterator) : VectorScorer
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

    /// <summary>
    /// Empty vector values
    /// </summary>
    private class EmptyOffHeapVectorValues : OffHeapScalarQuantizedFloat16VectorValues
    {
        internal EmptyOffHeapVectorValues(int dimension, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer) : base(dimension, 0, null, ScalarEncoding.UNSIGNED_BYTE, similarityFunction, vectorsScorer, null)
        {
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override OffHeapScalarQuantizedFloat16VectorValues.DenseOffHeapVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return null;
        }

        public override VectorScorer Scorer(short[] target)
        {
            return null;
        }
    }
}
