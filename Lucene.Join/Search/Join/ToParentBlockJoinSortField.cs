using Lucene.Index;
using Lucene.Search.Comparators;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// A special sort field that allows sorting parent docs based on nested / child level fields. Based
/// on the sort order it either takes the document with the lowest or highest field value into
/// account.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ToParentBlockJoinSortField : SortField
{
    private readonly bool reverseChildren;
    private readonly IBitSetProducer parentFilter;
    private readonly IBitSetProducer childFilter;
    private readonly object childMissingValue;

    /// <summary>
    /// Create ToParentBlockJoinSortField. The parent and child document ordering is based on the flag
    /// reverse. Missing values are treated as the default for the type.
    /// </summary>
    /// <param name="field">The sort field on the nested / child level.</param>
    /// <param name="type">The sort type on the nested / child level.</param>
    /// <param name="reverse">Whether natural order should be reversed on both child and parent levels.</param>
    /// <param name="parentFilter">Filter that identifies the parent documents.</param>
    /// <param name="childFilter">Filter that defines which child documents participates in sorting.</param>
    public ToParentBlockJoinSortField(string field, SortFieldType type, bool reverse, IBitSetProducer parentFilter, IBitSetProducer childFilter) : this(field, type, reverse, null, null, parentFilter, childFilter)
    {
    }

    /// <summary>
    /// Create ToParentBlockJoinSortField. Missing values are treated as the default for the type.
    /// </summary>
    /// <param name="field">The sort field on the nested / child level.</param>
    /// <param name="type">The sort type on the nested / child level.</param>
    /// <param name="reverseParents">Whether natural order should be reversed on the parent level.</param>
    /// <param name="reverseChildren">Whether natural order should be reversed on the nested / child document
    ///     level.</param>
    /// <param name="parentFilter">Filter that identifies the parent documents.</param>
    /// <param name="childFilter">Filter that defines which child documents participates in sorting.</param>
    public ToParentBlockJoinSortField(string field, SortFieldType type, bool reverseParents, bool reverseChildren, IBitSetProducer parentFilter, IBitSetProducer childFilter) : this(field, type, reverseParents, reverseChildren, null, null, parentFilter, childFilter)
    {
    }

    /// <summary>
    /// Create ToParentBlockJoinSortField. The parent document ordering is based on child document
    /// ordering (reverse).
    /// </summary>
    /// <param name="field">The sort field on the nested / child level.</param>
    /// <param name="type">The sort type on the nested / child level.</param>
    /// <param name="reverse">Whether natural order should be reversed on both child and parent levels.</param>
    /// <param name="parentMissingValue">The missing value for parent documents that have no child documents.
    ///     For Type.STRING use <see cref="SortField.StringFirst"/> or <see cref="SortField.StringLast"/>. For
    ///     numeric types use the corresponding boxed type (e.g. <see cref="int"/> for Type.INT). Pass
    ///     <c>null</c> for default behavior.</param>
    /// <param name="childMissingValue">The missing value for child documents that lack the sort field. This
    ///     value participates in the min/max selection among siblings. Type constraints are the same
    ///     as for <c>parentMissingValue</c>. Pass <c>null</c> to skip children without a value. For
    ///     Type.STRING there is no actual missing term, so when a child's missing value is selected,
    ///     the parent is treated as having no value and is sorted according to <c>parentMissingValue</c>, even if that contradicts <c>childMissingValue</c>.</param>
    /// <param name="parentFilter">Filter that identifies the parent documents.</param>
    /// <param name="childFilter">Filter that defines which child documents participates in sorting.</param>
    public ToParentBlockJoinSortField(string field, SortFieldType type, bool reverse, object parentMissingValue, object childMissingValue, IBitSetProducer parentFilter, IBitSetProducer childFilter) : this(field, type, reverse, reverse, parentMissingValue, childMissingValue, parentFilter, childFilter)
    {
    }

    /// <summary>
    /// Create ToParentBlockJoinSortField.
    /// </summary>
    /// <param name="field">The sort field on the nested / child level.</param>
    /// <param name="type">The sort type on the nested / child level.</param>
    /// <param name="reverseParents">Whether natural order should be reversed on the parent level.</param>
    /// <param name="reverseChildren">Whether natural order should be reversed on the nested / child document
    ///     level.</param>
    /// <param name="parentMissingValue">The missing value for parent documents whose children do not have a
    ///     value for the sort field. For Type.STRING use <see cref="SortField.StringFirst"/> or <see cref="SortField.StringLast"/>. For numeric types use the corresponding boxed type (e.g. <see cref="int"/> for Type.INT). Pass <c>null</c> for default behavior.</param>
    /// <param name="childMissingValue">The missing value for child documents that lack the sort field. This
    ///     value participates in the min/max selection among siblings. Type constraints are the same
    ///     as for <c>parentMissingValue</c>. Pass <c>null</c> to skip children without a value. For
    ///     Type.STRING there is no actual missing term, so when a child's missing value is selected,
    ///     the parent is treated as having no value and is sorted according to <c>parentMissingValue</c>, even if that contradicts <c>childMissingValue</c>.</param>
    /// <param name="parentFilter">Filter that identifies the parent documents.</param>
    /// <param name="childFilter">Filter that defines which child documents participates in sorting.</param>
    public ToParentBlockJoinSortField(string field, SortFieldType type, bool reverseParents, bool reverseChildren, object parentMissingValue, object childMissingValue, IBitSetProducer parentFilter, IBitSetProducer childFilter) : base(field, type, reverseParents, parentMissingValue)
    {
        Validate(type, childMissingValue);
        this.reverseChildren = reverseChildren;
        this.parentFilter = parentFilter;
        this.childFilter = childFilter;
        this.childMissingValue = childMissingValue;
    }

    private static void Validate(SortFieldType type, object childMissingValue)
    {
        switch (type)
        {
            case SortFieldType.String:
                ValidateMissingValue(type, typeof(string), childMissingValue);
                break;
            case SortFieldType.Double:
                ValidateMissingValue(type, typeof(double), childMissingValue);
                break;
            case SortFieldType.Float:
                ValidateMissingValue(type, typeof(float), childMissingValue);
                break;
            case SortFieldType.Long:
                ValidateMissingValue(type, typeof(long), childMissingValue);
                break;
            case SortFieldType.Int:
                ValidateMissingValue(type, typeof(int), childMissingValue);
                break;
            // $CASES-OMITTED$
            default:
                throw new NotSupportedException("Sort type " + type.ToString() + " is not supported");
        }
    }

    private static void ValidateMissingValue(SortFieldType type, System.Type clazz, object missingValue)
    {
        if (missingValue == null)
        {
            return;
        }

        if (type == SortFieldType.String)
        {
            if (missingValue != StringFirst && missingValue != StringLast)
            {
                throw new ArgumentException("For Type.STRING, missing value must be either STRING_FIRST or STRING_LAST");
            }

            return;
        }

        if (!(clazz.IsInstance(missingValue)))
        {
            throw new ArgumentException("Missing value for " + typeof(SortFieldType).GetName() + " must be a " + clazz.GetName() + ", got " + missingValue.GetType().GetName());
        }
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return Type switch
        {
            SortFieldType.String => GetStringComparator(numHits),
            SortFieldType.Double => GetDoubleComparator(numHits),
            SortFieldType.Float => GetFloatComparator(numHits),
            SortFieldType.Long => GetLongComparator(numHits),
            SortFieldType.Int => GetIntComparator(numHits),
            // $CASES-OMITTED$
            _ => throw new NotSupportedException("Sort type " + Type + " is not supported")
        };
    }

    private FieldComparator GetStringComparator(int numHits)
    {
        return new AnonymousTermOrdValComparator(this, numHits);
    }

    private sealed class AnonymousTermOrdValComparator(ToParentBlockJoinSortField pclass, int numHits) : TermOrdValComparator(numHits, pclass.Field, pclass.missingValue == StringLast, pclass.Reverse, Pruning.None)
    {
        protected override SortedDocValues GetSortedDocValues(LeafReaderContext context, string field)
        {
            SortedSetDocValues sortedSet = DocValues.GetSortedSet(context.Reader, field);
            BlockJoinSelector.Type type = pclass.reverseChildren ? BlockJoinSelector.Type.Max : BlockJoinSelector.Type.Min;
            BitSet parents = pclass.parentFilter.GetBitSet(context);
            BitSet children = pclass.childFilter.GetBitSet(context);
            if (children == null)
            {
                return DocValues.EmptySorted();
            }
            // A null childMissingValue skips children without a value, so sort missing values in the
            // order that never wins the selection: last for MIN, first for MAX.
            bool childSortMissingLast = pclass.childMissingValue == null ? type == BlockJoinSelector.Type.Min : pclass.childMissingValue == StringLast;
            return BlockJoinSelector.Wrap(sortedSet, type, parents, BlockJoinSelector.ToIter(children), childSortMissingLast);
        }
    }

    private FieldComparator GetIntComparator(int numHits)
    {
        return new AnonymousIntComparator(this, numHits);
    }

    private sealed class AnonymousIntComparator(ToParentBlockJoinSortField pclass, int numHits) : IntComparator(numHits, pclass.Field, (int?)pclass.missingValue, pclass.Reverse, Pruning.None)
    {
        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousIntLeafComparator(pclass, context, this);
        }

        private sealed class AnonymousIntLeafComparator(ToParentBlockJoinSortField pclass, LeafReaderContext context, IntComparator owner) : IntLeafComparator(context, owner, false)
        {
            protected override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
            {
                SortedNumericDocValues sortedNumeric = DocValues.GetSortedNumeric(context.Reader, field);
                BlockJoinSelector.Type type = pclass.reverseChildren ? BlockJoinSelector.Type.Max : BlockJoinSelector.Type.Min;
                BitSet parents = pclass.parentFilter.GetBitSet(context);
                BitSet children = pclass.childFilter.GetBitSet(context);
                if (children == null)
                {
                    return DocValues.EmptyNumeric();
                }

                return BlockJoinSelector.Wrap(sortedNumeric, type, parents, BlockJoinSelector.ToIter(children), pclass.childMissingValue == null ? null : (long?)(int)pclass.childMissingValue);
            }
        }
    }

    private FieldComparator GetLongComparator(int numHits)
    {
        return new AnonymousLongComparator(this, numHits);
    }

    private sealed class AnonymousLongComparator(ToParentBlockJoinSortField pclass, int numHits) : LongComparator(numHits, pclass.Field, (long?)pclass.missingValue, pclass.Reverse, Pruning.None)
    {
        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousLongLeafComparator(pclass, context, this);
        }

        private sealed class AnonymousLongLeafComparator(ToParentBlockJoinSortField pclass, LeafReaderContext context, LongComparator owner) : LongLeafComparator(context, owner, false)
        {
            protected override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
            {
                SortedNumericDocValues sortedNumeric = DocValues.GetSortedNumeric(context.Reader, field);
                BlockJoinSelector.Type type = pclass.reverseChildren ? BlockJoinSelector.Type.Max : BlockJoinSelector.Type.Min;
                BitSet parents = pclass.parentFilter.GetBitSet(context);
                BitSet children = pclass.childFilter.GetBitSet(context);
                if (children == null)
                {
                    return DocValues.EmptyNumeric();
                }

                return BlockJoinSelector.Wrap(sortedNumeric, type, parents, BlockJoinSelector.ToIter(children), (long?)pclass.childMissingValue);
            }
        }
    }

    private FieldComparator GetFloatComparator(int numHits)
    {
        return new AnonymousFloatComparator(this, numHits);
    }

    private sealed class AnonymousFloatComparator(ToParentBlockJoinSortField pclass, int numHits) : FloatComparator(numHits, pclass.Field, (float?)pclass.missingValue, pclass.Reverse, Pruning.None)
    {
        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousFloatLeafComparator(pclass, context, this);
        }

        private sealed class AnonymousFloatLeafComparator(ToParentBlockJoinSortField pclass, LeafReaderContext context, FloatComparator owner) : FloatLeafComparator(context, owner, false)
        {
            protected override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
            {
                SortedNumericDocValues sortedNumeric = DocValues.GetSortedNumeric(context.Reader, field);
                BlockJoinSelector.Type type = pclass.reverseChildren ? BlockJoinSelector.Type.Max : BlockJoinSelector.Type.Min;
                BitSet parents = pclass.parentFilter.GetBitSet(context);
                BitSet children = pclass.childFilter.GetBitSet(context);
                if (children == null)
                {
                    return DocValues.EmptyNumeric();
                }

                return new AnonymousFilterNumericDocValues1(sortedNumeric, type, parents, children, pclass);
            }

            private sealed class AnonymousFilterNumericDocValues1(SortedNumericDocValues sortedNumeric, BlockJoinSelector.Type type, BitSet parents, BitSet children, ToParentBlockJoinSortField pclass) : FilterNumericDocValues(BlockJoinSelector.Wrap(sortedNumeric, type, parents, BlockJoinSelector.ToIter(children), pclass.childMissingValue == null ? null : (long?)NumericUtils.FloatToSortableInt((float)pclass.childMissingValue)))
            {
                public override long LongValue => NumericUtils.SortableFloatBits((int)base.LongValue);
            }
        }
    }

    private FieldComparator GetDoubleComparator(int numHits)
    {
        return new AnonymousDoubleComparator(this, numHits);
    }

    private sealed class AnonymousDoubleComparator(ToParentBlockJoinSortField pclass, int numHits) : DoubleComparator(numHits, pclass.Field, (double?)pclass.missingValue, pclass.Reverse, Pruning.None)
    {
        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousDoubleLeafComparator(pclass, context, this);
        }

        private sealed class AnonymousDoubleLeafComparator(ToParentBlockJoinSortField pclass, LeafReaderContext context, DoubleComparator owner) : DoubleLeafComparator(context, owner, false)
        {
            protected override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
            {
                SortedNumericDocValues sortedNumeric = DocValues.GetSortedNumeric(context.Reader, field);
                BlockJoinSelector.Type type = pclass.reverseChildren ? BlockJoinSelector.Type.Max : BlockJoinSelector.Type.Min;
                BitSet parents = pclass.parentFilter.GetBitSet(context);
                BitSet children = pclass.childFilter.GetBitSet(context);
                if (children == null)
                {
                    return DocValues.EmptyNumeric();
                }

                return new AnonymousFilterNumericDocValues(sortedNumeric, type, parents, children, pclass);
            }

            private sealed class AnonymousFilterNumericDocValues(SortedNumericDocValues sortedNumeric, BlockJoinSelector.Type type, BitSet parents, BitSet children, ToParentBlockJoinSortField pclass) : FilterNumericDocValues(BlockJoinSelector.Wrap(sortedNumeric, type, parents, BlockJoinSelector.ToIter(children), pclass.childMissingValue == null ? null : (long?)NumericUtils.DoubleToSortableLong((double)pclass.childMissingValue)))
            {
                public override long LongValue => NumericUtils.SortableDoubleBits(base.LongValue);
            }
        }
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + ((childFilter == null) ? 0 : childFilter.GetHashCode());
        result = prime * result + (reverseChildren ? 1231 : 1237);
        result = prime * result + ((parentFilter == null) ? 0 : parentFilter.GetHashCode());
        result = prime * result + ((childMissingValue == null) ? 0 : childMissingValue.GetHashCode());
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (GetType() != obj.GetType())
            return false;
        ToParentBlockJoinSortField other = (ToParentBlockJoinSortField)obj;
        if (childFilter == null)
        {
            if (other.childFilter != null)
                return false;
        }
        else if (!childFilter.Equals(other.childFilter))
            return false;
        if (reverseChildren != other.reverseChildren)
            return false;
        if (parentFilter == null)
        {
            if (other.parentFilter != null)
                return false;
        }
        else if (!parentFilter.Equals(other.parentFilter))
            return false;
        if (childMissingValue == null)
        {
            if (other.childMissingValue != null)
                return false;
        }
        else if (!childMissingValue.Equals(other.childMissingValue))
            return false;
        return true;
    }
}
