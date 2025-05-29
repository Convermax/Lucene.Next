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
public abstract class Lucene99MemorySegmentByteVectorScorerSupplier : RandomVectorScorerSupplier
{
    internal readonly int vectorByteSize;
    internal readonly int maxOrd;
    internal readonly MemorySegmentAccessInput input;
    // to support ordToDoc/getAcceptOrds
    internal readonly KnnVectorValues values;
    internal byte[] scratch1, scratch2;
    /// <summary>
    /// Return an optional whose value, if present, is the scorer supplier. Otherwise, an empty
    /// optional is returned.
    /// </summary>
    internal static Optional<RandomVectorScorerSupplier> Create(VectorSimilarityFunction type, IndexInput input, KnnVectorValues values)
    {
        if (!(values is ByteVectorValues))
            Trace.Fail("valuesisByteVectorValues");
        input = FilterIndexInput.UnwrapOnlyTest(input);
        if (!(input is MemorySegmentAccessInput msInput))
        {
            return Optional<RandomVectorScorerSupplier>.Empty();
        }

        CheckInvariants(values.Size(), values.GetVectorByteLength(), input);
        return type switch
        {
            VectorSimilarityFunction.COSINE => Optional<RandomVectorScorerSupplier>.Of(new CosineSupplier(msInput, values)),
            VectorSimilarityFunction.DOT_PRODUCT => Optional<RandomVectorScorerSupplier>.Of(new DotProductSupplier(msInput, values)),
            VectorSimilarityFunction.EUCLIDEAN => Optional<RandomVectorScorerSupplier>.Of(new EuclideanSupplier(msInput, values)),
            VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT => Optional<RandomVectorScorerSupplier>.Of(new MaxInnerProductSupplier(msInput, values))};
    }

    internal Lucene99MemorySegmentByteVectorScorerSupplier(MemorySegmentAccessInput input, KnnVectorValues values)
    {
        this.input = input;
        this.values = values;
        this.vectorByteSize = values.GetVectorByteLength();
        this.maxOrd = values.Size();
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
        if (ord < 0 || ord >= maxOrd)
        {
            throw new ArgumentException("illegal ordinal: " + ord);
        }
    }

    internal MemorySegment GetFirstSegment(int ord)
    {
        long byteOffset = (long)(ord) * vectorByteSize;
        MemorySegment seg = input.SegmentSliceOrNull(byteOffset, vectorByteSize);
        if (seg == null)
        {
            if (scratch1 == null)
            {
                scratch1 = new byte[vectorByteSize];
            }

            input.ReadBytes(byteOffset, scratch1, 0, vectorByteSize);
            seg = MemorySegment.OfArray(scratch1);
        }

        return seg;
    }

    internal MemorySegment GetSecondSegment(int ord)
    {
        long byteOffset = (long)(ord) * vectorByteSize;
        MemorySegment seg = input.SegmentSliceOrNull(byteOffset, vectorByteSize);
        if (seg == null)
        {
            if (scratch2 == null)
            {
                scratch2 = new byte[vectorByteSize];
            }

            input.ReadBytes(byteOffset, scratch2, 0, vectorByteSize);
            seg = MemorySegment.OfArray(scratch2);
        }

        return seg;
    }

