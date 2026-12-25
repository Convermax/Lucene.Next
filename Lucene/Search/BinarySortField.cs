using Lucene.Store;
using System.Text;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// SortField for <see cref="BinaryDocValues"/>, usable as an <b>index sort</b>.
/// </para>
/// <para>
/// Unlike a <see cref="Lucene.Search.SortFieldType.String"/> sort (backed by SortedDocValues), values are compared directly rather
/// than through a term dictionary, making this a good fit for high-cardinality fields where a
/// dictionary would be pure overhead. Documents are ordered by the unsigned byte order of their sort
/// key (<c>BytesRef.CompareTo</c>), optionally reversed, with missing values sorted first or last
/// via <see cref="SortField.StringFirst"/> / <see cref="SortField.StringLast"/> (first by default).
/// </para>
/// <para>
/// By default the sort key is the stored value. A subclass may override <c>GetSortKeyDocValues(LeafReader)</c> to derive an order-preserving key from the stored bytes and/or
/// other doc-values fields of the segment (for example to select the minimum of a multi-valued
/// field). Such a subclass must register a <see cref="SortFieldProvider"/> via SPI so the sort can be read
/// back and used on merge.
/// </para>
/// <para>
/// This field can also sort search results, comparing values with a linear scan of the binary doc
/// values (without the skipping optimizations available to numeric or <c>SORTED</c> fields).
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BinarySortField : SortField
{
    private readonly string providerName;
    /// <summary>
    /// Creates a sort, possibly in reverse, by the unsigned byte order of the field's value.
    /// </summary>
    /// <param name = "field">Name of field to sort by. Must not be null.</param>
    /// <param name = "reverse">True if natural order should be reversed.</param>
    public BinarySortField(string field, bool reverse) : this(field, reverse, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, by the unsigned byte order of the field's value, with the
    /// given handling of missing values.
    /// </summary>
    /// <param name="field">Name of field to sort by. Must not be null.</param>
    /// <param name="reverse">True if natural order should be reversed.</param>
    /// <param name="missingValue"><see cref="Lucene.Search.SortField.StringFirst"/>, <see cref="Lucene.Search.SortField.StringLast"/>, or <c>null</c> (missing first).</param>
    public BinarySortField(string field, bool reverse, object missingValue) : this(field, reverse, missingValue, Provider.ProviderName)
    {
    }

    /// <summary>
    /// <para>
    /// Creates a sort for a subclass that overrides <see cref="GetSortKeyDocValues(LeafReader)"/>.
    /// </para>
    /// <para>
    /// The subclass must supply the name of a dedicated <see cref="SortFieldProvider"/> (registered via
    /// SPI) whose <c>SortFieldProvider.ReadSortField</c> reconstructs the subclass, so that the same
    /// sort-key derivation is used when the index sort is read back and on merge.
    /// </para>
    /// </summary>
    /// <param name="field">Name of field to sort by. Must not be null.</param>
    /// <param name="reverse">True if natural order should be reversed.</param>
    /// <param name="missingValue"><see cref="Lucene.Search.SortField.StringFirst"/>, <see cref="Lucene.Search.SortField.StringLast"/>, or <c>null</c>.</param>
    /// <param name="providerName">the SPI name of the companion <see cref="SortFieldProvider"/>.</param>
    protected BinarySortField(string field, bool reverse, object missingValue, string providerName) : base(field, SortFieldType.Custom, reverse, missingValue)
    {
        if (missingValue != null && missingValue != StringFirst && missingValue != StringLast)
        {
            throw new ArgumentException("missing value for BinarySortField must be null, STRING_FIRST or STRING_LAST");
        }

        if (providerName == null)
        {
            throw new NullReferenceException("providerName must not be null");
        }

        this.providerName = providerName;
    }

    /// <summary>
    /// A SortFieldProvider for this sort
    /// </summary>
    public new sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this provider is registered under
        /// </summary>
        public static readonly string ProviderName = "BinarySortField";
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
            int missingValue = @in.ReadInt();
            if (missingValue == 1)
            {
                return new BinarySortField(field, reverse, SortField.StringFirst);
            }
            else if (missingValue == 2)
            {
                return new BinarySortField(field, reverse, SortField.StringLast);
            }

            return new BinarySortField(field, reverse);
        }

        public override void WriteSortField(SortField sf, DataOutput @out)
        {
            if (Asserts.Enabled && !(sf is BinarySortField))
                throw new InvalidOperationException("sfisBinarySortField");
            ((BinarySortField)sf).Serialize(@out);
        }
    }

    private void Serialize(DataOutput @out)
    {
        @out.WriteString(GetField());
        @out.WriteInt(reverse ? 1 : 0);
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
    /// <para>
    /// Returns the per-document sort key, as a <see cref="BinaryDocValues"/> whose <c>BinaryDocValues.BinaryValue()</c> is the bytes to sort on. The default returns the field's values
    /// unchanged; override to derive a key from the stored bytes and/or other doc-values fields of the
    /// segment.
    /// </para>
    /// <para>
    /// Values are read in increasing docID order; advance any underlying doc values with <see cref="DocIdSetIterator.NextDoc()"/> only, since at flush time the in-memory doc values do not support
    /// <c>advanceExact</c>. The returned key has the same lifetime as <c>BinaryDocValues.BinaryValue()</c> (valid until the next call) and need not be a copy.
    /// </para>
    /// </summary>
    protected virtual BinaryDocValues GetSortKeyDocValues(LeafReader reader)
    {
        return DocValues.GetBinary(reader, GetField());
    }

    /// <summary>
    /// Unsigned byte order comparator that treats a <c>null</c> argument as a missing value.
    /// </summary>
    private IComparer<BytesRef> Comparator()
    {
        bool missingLast = missingValue == SortField.StringLast;
        return WrapperUtils.Create<BytesRef>((a, b) =>
        {
            if (a == null || b == null)
            {
                if (a == b)
                {
                    return 0;
                }

                int c = (a == null) ? -1 : 1;
                return missingLast ? -c : c;
            }

            return a.CompareTo(b);
        });
    }

    public override IIndexSorter GetIndexSorter()
    {
        return new IIndexSorter.BinarySorter(providerName, reverse, Comparator(), (v) => this.GetSortKeyDocValues(v));
    }

    public override FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        return new AnonymousTermValComparator(numHits, GetField(), missingValue == SortField.StringLast, this);
    }

    private sealed class AnonymousTermValComparator : FieldComparator.TermValComparator
    {
        protected override BinaryDocValues GetBinaryDocValues(LeafReaderContext context, string field)
        {
            return this.pclass.GetSortKeyDocValues(context.Reader());
        }

        private readonly BinarySortField pclass;
        public AnonymousTermValComparator(int numHits, string arg1, bool arg2, BinarySortField pclass) : base(numHits, arg1, arg2)
        {
            this.pclass = pclass;
        }
    }

    public override int GetHashCode()
    {
        return 31 * base.GetHashCode() + providerName.GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
        {
            return true;
        }

        if (!base.Equals(obj))
        {
            return false;
        }

        if ((this as Object).GetType() != obj.GetType())
        {
            return false;
        }

        BinarySortField other = (BinarySortField)obj;
        return providerName.Equals(other.providerName);
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("<binary: \"").Append(GetField()).Append("\">");
        if (GetReverse())
        {
            buffer.Append('!');
        }

        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        return buffer.ToString();
    }
}
