using System.Text;
using Lucene.Index;
using Lucene.Search.Comparators;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Stores information about how to sort documents by terms in an individual field. Fields must be
/// indexed in order to sort by them.
/// </para>
/// <para>
/// Sorting on a numeric field that is indexed with both doc values and points may use an
/// optimization to skip non-competitive documents. This optimization relies on the assumption that
/// the same data is stored in these points and doc values.
/// </para>
/// <para>
/// Sorting on a SORTED(_SET) field that is indexed with both doc values and term index may use an
/// optimization to skip non-competitive documents. This optimization relies on the assumption that
/// the same data is stored in these term index and doc values.
/// </para>
/// <para>
/// Created: Feb 11, 2004 1:25:29 PM
/// </para>
/// </summary>
/// <remarks>Since: lucene 1.4</remarks>
/// <seealso cref="Sort"/>
public class SortField : IEquatable<object>
{
    /// <summary>
    /// Represents sorting by document score (relevance).
    /// </summary>
    public static readonly SortField FieldScore = new SortField(null, SortFieldType.Score);
    /// <summary>
    /// Represents sorting by document number (index order).
    /// </summary>
    public static readonly SortField FieldDoc = new SortField(null, SortFieldType.Doc);
    private readonly string field;
    // defaults to determining type dynamically
    private readonly SortFieldType type;
    // defaults to natural order
    protected internal readonly bool reverse;
    // Used for CUSTOM sort
    private IFieldComparatorSource comparatorSource;
    // Used for 'sortMissingFirst/Last'
    protected readonly object missingValue;
    /// <summary>
    /// Creates a sort by terms in the given field with the type of term values explicitly given.
    /// </summary>
    /// <param name="field">Name of field to sort by. Can be <c>null</c> if <c>type</c> is SCORE
    ///     or DOC.</param>
    /// <param name="type">Type of values in the terms.</param>
    public SortField(string field, SortFieldType type) : this(field, type, false, null)
    {
    }

    /// <summary>
    /// Creates a sort by terms in the given field with the type of term values explicitly given.
    /// </summary>
    /// <param name="field">Name of field to sort by. Can be <c>null</c> if <c>type</c> is SCORE
    ///     or DOC.</param>
    /// <param name="type">Type of values in the terms.</param>
    public SortField(string field, SortFieldType type, bool reverse) : this(field, type, reverse, null)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, by terms in the given field with the type of term values
    /// explicitly given.
    /// </summary>
    /// <param name="field">Name of field to sort by. Can be <c>null</c> if <c>type</c> is SCORE
    ///     or DOC.</param>
    /// <param name="type">Type of values in the terms.</param>
    /// <param name="reverse">True if natural order should be reversed.</param>
    public SortField(string field, SortFieldType type, bool reverse, object missingValue)
    {
        this.field = field;
        this.type = type;
        this.reverse = reverse;
        this.missingValue = missingValue;
        ValidateField(field, type, missingValue);
    }

    /// <summary>
    /// Creates a sort with a custom comparison function.
    /// </summary>
    /// <param name="field">Name of field to sort by; cannot be <c>null</c>.</param>
    /// <param name="comparator">Returns a comparator for sorting hits.</param>
    public SortField(string field, IFieldComparatorSource comparator) : this(field, comparator, false)
    {
    }

    /// <summary>
    /// Creates a sort, possibly in reverse, with a custom comparison function.
    /// </summary>
    /// <param name="field">Name of field to sort by; cannot be <c>null</c>.</param>
    /// <param name="comparator">Returns a comparator for sorting hits.</param>
    /// <param name="reverse">True if natural order should be reversed.</param>
    public SortField(string field, IFieldComparatorSource comparator, bool reverse)
    {
        this.field = field;
        this.type = SortFieldType.Custom;
        this.reverse = reverse;
        this.comparatorSource = comparator;
        // missingValue factored into comparator source
        this.missingValue = null;
        ValidateField(field, type, null);
    }

