using System.Text;
using Lucene.Index;
using Lucene.Search.Comparators;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Search.Comparators.DoubleComparator;
using static Lucene.Search.Comparators.FloatComparator;
using static Lucene.Search.Comparators.IntComparator;
using static Lucene.Search.Comparators.LongComparator;
using FloatComparator = Lucene.Search.Comparators.FloatComparator;

namespace Lucene.Search;

/// <summary>
/// <para>
/// SortField for <see cref="SortedNumericDocValues"/>.
/// </para>
/// <para>
/// A SortedNumericDocValues contains multiple values for a field, so sorting with this technique
/// "selects" a value as the representative sort value for the document.
/// </para>
/// <para>
/// By default, the minimum value in the list is selected as the sort value, but this can be
/// customized.
/// </para>
/// <para>
/// Like sorting by string, this also supports sorting missing values as first or last, via <see cref="SortField.StringFirst"/> or <see cref="SortField.StringLast"/>.
/// </para>
/// </summary>
/// <seealso cref="SortedNumericSelector"/>
public class SortedNumericSortField : SortField
{
    private readonly SortedNumericSelector.Type selector;
    private readonly SortFieldType type;
    /// <summary>
    /// Creates a sort, by the minimum value in the set for the document.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    public SortedNumericSortField(string field, SortFieldType type) : this(field, type, false)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, by the minimum value in the set for the document.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public SortedNumericSortField(string field, SortFieldType type, bool reverse) : this(field, type, reverse, SortedNumericSelector.Type.Min, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, specifying how the sort value from the document's set is
    /// selected.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    public SortedNumericSortField(string field, SortFieldType type, bool reverse, SortedNumericSelector.Type selector) : this(field, type, reverse, selector, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, specifying how the sort value from the document's set is
    /// selected.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "type">Type of values</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    /// <param name = "selector">custom selector type for choosing the sort value from the set.</param>
    /// <param name = "missingValue">the sort value to use for documents with no value in the field</param>
    public SortedNumericSortField(string field, SortFieldType type, bool reverse, SortedNumericSelector.Type selector, object missingValue) : base(field, SortFieldType.Custom, reverse, missingValue)
    {
        this.selector = selector;
        this.type = type;
    }

    /// <summary>
    /// A SortFieldProvider for this sort field
    /// </summary>
    public new sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this provider is registered under
        /// </summary>
        public static readonly string ProviderName = "SortedNumericSortField";
        /// <summary>
        /// Creates a new Provider
        /// </summary>
        public Provider() : base(ProviderName)
        {
        }

        public override SortField ReadSortField(DataInput @in)
        {
            string field = @in.ReadString();
            SortFieldType type = ReadType(@in);
            bool reverse = @in.ReadInt() == 1;
            SortedNumericSelector.Type selectorType = ReadSelectorType(@in);
            if (@in.ReadInt() == 1)
            {
                return type switch
                {
                    SortFieldType.Int => new SortedNumericSortField(field, type, reverse, selectorType, @in.ReadInt()),
                    SortFieldType.Long => new SortedNumericSortField(field, type, reverse, selectorType, @in.ReadLong()),
                    SortFieldType.Float => new SortedNumericSortField(field, type, reverse, selectorType, NumericUtils.SortableIntToFloat(@in.ReadInt())),
                    SortFieldType.Double => new SortedNumericSortField(field, type, reverse, selectorType, NumericUtils.SortableLongToDouble(@in.ReadLong())),
                    _ => throw new InvalidOperationException("Can't deserialize SortedNumericSortField - unsupported type " + type.Name())
                };
            }

            return new SortedNumericSortField(field, type, reverse, selectorType, null);
        }

