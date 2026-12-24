using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Selects a value from the document's list to use as the representative value
/// </para>
/// <para>
/// This provides a NumericDocValues view over the SortedNumeric, for use with sorting,
/// expressions, function queries, etc.
/// </para>
/// </summary>
public class SortedNumericSelector
{
    /// <summary>
    /// Type of selection to perform.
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
        MAX // TODO: we could do MEDIAN in constant time (at most 2 lookups)
    }

    /// <summary>
    /// Wraps a multi-valued SortedNumericDocValues as a single-valued view, using the specified
    /// selector and numericType.
    /// </summary>
    public static NumericDocValues Wrap(SortedNumericDocValues sortedNumeric, Type selector, SortField.Type numericType)
    {
        if (numericType != SortField.Type.INT && numericType != SortField.Type.LONG && numericType != SortField.Type.FLOAT && numericType != SortField.Type.DOUBLE)
        {
            throw new ArgumentException("numericType must be a numeric type");
        }

        NumericDocValues view;
        NumericDocValues singleton = DocValues.UnwrapSingleton(sortedNumeric);
        if (singleton != null)
        {
            // it's actually single-valued in practice, but indexed as multi-valued,
            // so just sort on the underlying single-valued dv directly.
            // regardless of selector type, this optimization is safe!
            view = singleton;
        }
        else
        {
            switch (selector)
            {
                case Type.MIN:
                    view = new MinValue(sortedNumeric);
                    break;
                case Type.MAX:
                    view = new MaxValue(sortedNumeric);
                    break;
                default:
                    throw new InvalidOperationException();
            }
        }

        // undo the numericutils sortability
        switch (numericType)
        {
            case SortField.Type.FLOAT:
                return new AnonymousFilterNumericDocValues(view);
            case SortField.Type.DOUBLE:
                return new AnonymousFilterNumericDocValues1(view);
            case SortField.Type.INT:
            case SortField.Type.LONG:
            case SortField.Type.CUSTOM:
            case SortField.Type.DOC:
            case SortField.Type.REWRITEABLE:
            case SortField.Type.STRING:
            case SortField.Type.STRING_VAL:
            case SortField.Type.SCORE:
            default:
                return view;
        }
    }

    private sealed class AnonymousFilterNumericDocValues : FilterNumericDocValues
    {
        public AnonymousFilterNumericDocValues(NumericDocValues @in) : base(@in)
        {
        }

        public override long LongValue()
        {
            return NumericUtils.SortableFloatBits((int)@in.LongValue());
        }
    }

    private sealed class AnonymousFilterNumericDocValues1 : FilterNumericDocValues
    {
        public AnonymousFilterNumericDocValues1(NumericDocValues @in) : base(@in)
        {
        }

        public override long LongValue()
        {
            return NumericUtils.SortableDoubleBits(@in.LongValue());
        }
    }

    /// <summary>
    /// Wraps a SortedNumericDocValues and returns the first value (min)
    /// </summary>
    internal class MinValue : NumericDocValues
    {
        internal readonly SortedNumericDocValues @in;
        private long value;
        internal MinValue(SortedNumericDocValues @in)
        {
            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override int NextDoc()
        {
            int docID = @in.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                value = @in.NextValue();
            }

            return docID;
        }

        public override int Advance(int target)
        {
            int docID = @in.Advance(target);
            if (docID != NO_MORE_DOCS)
            {
                value = @in.NextValue();
            }

            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            if (@in.AdvanceExact(target))
            {
                value = @in.NextValue();
                return true;
            }

            return false;
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override long LongValue()
        {
            return value;
        }
    }

    /// <summary>
    /// Wraps a SortedNumericDocValues and returns the last value (max)
    /// </summary>
    internal class MaxValue : NumericDocValues
    {
        internal readonly SortedNumericDocValues @in;
        private long value;
        internal MaxValue(SortedNumericDocValues @in)
        {
            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        private void SetValue()
        {
            int count = @in.DocValueCount();
            for (int i = 0; i < count; i++)
            {
                value = @in.NextValue();
            }
        }

        public override int NextDoc()
        {
            int docID = @in.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                SetValue();
            }

            return docID;
        }

        public override int Advance(int target)
        {
            int docID = @in.Advance(target);
            if (docID != NO_MORE_DOCS)
            {
                SetValue();
            }

            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            if (@in.AdvanceExact(target))
            {
                SetValue();
                return true;
            }

            return false;
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override long LongValue()
        {
            return value;
        }
    }
}