    /// <summary>
    /// Copies the state of an existing SortField without validating it.
    /// </summary>
    internal SortField(string field, SortFieldType type, bool reverse, object missingValue, IFieldComparatorSource comparatorSource)
    {
        this.field = field;
        this.type = type;
        this.reverse = reverse;
        this.missingValue = missingValue;
        this.comparatorSource = comparatorSource;
    }

    /// <summary>
    /// <para>
    /// Returns a SortField that sorts like <c>sortField</c> but never uses indexed data (points,
    /// terms or doc-values skippers) to skip non-competitive documents.
    /// </para>
    /// <para>
    /// Pruning is enabled by default. Its requirements include that the same data is indexed with
    /// points or terms and with doc values, and that the SortField type matches the way the field was
    /// indexed. Use this to disable it where those requirements can't be met. Early termination when
    /// the sort is a prefix of the index sort is not affected.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static SortField WithoutPruning(SortField sortField)
    {
        return sortField is NonPruningSortField ? sortField : new NonPruningSortField(sortField);
    }

    /// <summary>
    /// A SortFieldProvider for field sorts
    /// </summary>
    public sealed class Provider : SortFieldProvider
    {
        /// <summary>
        /// The name this Provider is registered under
        /// </summary>
        public static readonly string ProviderName = "SortField";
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
            if (@in.ReadInt() == 1)
            {
                // missing object
                switch (type)
                {
                    case SortFieldType.String:
                        int missingString = @in.ReadInt();
                        if (missingString == 1)
                        {
                            return new SortField(field, type, reverse, StringFirst);
                        }
                        else
                        {
                            return new SortField(field, type, reverse, StringLast);
                        }

                    case SortFieldType.Int:
                        return new SortField(field, type, reverse, @in.ReadInt());
                    case SortFieldType.Long:
                        return new SortField(field, type, reverse, @in.ReadLong());
                    case SortFieldType.Float:
                        return new SortField(field, type, reverse, NumericUtils.SortableIntToFloat(@in.ReadInt()));
                    case SortFieldType.Double:
                        return new SortField(field, type, reverse, NumericUtils.SortableLongToDouble(@in.ReadLong()));
                    case SortFieldType.Custom:
                    case SortFieldType.Doc:
                    case SortFieldType.Rewriteable:
                    case SortFieldType.StringVal:
                    case SortFieldType.Score:
                    default:
                        throw new ArgumentException("Cannot deserialize sort of type " + type.Name());
                }
            }

            return new SortField(field, type, reverse, null);
        }