        public override void WriteSortField(SortField sf, DataOutput @out)
        {
            if (Asserts.Enabled && !(sf is SortedNumericSortField))
                throw new InvalidOperationException("sfisSortedNumericSortField");
            ((SortedNumericSortField)sf).Serialize(@out);
        }
    }

    private static SortedNumericSelector.Type ReadSelectorType(DataInput @in)
    {
        int selectorType = @in.ReadInt();
        if (selectorType >= Enum.GetValues<SortedNumericSelector.Type>().Length)
        {
            throw new ArgumentException("Can't deserialize SortedNumericSortField - unknown selector type " + selectorType);
        }

        return Enum.GetValues<SortedNumericSelector.Type>()[selectorType];
    }

    private void Serialize(DataOutput @out)
    {
        @out.WriteString(GetField());
        @out.WriteString(type.Name());
        @out.WriteInt(reverse ? 1 : 0);
        @out.WriteInt(selector.Ordinal());
        if (missingValue == null)
        {
            @out.WriteInt(0);
        }
        else
        {
            @out.WriteInt(1);
            // oh for switch expressions...
            switch (type)
            {
                case SortFieldType.Int:
                    @out.WriteInt((int)missingValue);
                    break;
                case SortFieldType.Long:
                    @out.WriteLong((long)missingValue);
                    break;
                case SortFieldType.Float:
                    @out.WriteInt(NumericUtils.FloatToSortableInt((float)missingValue));
                    break;
                case SortFieldType.Double:
                    @out.WriteLong(NumericUtils.DoubleToSortableLong((double)missingValue));
                    break;
                case SortFieldType.Custom:
                case SortFieldType.Doc:
                case SortFieldType.Rewriteable:
                case SortFieldType.StringVal:
                case SortFieldType.Score:
                case SortFieldType.String:
                default:
                    throw new InvalidOperationException();
            }
        }
    }

    /// <summary>
    /// Returns the numeric type in use for this sort
    /// </summary>
    public virtual SortFieldType GetNumericType()
    {
        return type;
    }

    /// <summary>
    /// Returns the selector in use for this sort
    /// </summary>
    public virtual SortedNumericSelector.Type GetSelector()
    {
        return selector;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + selector.GetHashCode();
        result = prime * result + type.GetHashCode();
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (((object)this).GetType() != obj.GetType())
            return false;
        SortedNumericSortField other = (SortedNumericSortField)obj;
        if (selector != other.selector)
            return false;
        if (type != other.type)
            return false;
        return true;
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("<sortednumeric" + ": \"").Append(GetField()).Append("\">");
        if (GetReverse())
            buffer.Append('!');
        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        buffer.Append(" selector=");
        buffer.Append(selector.Name());
        buffer.Append(" type=");
        buffer.Append(type.Name());
        return buffer.ToString();
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        FieldComparator fieldComparator;
        // we can use sort optimization with points if selector is MIN or MAX,
        // because we can still build successful iterator over points in this case.
        bool isMinOrMax = selector == SortedNumericSelector.Type.Max || selector == SortedNumericSelector.Type.Min;
        switch (type)
        {
            case SortFieldType.Int:
                fieldComparator = new AnonymousIntComparator(numHits, GetField(), (int?)missingValue, reverse, isMinOrMax ? pruning : Pruning.None, this);
                break;
            case SortFieldType.Float:
                fieldComparator = new AnonymousFloatComparator(numHits, GetField(), (float?)missingValue, reverse, isMinOrMax ? pruning : Pruning.None, this);
                break;
            case SortFieldType.Long:
                fieldComparator = new AnonymousLongComparator(numHits, GetField(), (long?)missingValue, reverse, isMinOrMax ? pruning : Pruning.None, this);
                break;
            case SortFieldType.Double:
                fieldComparator = new AnonymousDoubleComparator(numHits, GetField(), (double?)missingValue, reverse, isMinOrMax ? pruning : Pruning.None, this);
                break;
            case SortFieldType.Custom:
            case SortFieldType.Doc:
            case SortFieldType.Rewriteable:
            case SortFieldType.StringVal:
            case SortFieldType.Score:
            case SortFieldType.String:
            default:
                throw new InvalidOperationException();
        }

        return fieldComparator;
    }

    private sealed class AnonymousIntLeafComparator : IntLeafComparator
    {
        protected internal override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly SortedNumericSortField pclass;
        public AnonymousIntLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, IntComparator aclass) : base(context, aclass, true)
        {
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousIntComparator : IntComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousIntComparator(int numHits, string field, int? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousIntLeafComparator(context, pclass, this);
        }
    }

    private sealed class AnonymousFloatLeafComparator : FloatLeafComparator
    {
        protected internal override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly SortedNumericSortField pclass;
        public AnonymousFloatLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, FloatComparator aclass) : base(context, aclass, true)
        {
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousFloatComparator : FloatComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousFloatComparator(int numHits, string field, float? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousFloatLeafComparator(context, this.pclass, this);
        }
    }

    private sealed class AnonymousLongLeafComparator : LongLeafComparator
    {
        protected internal override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly SortedNumericSortField pclass;
        public AnonymousLongLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, LongComparator aclass) : base(context, aclass, true)
        {
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousLongComparator : LongComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousLongComparator(int numHits, string field, long? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousLongLeafComparator(context, pclass, this);
        }
    }

    private sealed class AnonymousDoubleLeafComparator : DoubleLeafComparator
    {
        protected internal override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(context.Reader(), field), this.pclass.selector, this.pclass.type);
        }

        private readonly SortedNumericSortField pclass;
        public AnonymousDoubleLeafComparator(LeafReaderContext context, SortedNumericSortField pclass, DoubleComparator aclass) : base(context, aclass, true)
        {
            this.pclass = pclass;
            workaroundInit();
        }
    }

    private sealed class AnonymousDoubleComparator : DoubleComparator
    {
        private readonly SortedNumericSortField pclass;

        public AnonymousDoubleComparator(int numHits, string field, double? missingValue, bool reverse, Pruning pruning, SortedNumericSortField pclass) : base(numHits, field, missingValue, reverse, pruning)
        {
            this.pclass = pclass;
        }

        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return new AnonymousDoubleLeafComparator(context, pclass, this);
        }
    }

    private NumericDocValues GetValue(LeafReader reader)
    {
        return SortedNumericSelector.Wrap(DocValues.GetSortedNumeric(reader, GetField()), selector, type);
    }

    public override IIndexSorter GetIndexSorter()
    {
        switch (type)
        {
            case SortFieldType.Int:
                return new IIndexSorter.IntSorter(Provider.ProviderName, (int?)missingValue, reverse, this.GetValue);
            case SortFieldType.Long:
                return new IIndexSorter.LongSorter(Provider.ProviderName, (long?)missingValue, reverse, this.GetValue);
            case SortFieldType.Double:
                return new IIndexSorter.DoubleSorter(Provider.ProviderName, (double?)missingValue, reverse, this.GetValue);
            case SortFieldType.Float:
                return new IIndexSorter.FloatSorter(Provider.ProviderName, (float?)missingValue, reverse, this.GetValue);
            case SortFieldType.Custom:
            case SortFieldType.Doc:
            case SortFieldType.Rewriteable:
            case SortFieldType.StringVal:
            case SortFieldType.String:
            case SortFieldType.Score:
            default:
                throw new InvalidOperationException();
        }
    }
}
