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
        Min,
        /// <summary>
        /// Selects the maximum value in the set
        /// </summary>
        Max // TODO: we could do MEDIAN in constant time (at most 2 lookups)
    }

    /// <summary>
    /// Wraps a multi-valued SortedNumericDocValues as a single-valued view, using the specified
    /// selector and numericType.
    /// </summary>
    public static NumericDocValues Wrap(SortedNumericDocValues sortedNumeric, Type selector, SortFieldType numericType)
    {
        if (numericType != SortFieldType.Int && numericType != SortFieldType.Long && numericType != SortFieldType.Float && numericType != SortFieldType.Double)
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
                case Type.Min:
                    view = new MinValue(sortedNumeric);
                    break;
                case Type.Max:
                    view = new MaxValue(sortedNumeric);
                    break;
                default:
                    throw new InvalidOperationException();
            }
        }

        // undo the numericutils sortability
        switch (numericType)
        {
            case SortFieldType.Float:
                return new AnonymousFilterNumericDocValues(view);
            case SortFieldType.Double:
                return new AnonymousFilterNumericDocValues1(view);
            case SortFieldType.Int:
            case SortFieldType.Long:
            case SortFieldType.Custom:
            case SortFieldType.Doc:
            case SortFieldType.Rewriteable:
            case SortFieldType.String:
            case SortFieldType.StringVal:
            case SortFieldType.Score:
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
            if (docID != NoMoreDocs)
            {
                value = @in.NextValue();
            }

            return docID;
        }

        public override int Advance(int target)
        {
            int docID = @in.Advance(target);
            if (docID != NoMoreDocs)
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
            if (docID != NoMoreDocs)
            {
                SetValue();
            }

            return docID;
        }

        public override int Advance(int target)
        {
            int docID = @in.Advance(target);
            if (docID != NoMoreDocs)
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
