using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Internal.Vectorization;
public abstract class Lucene99MemorySegmentByteVectorScorerSupplier : RandomVectorScorerSupplier
{
    internal readonly int vectorByteSize;
    internal readonly int maxOrd;
    internal readonly MemorySegmentAccessInput input;
    // to support ordToDoc/getAcceptOrds
    internal readonly RandomAccessVectorValues values;
    internal byte[] scratch1, scratch2;
    /// <summary>
    /// Return an optional whose value, if present, is the scorer supplier. Otherwise, an empty
    /// optional is returned.
    /// </summary>
    internal static Optional<RandomVectorScorerSupplier> Create(VectorSimilarityFunction type, IndexInput input, RandomAccessVectorValues values)
    {
        input = FilterIndexInput.UnwrapOnlyTest(input);
        if (!(input is MemorySegmentAccessInput msInput))
        {
            return Optional.Empty();
        }

        CheckInvariants(values.Count, values.GetVectorByteLength(), input);
        return type switch
        {
            COSINE => Optional.Of(new CosineSupplier(msInput, values)),
            DOT_PRODUCT => Optional.Of(new DotProductSupplier(msInput, values)),
            EUCLIDEAN => Optional.Of(new EuclideanSupplier(msInput, values)),
            MAXIMUM_INNER_PRODUCT => Optional.Of(new MaxInnerProductSupplier(msInput, values))};
    }

    internal Lucene99MemorySegmentByteVectorScorerSupplier(MemorySegmentAccessInput input, RandomAccessVectorValues values)
    {
        this.input = input;
        this.values = values;
        this.vectorByteSize = values.GetVectorByteLength();
        this.maxOrd = values.Count();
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
        internal CosineSupplier(MemorySegmentAccessInput input, RandomAccessVectorValues values) : base(input, values)
        {
        }

        public override RandomVectorScorer Scorer(int ord)
        {
            CheckOrdinal(ord);
            return new AnonymousAbstractRandomVectorScorer(values, this, ord);
        }

        private sealed class AnonymousAbstractRandomVectorScorer : RandomVectorScorer.AbstractRandomVectorScorer
        {
            public override float Score(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                float raw = PanamaVectorUtilSupport.Cosine(GetFirstSegment(ord), this.pclass.pclass.GetSecondSegment(node));
                return (1 + raw) / 2;
            }

            private readonly Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values;
            private readonly CosineSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer(Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values, CosineSupplier pclass, int ord) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
                this.ord = ord;
            }
        }

        public override CosineSupplier Copy()
        {
            return new CosineSupplier(input.Clone(), values);
        }
    }

    internal sealed class DotProductSupplier : Lucene99MemorySegmentByteVectorScorerSupplier
    {
        internal DotProductSupplier(MemorySegmentAccessInput input, RandomAccessVectorValues values) : base(input, values)
        {
        }

        public override RandomVectorScorer Scorer(int ord)
        {
            CheckOrdinal(ord);
            return new AnonymousAbstractRandomVectorScorer1(values, this, ord);
        }

        private sealed class AnonymousAbstractRandomVectorScorer1 : RandomVectorScorer.AbstractRandomVectorScorer
        {
            public override float Score(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                // divide by 2 * 2^14 (maximum absolute value of product of 2 signed bytes) * len
                float raw = PanamaVectorUtilSupport.DotProduct(GetFirstSegment(ord), this.pclass.pclass.GetSecondSegment(node));
                return 0.5F + raw / (float)((this.pclass.pclass.values.Dimension() * (1 << 15)));
            }

            private readonly Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values;
            private readonly DotProductSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer1(Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values, DotProductSupplier pclass, int ord) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
                this.ord = ord;
            }
        }

        public override DotProductSupplier Copy()
        {
            return new DotProductSupplier(input.Clone(), values);
        }
    }

    internal sealed class EuclideanSupplier : Lucene99MemorySegmentByteVectorScorerSupplier
    {
        internal EuclideanSupplier(MemorySegmentAccessInput input, RandomAccessVectorValues values) : base(input, values)
        {
        }

        public override RandomVectorScorer Scorer(int ord)
        {
            CheckOrdinal(ord);
            return new AnonymousAbstractRandomVectorScorer2(values, this, ord);
        }

        private sealed class AnonymousAbstractRandomVectorScorer2 : RandomVectorScorer.AbstractRandomVectorScorer
        {
            public override float Score(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                float raw = PanamaVectorUtilSupport.SquareDistance(GetFirstSegment(ord), this.pclass.pclass.GetSecondSegment(node));
                return 1 / (1F + raw);
            }

            private readonly Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values;
            private readonly EuclideanSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer2(Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values, EuclideanSupplier pclass, int ord) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
                this.ord = ord;
            }
        }

        public override EuclideanSupplier Copy()
        {
            return new EuclideanSupplier(input.Clone(), values);
        }
    }

    internal sealed class MaxInnerProductSupplier : Lucene99MemorySegmentByteVectorScorerSupplier
    {
        internal MaxInnerProductSupplier(MemorySegmentAccessInput input, RandomAccessVectorValues values) : base(input, values)
        {
        }

        public override RandomVectorScorer Scorer(int ord)
        {
            CheckOrdinal(ord);
            return new AnonymousAbstractRandomVectorScorer3(values, this, ord);
        }

        private sealed class AnonymousAbstractRandomVectorScorer3 : RandomVectorScorer.AbstractRandomVectorScorer
        {
            public override float Score(int node)
            {
                this.pclass.pclass.CheckOrdinal(node);
                float raw = PanamaVectorUtilSupport.DotProduct(GetFirstSegment(ord), this.pclass.pclass.GetSecondSegment(node));
                if (raw < 0)
                {
                    return 1 / (1 + -1 * raw);
                }

                return raw + 1;
            }

            private readonly Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values;
            private readonly MaxInnerProductSupplier pclass;
            private readonly int ord;
            public AnonymousAbstractRandomVectorScorer3(Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues values, MaxInnerProductSupplier pclass, int ord) : base(values)
            {
                this.values = values;
                this.pclass = pclass;
                this.ord = ord;
            }
        }

        public override MaxInnerProductSupplier Copy()
        {
            return new MaxInnerProductSupplier(input.Clone(), values);
        }

        private readonly Lucene99MemorySegmentByteVectorScorerSupplier pclass;
    }

    public abstract Org.Apache.Lucene.Util.Hnsw.RandomVectorScorer Scorer(int ord);
    public abstract Org.Apache.Lucene.Util.Hnsw.RandomVectorScorerSupplier Copy();
}
