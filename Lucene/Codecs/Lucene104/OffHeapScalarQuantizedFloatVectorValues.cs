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
using static Lucene.Util.Quantization.OptimizedScalarQuantizer;
using static Lucene.Util.Quantization.QuantizedByteVectorValues;
using static Lucene.Util.Quantization.QuantizedByteVectorValues.ScalarEncoding;

namespace Lucene.Codecs.Lucene104;

/// <summary>
/// <para>
/// Reads quantized vector values from the index input and returns float vector values after
/// dequantizing them.
/// </para>
/// <para>
/// This class provides functionality to read quantized vectors which are stored in the index, and
/// then dequantize them back to float vectors with some precision loss. The implementation is based
/// on <c>OffHeapScalarQuantizedVectorValues</c> with modifications to the <c>vectorValue()</c>
/// method to return float vectors after dequantizing the vectors.
/// </para>
/// <para>
/// Usage: This class is used for read-only indexes where full-precision float vectors have been
/// dropped from the index to save storage space. Full-precision vectors can be removed from an index
/// using a method as implemented in <c>TestLucene104ScalarQuantizedVectorsFormat.simulateEmptyRawVectors()</c>.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal abstract class OffHeapScalarQuantizedFloatVectorValues : FloatVectorValues, HasIndexSlice
{
    internal readonly int dimension;
    internal readonly int size;
    internal readonly VectorSimilarityFunction similarityFunction;
    internal readonly FlatVectorsScorer vectorsScorer;
    internal readonly IndexInput slice;
    internal readonly float[] vectorValue;
    internal readonly byte[] byteValue;
    internal readonly byte[] unpackedByteVectorValue;
    internal readonly int byteSize;
    private int lastOrd = -1;
    internal readonly float[] correctiveValues;
    internal int quantizedComponentSum;
    internal readonly ScalarEncoding encoding;
    internal readonly float[] centroid;
    internal OffHeapScalarQuantizedFloatVectorValues(int dimension, int size, float[] centroid, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice)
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
        this.byteSize = docPackedLength + (sizeof(float) * 3) + sizeof(int);
        this.vectorValue = new float[dimension];
        this.byteValue = new byte[docPackedLength];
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

    public override float[] VectorValue(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return vectorValue;
        }

        // read quantized byte vector, correctiveValues and quantizedComponentSum
        slice.Seek((long)targetOrd * byteSize);
        slice.ReadBytes(byteValue, 0, byteValue.Length);
        slice.ReadFloats(correctiveValues, 0, 3);
        quantizedComponentSum = slice.ReadInt();
        // unpack bytes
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
            case UNSIGNED_BYTE:
            case SEVEN_BIT:
                {
                    DeQuantize(byteValue, vectorValue, encoding.GetBits(), correctiveValues[0], correctiveValues[1], centroid);
                    lastOrd = targetOrd;
                    return vectorValue;
                }
        }

        // dequantize
        DeQuantize(unpackedByteVectorValue, vectorValue, encoding.GetBits(), correctiveValues[0], correctiveValues[1], centroid);
        lastOrd = targetOrd;
        return vectorValue;
    }

    public virtual OptimizedScalarQuantizer.QuantizationResult GetCorrectiveTerms(int targetOrd)
    {
        if (lastOrd == targetOrd)
        {
            return new OptimizedScalarQuantizer.QuantizationResult(correctiveValues[0], correctiveValues[1], correctiveValues[2], quantizedComponentSum);
        }

        slice.Seek(((long)targetOrd * byteSize) + byteValue.Length);
        // Ahead of Java: #17076, don't overwrite the cached corrective terms: they belong to lastOrd, not targetOrd
        float lowerInterval = FloatUtils.IntBitsToFloat(slice.ReadInt());
        float upperInterval = FloatUtils.IntBitsToFloat(slice.ReadInt());
        float additionalCorrection = FloatUtils.IntBitsToFloat(slice.ReadInt());
        return new OptimizedScalarQuantizer.QuantizationResult(lowerInterval, upperInterval, additionalCorrection, slice.ReadInt());
    }

    public override int GetVectorByteLength()
    {
        return dimension;
    }

    public virtual IndexInput GetSlice()
    {
        return slice;
    }

    internal static OffHeapScalarQuantizedFloatVectorValues Load(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, float[] centroid, long quantizedVectorDataOffset, long quantizedVectorDataLength, IndexInput vectorData)
    {
        if (configuration.IsEmpty())
        {
            return new OffHeapScalarQuantizedFloatVectorValues.EmptyOffHeapVectorValues(dimension, similarityFunction, vectorsScorer);
        }

        if (Asserts.Enabled && !(centroid != null))
            throw new InvalidOperationException("centroid!=null");
        IndexInput bytesSlice = vectorData.Slice("scalar-quantized-float-vector-data", quantizedVectorDataOffset, quantizedVectorDataLength);
        if (configuration.IsDense())
        {
            return new OffHeapScalarQuantizedFloatVectorValues.DenseOffHeapVectorValues(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, bytesSlice);
        }
        else
        {
            return new OffHeapScalarQuantizedFloatVectorValues.SparseOffHeapVectorValues(configuration, dimension, size, centroid, encoding, vectorData, similarityFunction, vectorsScorer, bytesSlice);
        }
    }

    /// <summary>
    /// Dense off-heap scalar quantized vector values
    /// </summary>
    private class DenseOffHeapVectorValues : OffHeapScalarQuantizedFloatVectorValues
    {
        internal DenseOffHeapVectorValues(int dimension, int size, float[] centroid, ScalarEncoding encoding, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, slice)
        {
        }

        public override OffHeapScalarQuantizedFloatVectorValues.DenseOffHeapVectorValues Copy()
        {
            return new OffHeapScalarQuantizedFloatVectorValues.DenseOffHeapVectorValues(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, slice.Clone());
        }

        public override Bits GetAcceptOrds(Bits acceptDocs)
        {
            return acceptDocs;
        }

        public override VectorScorer Scorer(float[] target)
        {
            OffHeapScalarQuantizedFloatVectorValues.DenseOffHeapVectorValues copy = Copy();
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

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }
    }

    /// <summary>
    /// Sparse off-heap scalar quantized vector values
    /// </summary>
    private class SparseOffHeapVectorValues : OffHeapScalarQuantizedFloatVectorValues
    {
        private readonly DirectMonotonicReader ordToDoc;
        // used to create a new IndexedDISI for each #iterator()
        private readonly IndexInput dataIn;
        private readonly OrdToDocDISIReaderConfiguration configuration;
        internal SparseOffHeapVectorValues(OrdToDocDISIReaderConfiguration configuration, int dimension, int size, float[] centroid, ScalarEncoding encoding, IndexInput dataIn, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer, IndexInput slice) : base(dimension, size, centroid, encoding, similarityFunction, vectorsScorer, slice)
        {
            this.configuration = configuration;
            this.dataIn = dataIn;
            this.ordToDoc = configuration.GetDirectMonotonicReader(dataIn);
        }

        public override OffHeapScalarQuantizedFloatVectorValues.SparseOffHeapVectorValues Copy()
        {
            return new OffHeapScalarQuantizedFloatVectorValues.SparseOffHeapVectorValues(configuration, dimension, size, centroid, encoding, dataIn, similarityFunction, vectorsScorer, slice.Clone());
        }

        public override int OrdToDoc(int ord)
        {
            return (int)ordToDoc[ord];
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
            return IndexedDISI.AsDocIndexIterator(configuration.GetIndexedDISI(dataIn));
        }

        public override VectorScorer Scorer(float[] target)
        {
            OffHeapScalarQuantizedFloatVectorValues.SparseOffHeapVectorValues copy = Copy();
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
    }

    /// <summary>
    /// Empty vector values
    /// </summary>
    private class EmptyOffHeapVectorValues : OffHeapScalarQuantizedFloatVectorValues
    {
        internal EmptyOffHeapVectorValues(int dimension, VectorSimilarityFunction similarityFunction, FlatVectorsScorer vectorsScorer) : base(dimension, 0, null, ScalarEncoding.UNSIGNED_BYTE, similarityFunction, vectorsScorer, null)
        {
        }

        public override DocIndexIterator GetEnumerator()
        {
            return CreateDenseIterator();
        }

        public override OffHeapScalarQuantizedFloatVectorValues.DenseOffHeapVectorValues Copy()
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
    }
}