    internal sealed class CosineSupplier : Lucene99MemorySegmentByteVectorScorerSupplier
    {
        internal CosineSupplier(MemorySegmentAccessInput input, KnnVectorValues values) : base(input, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractUpdateableRandomVectorScorer(values, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            private int queryOrd = 0;
            public override float Score(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                float raw;
                if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
                {
                    raw = NativeVectorUtilSupport.Cosine(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }
                else
                {
                    raw = PanamaVectorUtilSupport.Cosine(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }

                return (1 + raw) / 2;
            }

            public override void SetScoringOrdinal(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                queryOrd = node;
            }

            private readonly Lucene.Index.KnnVectorValues values;
            private readonly CosineSupplier pclass;
            public AnonymousAbstractUpdateableRandomVectorScorer(Lucene.Index.KnnVectorValues values, CosineSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override CosineSupplier Copy()
        {
            return new CosineSupplier(input.Clone(), values);
        }
    }

    internal sealed class DotProductSupplier : Lucene99MemorySegmentByteVectorScorerSupplier
    {
        internal DotProductSupplier(MemorySegmentAccessInput input, KnnVectorValues values) : base(input, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractUpdateableRandomVectorScorer1(values, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer1 : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            private int queryOrd = 0;
            public override float Score(int node)
            {
                this.pclass.CheckOrdinal(node);
                // divide by 2 * 2^14 (maximum absolute value of product of 2 signed bytes) * len
                float raw;
                if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
                {
                    raw = NativeVectorUtilSupport.DotProduct(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }
                else
                {
                    raw = PanamaVectorUtilSupport.DotProduct(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }

                return 0.5F + raw / (float)((this.pclass.pclass.values.Dimension() * (1 << 15)));
            }

            public override void SetScoringOrdinal(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                queryOrd = node;
            }

            private readonly Lucene.Index.KnnVectorValues values;
            private readonly DotProductSupplier pclass;
            public AnonymousAbstractUpdateableRandomVectorScorer1(Lucene.Index.KnnVectorValues values, DotProductSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override DotProductSupplier Copy()
        {
            return new DotProductSupplier(input.Clone(), values);
        }
    }

    internal sealed class EuclideanSupplier : Lucene99MemorySegmentByteVectorScorerSupplier
    {
        internal EuclideanSupplier(MemorySegmentAccessInput input, KnnVectorValues values) : base(input, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractUpdateableRandomVectorScorer2(values, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer2 : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            private int queryOrd = 0;
            public override float Score(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                float raw;
                if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
                {
                    raw = NativeVectorUtilSupport.SquareDistance(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }
                else
                {
                    raw = PanamaVectorUtilSupport.SquareDistance(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }

                return 1 / (1F + raw);
            }

            public override void SetScoringOrdinal(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                queryOrd = node;
            }

            private readonly Lucene.Index.KnnVectorValues values;
            private readonly EuclideanSupplier pclass;
            public AnonymousAbstractUpdateableRandomVectorScorer2(Lucene.Index.KnnVectorValues values, EuclideanSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override EuclideanSupplier Copy()
        {
            return new EuclideanSupplier(input.Clone(), values);
        }
    }

    internal sealed class MaxInnerProductSupplier : Lucene99MemorySegmentByteVectorScorerSupplier
    {
        internal MaxInnerProductSupplier(MemorySegmentAccessInput input, KnnVectorValues values) : base(input, values)
        {
        }

        public override UpdateableRandomVectorScorer Scorer()
        {
            return new AnonymousAbstractUpdateableRandomVectorScorer3(values, this);
        }

        private sealed class AnonymousAbstractUpdateableRandomVectorScorer3 : UpdateableRandomVectorScorer.AbstractUpdateableRandomVectorScorer
        {
            private int queryOrd = 0;
            public override float Score(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                float raw;
                if (Constants.NATIVE_DOT_PRODUCT_ENABLED)
                {
                    raw = NativeVectorUtilSupport.DotProduct(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }
                else
                {
                    raw = PanamaVectorUtilSupport.DotProduct(this.pclass.pclass.GetFirstSegment(queryOrd), this.pclass.pclass.GetSecondSegment(node));
                }

                if (raw < 0)
                {
                    return 1 / (1 + -1 * raw);
                }

                return raw + 1;
            }

            public override void SetScoringOrdinal(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                queryOrd = node;
            }

            private readonly Lucene.Index.KnnVectorValues values;
            private readonly MaxInnerProductSupplier pclass;
            public AnonymousAbstractUpdateableRandomVectorScorer3(Lucene.Index.KnnVectorValues values, MaxInnerProductSupplier pclass) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
            }
        }

        public override MaxInnerProductSupplier Copy()
        {
            return new MaxInnerProductSupplier(input.Clone(), values);
        }

    }

    public abstract Lucene.Util.Hnsw.UpdateableRandomVectorScorer Scorer();
    public abstract Lucene.Util.Hnsw.RandomVectorScorerSupplier Copy();
}
