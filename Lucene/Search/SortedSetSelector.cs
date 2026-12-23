using Lucene.Index;
using Lucene.Util;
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

namespace Lucene.Search;
public class SortedSetSelector
{
    /// <summary>
    /// Type of selection to perform.
    /// 
    /// <p>Limitations:
    /// 
    /// <ul>
    ///   <li>Fields containing {@link Integer#MAX_VALUE} or more unique values are unsupported.
    ///   <li>Selectors other than ({@link Type#MIN}) require optional codec support. However several
    ///       codecs provided by Lucene, including the current default codec, support this.
    /// </ul>
    /// </summary>
    public enum Type
    {
        /// <summary>
        /// Selects the minimum value in the set
        /// </summary>
        MIN,
        /// <summary>
        /// Selects the maximum value in the set
        /// </summary>
        MAX,
        /// <summary>
        /// Selects the middle value in the set.
        /// 
        /// <p>If the set has an even number of values, the lower of the middle two is chosen.
        /// </summary>
        MIDDLE_MIN,
        /// <summary>
        /// Selects the middle value in the set.
        /// 
        /// <p>If the set has an even number of values, the higher of the middle two is chosen
        /// </summary>
        MIDDLE_MAX
    }

    /// <summary>
    /// Wraps a multi-valued SortedSetDocValues as a single-valued view, using the specified selector
    /// </summary>
    public static SortedDocValues Wrap(SortedSetDocValues sortedSet, Type selector)
    {
        if (sortedSet.GetValueCount() >= int.MaxValue)
        {
            throw new NotSupportedException("fields containing more than " + (int.MaxValue - 1) + " unique terms are unsupported");
        }

        SortedDocValues singleton = DocValues.UnwrapSingleton(sortedSet);
        if (singleton != null)
        {
            // it's actually single-valued in practice, but indexed as multi-valued,
            // so just sort on the underlying single-valued dv directly.
            // regardless of selector type, this optimization is safe!
            return singleton;
        }
        else
        {
            switch (selector)
            {
                case Type.MIN:
                    return new MinValue(sortedSet);
                case Type.MAX:
                    return new MaxValue(sortedSet);
                case Type.MIDDLE_MIN:
                    return new MiddleMinValue(sortedSet);
                case Type.MIDDLE_MAX:
                    return new MiddleMaxValue(sortedSet);
                default:
                    throw new InvalidOperationException();
                    break;
            }
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues and returns the first ordinal (min)
    /// </summary>
    internal class MinValue : SortedDocValues
    {
        internal readonly SortedSetDocValues @in;
        private int ord;
        internal MinValue(SortedSetDocValues @in)
        {
            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int NextDoc()
        {
            @in.NextDoc();
            SetOrd();
            return DocID();
        }

        public override int Advance(int target)
        {
            @in.Advance(target);
            SetOrd();
            return DocID();
        }

        public override bool AdvanceExact(int target)
        {
            if (@in.AdvanceExact(target))
            {
                SetOrd();
                return true;
            }

            return false;
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            @in.IntoBitSet(upTo, bitSet, offset);
            SetOrd();
        }

        public override int DocIDRunEnd()
        {
            return @in.DocIDRunEnd();
        }

        public override int OrdValue()
        {
            return ord;
        }

        public override BytesRef LookupOrd(int ord)
        {
            return @in.LookupOrd(ord);
        }

        public override int GetValueCount()
        {
            return (int)(@in.GetValueCount());
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)(@in.LookupTerm(key));
        }

        private void SetOrd()
        {
            if (DocID() != NO_MORE_DOCS)
            {
                ord = (int)(@in.NextOrd());
            }
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues and returns the last ordinal (max)
    /// </summary>
    internal class MaxValue : SortedDocValues
    {
        internal readonly SortedSetDocValues @in;
        private int ord;
        internal MaxValue(SortedSetDocValues @in)
        {
            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int NextDoc()
        {
            @in.NextDoc();
            SetOrd();
            return DocID();
        }

        public override int Advance(int target)
        {
            @in.Advance(target);
            SetOrd();
            return DocID();
        }

        public override bool AdvanceExact(int target)
        {
            if (@in.AdvanceExact(target))
            {
                SetOrd();
                return true;
            }

            return false;
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            @in.IntoBitSet(upTo, bitSet, offset);
            SetOrd();
        }

        public override int DocIDRunEnd()
        {
            return @in.DocIDRunEnd();
        }

        public override int OrdValue()
        {
            return ord;
        }

        public override BytesRef LookupOrd(int ord)
        {
            return @in.LookupOrd(ord);
        }

        public override int GetValueCount()
        {
            return (int)(@in.GetValueCount());
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)(@in.LookupTerm(key));
        }

        private void SetOrd()
        {
            if (DocID() != NO_MORE_DOCS)
            {
                int docValueCount = @in.DocValueCount();
                for (int i = 0; i < docValueCount - 1; i++)
                {
                    @in.NextOrd();
                }

                ord = (int)(@in.NextOrd());
            }
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues and returns the middle ordinal (or min of the two)
    /// </summary>
    internal class MiddleMinValue : SortedDocValues
    {
        internal readonly SortedSetDocValues @in;
        private int ord;
        internal MiddleMinValue(SortedSetDocValues @in)
        {
            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int NextDoc()
        {
            @in.NextDoc();
            SetOrd();
            return DocID();
        }

        public override int Advance(int target)
        {
            @in.Advance(target);
            SetOrd();
            return DocID();
        }

        public override bool AdvanceExact(int target)
        {
            if (@in.AdvanceExact(target))
            {
                SetOrd();
                return true;
            }

            return false;
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            @in.IntoBitSet(upTo, bitSet, offset);
            SetOrd();
        }

        public override int DocIDRunEnd()
        {
            return @in.DocIDRunEnd();
        }

        public override int OrdValue()
        {
            return ord;
        }

        public override BytesRef LookupOrd(int ord)
        {
            return @in.LookupOrd(ord);
        }

        public override int GetValueCount()
        {
            return (int)(@in.GetValueCount());
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)(@in.LookupTerm(key));
        }

        private void SetOrd()
        {
            if (DocID() != NO_MORE_DOCS)
            {
                int docValueCount = @in.DocValueCount();
                int targetIdx = (docValueCount - 1) >>> 1;
                for (int i = 0; i < targetIdx; i++)
                {
                    @in.NextOrd();
                }

                ord = (int)(@in.NextOrd());
            }
        }
    }

    /// <summary>
    /// Wraps a SortedSetDocValues and returns the middle ordinal (or max of the two)
    /// </summary>
    internal class MiddleMaxValue : SortedDocValues
    {
        internal readonly SortedSetDocValues @in;
        private int ord;
        internal MiddleMaxValue(SortedSetDocValues @in)
        {
            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int NextDoc()
        {
            @in.NextDoc();
            SetOrd();
            return DocID();
        }

        public override int Advance(int target)
        {
            @in.Advance(target);
            SetOrd();
            return DocID();
        }

        public override bool AdvanceExact(int target)
        {
            if (@in.AdvanceExact(target))
            {
                SetOrd();
                return true;
            }

            return false;
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            @in.IntoBitSet(upTo, bitSet, offset);
            SetOrd();
        }

        public override int DocIDRunEnd()
        {
            return @in.DocIDRunEnd();
        }

        public override int OrdValue()
        {
            return ord;
        }

        public override BytesRef LookupOrd(int ord)
        {
            return @in.LookupOrd(ord);
        }

        public override int GetValueCount()
        {
            return (int)(@in.GetValueCount());
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)(@in.LookupTerm(key));
        }

        private void SetOrd()
        {
            if (DocID() != NO_MORE_DOCS)
            {
                int docValueCount = @in.DocValueCount();
                int targetIdx = docValueCount >>> 1;
                for (int i = 0; i < targetIdx; i++)
                {
                    @in.NextOrd();
                }

                ord = (int)(@in.NextOrd());
            }
        }
    }
}