using Lucene.Store;
using System.Text;
using Lucene.Index;
using Lucene.Search.Comparators;

namespace Lucene.Search;

/// <summary>
/// <para>
/// SortField for <see cref="SortedSetDocValues"/>.
/// </para>
/// <para>
/// A SortedSetDocValues contains multiple values for a field, so sorting with this technique
/// "selects" a value as the representative sort value for the document.
/// </para>
/// <para>
/// By default, the minimum value in the set is selected as the sort value, but this can be
/// customized. Selectors other than the default do have some limitations to ensure that all
/// selections happen in constant-time for performance.
/// </para>
/// <para>
/// Like sorting by string, this also supports sorting missing values as first or last, via <see cref="SortField.StringFirst"/> or <see cref="SortField.StringLast"/>.
/// </para>
/// </summary>
/// <seealso cref="SortedSetSelector"/>
public class SortedSetSortField : SortField
{
    private readonly SortedSetSelector.Type selector;
    /// <summary>
    /// Creates a sort, possibly in reverse, by the minimum value in the set for the document.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public SortedSetSortField(string field, bool reverse) : this(field, reverse, SortedSetSelector.Type.Min, null)
    {
    }

    public SortedSetSortField(string field, bool reverse, SortedSetSelector.Type selector) : this(field, reverse, selector, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, specifying how the sort value from the document's set is
    /// selected.
    /// </summary>
    /// <param name="field">Name of field to sort by. Must not be null.</param>
    /// <param name="reverse">True if natural order should be reversed.</param>
    /// <param name="selector"><para>
    /// custom selector type for choosing the sort value from the set.
    /// </para>
    /// <para>
    /// NOTE: selectors other than <see cref="Lucene.Search.SortedSetSelector.Type.Min"/> require optional codec
    ///     support.
    /// </para></param>
    public SortedSetSortField(string field, bool reverse, SortedSetSelector.Type selector, object missingValue) : base(field, SortFieldType.Custom, reverse, missingValue)
    {
        this.selector = selector;
    }

    /// <summary>
    /// A SortFieldProvider for this sort
    /// </summary>
    public new sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this provider is registered under
        /// </summary>
        public static readonly string ProviderName = "SortedSetSortField";
        /// <summary>
        /// Creates a new Provider
        /// </summary>
        public Provider() : base(ProviderName)
        {
        }

        public override SortField ReadSortField(DataInput @in)
        {
            string field = @in.ReadString();
            bool reverse = @in.ReadInt() == 1;
            SortedSetSelector.Type type = ReadSelectorType(@in);
            int missingValue = @in.ReadInt();
            if (missingValue == 1)
            {
                return new SortedSetSortField(field, reverse, type, SortField.StringFirst);
            }
            else if (missingValue == 2)
            {
                return new SortedSetSortField(field, reverse, type, SortField.StringLast);
            }

            return new SortedSetSortField(field, reverse, type, null);
        }

        public override void WriteSortField(SortField sf, DataOutput @out)
        {
            if (Asserts.Enabled && !(sf is SortedSetSortField))
                throw new InvalidOperationException("sfisSortedSetSortField");
            ((SortedSetSortField)sf).Serialize(@out);
        }
    }

    private static SortedSetSelector.Type ReadSelectorType(DataInput @in)
    {
        int type = @in.ReadInt();
        if (type >= Enum.GetValues<SortedSetSelector.Type>().Length)
        {
            throw new ArgumentException("Cannot deserialize SortedSetSortField: unknown selector type " + type);
        }

        return Enum.GetValues<SortedSetSelector.Type>()[type];
    }

    private void Serialize(DataOutput @out)
    {
        @out.WriteString(GetField());
        @out.WriteInt(reverse ? 1 : 0);
        @out.WriteInt(selector.Ordinal());
        if (missingValue == SortField.StringFirst)
        {
            @out.WriteInt(1);
        }
        else if (missingValue == SortField.StringLast)
        {
            @out.WriteInt(2);
        }
        else
        {
            @out.WriteInt(0);
        }
    }

    /// <summary>
    /// Returns the selector in use for this sort
    /// </summary>
    public virtual SortedSetSelector.Type GetSelector()
    {
        return selector;
    }

    public override int GetHashCode()
    {
        return 31 * base.GetHashCode() + selector.GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (!base.Equals(obj))
            return false;
        if (((object)this).GetType() != obj.GetType())
            return false;
        SortedSetSortField other = (SortedSetSortField)obj;
        if (selector != other.selector)
            return false;
        return true;
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("<sortedset" + ": \"").Append(GetField()).Append("\">");
        if (GetReverse())
            buffer.Append('!');
        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        buffer.Append(" selector=");
        buffer.Append(selector.Name());
        return buffer.ToString();
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return new AnonymousTermOrdValComparator(numHits, GetField(), missingValue == StringLast, reverse, pruning, this);
    }

    private sealed class AnonymousTermOrdValComparator : TermOrdValComparator
    {
        protected override SortedDocValues GetSortedDocValues(LeafReaderContext context, string field)
        {
            return SortedSetSelector.Wrap(DocValues.GetSortedSet(context.Reader(), field), this.pclass.selector);
        }

        private readonly SortedSetSortField pclass;
        public AnonymousTermOrdValComparator(int numHits, string field, bool sortMissingLast, bool reverse, Pruning pruning, SortedSetSortField pclass) : base(numHits, field, sortMissingLast, reverse, pruning)
        {
            this.pclass = pclass;
        }
    }

    private SortedDocValues GetValues(LeafReader reader)
    {
        return SortedSetSelector.Wrap(DocValues.GetSortedSet(reader, GetField()), selector);
    }

    public override IIndexSorter GetIndexSorter()
    {
        return new IIndexSorter.StringSorter(Provider.ProviderName, missingValue, reverse, this.GetValues);
    }
}
