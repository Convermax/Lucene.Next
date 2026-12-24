using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Selects a value from the document's set to use as the representative value
/// </summary>
public class SortedSetSelector
{
    /// <summary>
    /// <para>
    /// Type of selection to perform.
    /// </para>
    /// <para>
    /// Limitations:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Fields containing <c>int.MAX_VALUE</c> or more unique values are unsupported.</description></item>
    /// <item><description>Selectors other than (<see cref="Type.MIN"/>) require optional codec support. However several
    ///       codecs provided by Lucene, including the current default codec, support this.</description></item>
    /// </list>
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
        /// <para>
        /// Selects the middle value in the set.
        /// </para>
        /// <para>
        /// If the set has an even number of values, the lower of the middle two is chosen.
        /// </para>
        /// </summary>
        MIDDLE_MIN,
        /// <summary>
        /// <para>
        /// Selects the middle value in the set.
        /// </para>
        /// <para>
        /// If the set has an even number of values, the higher of the middle two is chosen
        /// </para>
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
            return (int)@in.GetValueCount();
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)@in.LookupTerm(key);
        }

        private void SetOrd()
        {
            if (DocID() != NO_MORE_DOCS)
            {
                ord = (int)@in.NextOrd();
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
            return (int)@in.GetValueCount();
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)@in.LookupTerm(key);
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

                ord = (int)@in.NextOrd();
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
            return (int)@in.GetValueCount();
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)@in.LookupTerm(key);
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

                ord = (int)@in.NextOrd();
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
            return (int)@in.GetValueCount();
        }

        public override int LookupTerm(BytesRef key)
        {
            return (int)@in.LookupTerm(key);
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

                ord = (int)@in.NextOrd();
            }
        }
    }
}