        public override void WriteSortField(SortField sf, DataOutput @out)
        {
            sf.Serialize(@out);
        }
    }

    protected static SortFieldType ReadType(DataInput @in)
    {
        string type = @in.ReadString();
        try
        {
            return EnumUtils.ValueOf<SortFieldType>(type);
        }
        catch (ArgumentException e)
        {
            throw new ArgumentException("Can't deserialize SortField - unknown type " + type, e);
        }
    }

    private void Serialize(DataOutput @out)
    {
        @out.WriteString(field);
        @out.WriteString(type.Name());
        @out.WriteInt(reverse ? 1 : 0);
        if (missingValue == null)
        {
            @out.WriteInt(0);
        }
        else
        {
            @out.WriteInt(1);
            switch (type)
            {
                case SortFieldType.String:
                    if (missingValue == StringLast)
                    {
                        @out.WriteInt(0);
                    }
                    else if (missingValue == StringFirst)
                    {
                        @out.WriteInt(1);
                    }
                    else
                    {
                        throw new ArgumentException("Cannot serialize missing value of " + missingValue + " for type STRING");
                    }

                    break;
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
                default:
                    throw new ArgumentException("Cannot serialize SortField of type " + type.Name());
            }
        }
    }

    /// <summary>
    /// Pass this as a missingValue constructor parameter to have missing string values sort first.
    /// </summary>
    public static readonly object StringFirst = new Anonymousobject();
    private sealed class Anonymousobject : object
    {
        public override string ToString()
        {
            return "SortField.STRING_FIRST";
        }
    }

    /// <summary>
    /// Pass this as a missingValue constructor parameter to have missing string values sort last.
    /// </summary>
    public static readonly object StringLast = new Anonymousobject1();
    private sealed class Anonymousobject1 : object
    {
        public override string ToString()
        {
            return "SortField.STRING_LAST";
        }
    }

    /// <summary>
    /// Return the value to use for documents that don't have a value. A value of <c>null</c>
    /// indicates that default should be used.
    /// </summary>
    public virtual object GetMissingValue()
    {
        return missingValue;
    }

    // Sets field & type, and ensures field is not NULL unless
    // type is SCORE or DOC
    private void ValidateField(string field, SortFieldType type, object missingValue)
    {
        if (field == null)
        {
            if (type != SortFieldType.Score && type != SortFieldType.Doc)
            {
                throw new ArgumentException("field can only be null when type is SCORE or DOC");
            }
        }

        if (type == SortFieldType.String)
        {
            if (missingValue != null && missingValue != StringFirst && missingValue != StringLast)
            {
                throw new ArgumentException("For Type.STRING, missing value must be either STRING_FIRST or STRING_LAST");
            }
        }
    }

    /// <summary>
    /// Returns the name of the field. Could return <c>null</c> if the sort is by SCORE or DOC.
    /// </summary>
    /// <returns>Name of field, possibly <c>null</c>.</returns>
    public virtual string GetField()
    {
        return field;
    }

    /// <summary>
    /// Returns the type of contents in the field.
    /// </summary>
    /// <returns>One of the constants SCORE, DOC, STRING, INT or FLOAT.</returns>
    public new virtual SortFieldType GetType()
    {
        return type;
    }

    /// <summary>
    /// Returns whether the sort should be reversed.
    /// </summary>
    /// <returns>True if natural order should be reversed.</returns>
    public virtual bool GetReverse()
    {
        return reverse;
    }

    /// <summary>
    /// Returns the <see cref="IFieldComparatorSource"/> used for custom sorting
    /// </summary>
    public virtual IFieldComparatorSource GetComparatorSource()
    {
        return comparatorSource;
    }

    public override string ToString()
    {
        StringBuilder buffer = new StringBuilder();
        switch (type)
        {
            case SortFieldType.Score:
                buffer.Append("<score>");
                break;
            case SortFieldType.Doc:
                buffer.Append("<doc>");
                break;
            case SortFieldType.String:
                buffer.Append("<string" + ": \"").Append(field).Append("\">");
                break;
            case SortFieldType.StringVal:
                buffer.Append("<string_val" + ": \"").Append(field).Append("\">");
                break;
            case SortFieldType.Int:
                buffer.Append("<int" + ": \"").Append(field).Append("\">");
                break;
            case SortFieldType.Long:
                buffer.Append("<long: \"").Append(field).Append("\">");
                break;
            case SortFieldType.Float:
                buffer.Append("<float" + ": \"").Append(field).Append("\">");
                break;
            case SortFieldType.Double:
                buffer.Append("<double" + ": \"").Append(field).Append("\">");
                break;
            case SortFieldType.Custom:
                buffer.Append("<custom:\"").Append(field).Append("\": ").Append(comparatorSource).Append('>');
                break;
            case SortFieldType.Rewriteable:
                buffer.Append("<rewriteable: \"").Append(field).Append("\">");
                break;
            default:
                buffer.Append("<???: \"").Append(field).Append("\">");
                break;
        }

        if (reverse)
            buffer.Append('!');
        if (missingValue != null)
        {
            buffer.Append(" missingValue=");
            buffer.Append(missingValue);
        }

        return buffer.ToString();
    }

    /// <summary>
    /// Returns true if <c>o</c> is equal to this. If a <see cref="IFieldComparatorSource"/> was
    /// provided, it must properly implement equals (unless a singleton is always used).
    /// </summary>
    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is SortField other) || o is NonPruningSortField)
        {
            // NonPruningSortField is never equal to a plain SortField, which keeps equals symmetric
            return false;
        }

        return (Objects.Equals(other.field, this.field) && other.type == this.type && other.reverse == this.reverse && Objects.Equals(this.comparatorSource, other.comparatorSource) && Objects.Equals(this.missingValue, other.missingValue));
    }

    /// <summary>
    /// Returns a hash code for this <see cref="Lucene.Search.SortField"/> instance. If a <see cref="IFieldComparatorSource"/> was
    /// provided, it must properly implement hashCode (unless a singleton is always used).
    /// </summary>
    public override int GetHashCode()
    {
        return Objects.Hash(field, type, reverse, comparatorSource, missingValue);
    }

    /// <summary>
    /// Returns the <c>FieldComparator</c> to use for sorting.
    /// </summary>
    /// <param name="numHits">number of top hits the queue will store</param>
    /// <param name="pruning">controls how can the comparator to skip documents via <c>LeafFieldComparator.CompetitiveIterator()</c></param>
    /// <returns><c>FieldComparator</c> to use when sorting</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual FieldComparator GetComparator(int numHits, Pruning pruning)
    {
        FieldComparator fieldComparator;
        switch (type)
        {
            case SortFieldType.Score:
                fieldComparator = new FieldComparator.RelevanceComparator(numHits);
                break;
            case SortFieldType.Doc:
                fieldComparator = new DocComparator(numHits, reverse, pruning);
                break;
            case SortFieldType.Int:
                fieldComparator = new IntComparator(numHits, field, (int?)missingValue, reverse, pruning);
                break;
            case SortFieldType.Float:
                fieldComparator = new Lucene.Search.Comparators.FloatComparator(numHits, field, (float?)missingValue, reverse, pruning);
                break;
            case SortFieldType.Long:
                fieldComparator = new LongComparator(numHits, field, (long?)missingValue, reverse, pruning);
                break;
            case SortFieldType.Double:
                fieldComparator = new DoubleComparator(numHits, field, (double?)missingValue, reverse, pruning);
                break;
            case SortFieldType.Custom:
                if (Asserts.Enabled && !(comparatorSource != null))
                    throw new InvalidOperationException("comparatorSource!=null");
                fieldComparator = comparatorSource.NewComparator(field, numHits, pruning, reverse);
                break;
            case SortFieldType.String:
                fieldComparator = new TermOrdValComparator(numHits, field, missingValue == StringLast, reverse, pruning);
                break;
            case SortFieldType.StringVal:
                fieldComparator = new FieldComparator.TermValComparator(numHits, field, missingValue == StringLast);
                break;
            case SortFieldType.Rewriteable:
                throw new InvalidOperationException("SortField needs to be rewritten through Sort.rewrite(..) and SortField.rewrite(..)");
            default:
                throw new InvalidOperationException("Illegal sort type: " + type.Name());
        }

        return fieldComparator;
    }

    /// <summary>
    /// Rewrites this SortField, returning a new SortField if a change is made. Subclasses should
    /// override this define their rewriting behavior when this SortField is of type <see cref="Lucene.Search.SortFieldType.Rewriteable"/>
    /// </summary>
    /// <param name="searcher">IndexSearcher to use during rewriting</param>
    /// <returns>New rewritten SortField, or <c>this</c> if nothing has changed.</returns>
    /// <exception cref="IOException">Can be thrown by the rewriting</exception>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual SortField Rewrite(IndexSearcher searcher)
    {
        return this;
    }

    /// <summary>
    /// Whether the relevance score is needed to sort documents.
    /// </summary>
    public virtual bool NeedsScores()
    {
        return type == SortFieldType.Score;
    }

    /// <summary>
    /// <para>
    /// Returns an <see cref="IIndexSorter"/> used for sorting index segments by this SortField.
    /// </para>
    /// <para>
    /// If the SortField cannot be used for index sorting (for example, if it uses scores or other
    /// query-dependent values) then this method should return <c>null</c>
    /// </para>
    /// <para>
    /// SortFields that implement this method should also implement a companion <see cref="SortFieldProvider"/> to serialize and deserialize the sort in index segment headers
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual IIndexSorter GetIndexSorter()
    {
        switch (type)
        {
            case SortFieldType.String:
                return new IIndexSorter.StringSorter(Provider.ProviderName, missingValue, reverse, (reader) => DocValues.GetSorted(reader, field));
            case SortFieldType.Int:
                return new IIndexSorter.IntSorter(Provider.ProviderName, (int?)missingValue, reverse, (reader) => DocValues.GetNumeric(reader, field));
            case SortFieldType.Long:
                return new IIndexSorter.LongSorter(Provider.ProviderName, (long?)missingValue, reverse, (reader) => DocValues.GetNumeric(reader, field));
            case SortFieldType.Double:
                return new IIndexSorter.DoubleSorter(Provider.ProviderName, (double?)missingValue, reverse, (reader) => DocValues.GetNumeric(reader, field));
            case SortFieldType.Float:
                return new IIndexSorter.FloatSorter(Provider.ProviderName, (float?)missingValue, reverse, (reader) => DocValues.GetNumeric(reader, field));
            case SortFieldType.Custom:
            case SortFieldType.Doc:
            case SortFieldType.Rewriteable:
            case SortFieldType.StringVal:
            case SortFieldType.Score:
            default:
                return null;
        }
    }
}

