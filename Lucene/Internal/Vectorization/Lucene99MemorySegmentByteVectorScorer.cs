using Lucene.Index;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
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

namespace Lucene.Internal.Vectorization;

internal abstract class Lucene99MemorySegmentByteVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
{
    internal readonly int vectorByteSize;
    internal readonly MemorySegmentAccessInput input;
    internal readonly byte[] query;
    internal byte[] scratch;
    /// <summary>
    /// Return an optional whose value, if present, is the scorer. Otherwise, an empty optional is
    /// returned.
    /// </summary>
    public static Optional<Lucene99MemorySegmentByteVectorScorer> Create(VectorSimilarityFunction type, IndexInput input, KnnVectorValues values, byte[] queryVector)
    {
        if (!(values is ByteVectorValues))
            throw new InvalidOperationException("valuesisByteVectorValues");
        input = FilterIndexInput.UnwrapOnlyTest(input);
        if (!(input is MemorySegmentAccessInput msInput))
        {
            return Optional<Lucene99MemorySegmentByteVectorScorer>.Empty();
        }

        CheckInvariants(values.Size(), values.GetVectorByteLength(), input);
        return type switch
        {
            VectorSimilarityFunction.COSINE => Optional<Lucene99MemorySegmentByteVectorScorer>.Of(new CosineScorer(msInput, values, queryVector)),
            VectorSimilarityFunction.DOT_PRODUCT => Optional<Lucene99MemorySegmentByteVectorScorer>.Of(new DotProductScorer(msInput, values, queryVector)),
            VectorSimilarityFunction.EUCLIDEAN => Optional<Lucene99MemorySegmentByteVectorScorer>.Of(new EuclideanScorer(msInput, values, queryVector)),
            VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT => Optional<Lucene99MemorySegmentByteVectorScorer>.Of(new MaxInnerProductScorer(msInput, values, queryVector))
        };
    }

    internal Lucene99MemorySegmentByteVectorScorer(MemorySegmentAccessInput input, KnnVectorValues values, byte[] queryVector) : base(values)
    {
        this.input = input;
        this.vectorByteSize = values.GetVectorByteLength();
        this.query = queryVector;
    }

    internal MemorySegment GetSegment(int ord)
    {
        CheckOrdinal(ord);
        long byteOffset = (long)(ord) * vectorByteSize;
        MemorySegment seg = input.SegmentSliceOrNull(byteOffset, vectorByteSize);
        if (seg == null)
        {
            if (scratch == null)
            {
                scratch = new byte[vectorByteSize];
            }

            input.ReadBytes(byteOffset, scratch, 0, vectorByteSize);
            seg = MemorySegment.OfArray(scratch);
        }

        return seg;
    }

    internal static void CheckInvariants(int maxOrd, int vectorByteLength, IndexInput input)
    {
        if (input.Length() < (long)(vectorByteLength) * maxOrd)
        {
            throw new ArgumentException("input length is less than expected vector data");
        }
    }

    internal void CheckOrdinal(int ord)
    {
        if (ord < 0 || ord >= MaxOrd())
        {
            throw new ArgumentException("illegal ordinal: " + ord);
        }
    }

    internal sealed class CosineScorer : Lucene99MemorySegmentByteVectorScorer
    {
        internal CosineScorer(MemorySegmentAccessInput input, KnnVectorValues values, byte[] query) : base(input, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            float raw;
            if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
            {
                raw = NativeVectorUtilSupport.Cosine(query, GetSegment(node));
            }
            else
            {
                raw = PanamaVectorUtilSupport.Cosine(query, GetSegment(node));
            }

            return (1 + raw) / 2;
        }
    }

    internal sealed class DotProductScorer : Lucene99MemorySegmentByteVectorScorer
    {
        internal DotProductScorer(MemorySegmentAccessInput input, KnnVectorValues values, byte[] query) : base(input, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            // divide by 2 * 2^14 (maximum absolute value of product of 2 signed bytes) * len
            float raw;
            if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
            {
                raw = NativeVectorUtilSupport.DotProduct(query, GetSegment(node));
            }
            else
            {
                raw = PanamaVectorUtilSupport.DotProduct(query, GetSegment(node));
            }

            return 0.5F + raw / (float)((query.Length * (1 << 15)));
        }
    }

    internal sealed class EuclideanScorer : Lucene99MemorySegmentByteVectorScorer
    {
        internal EuclideanScorer(MemorySegmentAccessInput input, KnnVectorValues values, byte[] query) : base(input, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            float raw;
            if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
            {
                raw = NativeVectorUtilSupport.SquareDistance(query, GetSegment(node));
            }
            else
            {
                raw = PanamaVectorUtilSupport.SquareDistance(query, GetSegment(node));
            }

            return 1 / (1F + raw);
        }
    }

    internal sealed class MaxInnerProductScorer : Lucene99MemorySegmentByteVectorScorer
    {
        internal MaxInnerProductScorer(MemorySegmentAccessInput input, KnnVectorValues values, byte[] query) : base(input, values, query)
        {
        }

        public override float Score(int node)
        {
            CheckOrdinal(node);
            float raw;
            if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
            {
                raw = NativeVectorUtilSupport.DotProduct(query, GetSegment(node));
            }
            else
            {
                raw = PanamaVectorUtilSupport.DotProduct(query, GetSegment(node));
            }

            if (raw < 0)
            {
                return 1 / (1 + -1 * raw);
            }

            return raw + 1;
        }
    }
}