/// <summary>
/// Specifies the type of the terms to be sorted, or special types such as CUSTOM
/// </summary>
public enum SortFieldType
{
    /// <summary>
    /// Sort by document score (relevance). Sort values are Float and higher values are at the front.
    /// </summary>
    Score,
    /// <summary>
    /// Sort by document number (index order). Sort values are Integer and lower values are at the
    /// front.
    /// </summary>
    Doc,
    /// <summary>
    /// Sort using term values as Strings. Sort values are String and lower values are at the front.
    /// </summary>
    String,
    /// <summary>
    /// Sort using term values as encoded Integers. Sort values are Integer and lower values are at
    /// the front. Fields must either be not indexed, or indexed with <see cref="Lucene.Documents.IntPoint"/>.
    /// </summary>
    Int,
    /// <summary>
    /// Sort using term values as encoded Floats. Sort values are Float and lower values are at the
    /// front. Fields must either be not indexed, or indexed with <see cref="Lucene.Documents.FloatPoint"/>.
    /// </summary>
    Float,
    /// <summary>
    /// Sort using term values as encoded Longs. Sort values are Long and lower values are at the
    /// front. Fields must either be not indexed, or indexed with <see cref="Lucene.Documents.LongPoint"/>.
    /// </summary>
    Long,
    /// <summary>
    /// Sort using term values as encoded Doubles. Sort values are Double and lower values are at the
    /// front. Fields must either be not indexed, or indexed with <see cref="Lucene.Documents.DoublePoint"/>.
    /// </summary>
    Double,
    /// <summary>
    /// Sort using a custom Comparator. Sort values are any Comparable and sorting is done according
    /// to natural order.
    /// </summary>
    Custom,
    /// <summary>
    /// Sort using term values as Strings, but comparing by value (using String.compareTo) for all
    /// comparisons. This is typically slower than <see cref="String"/>, which uses ordinals to do the
    /// sorting.
    /// </summary>
    StringVal,
    /// <summary>
    /// Force rewriting of SortField using <see cref="SortField.Rewrite(IndexSearcher)"/> before it can be
    /// used for sorting
    /// </summary>
    Rewriteable
}
