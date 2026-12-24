using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Field that stores a set of per-document <see cref="BytesRef"/> values, indexed for
/// faceting,grouping,joining. Here's an example usage:
/// </para>
/// <code>
///   document.add(new SortedSetDocValuesField(name, new BytesRef("hello")));
///   document.add(new SortedSetDocValuesField(name, new BytesRef("world")));
/// </code>
/// <para>
/// If you also need to store the value, you should add a separate <see cref="StoredField"/> instance.
/// </para>
/// <para>
/// Each value can be at most 32766 bytes long.
/// </para>
/// </summary>
public class SortedSetDocValuesField : Field
{
    /// <summary>
    /// Type for sorted bytes DocValues
    /// </summary>
    public static readonly FieldType TYPE = new FieldType();
    private static readonly FieldType INDEXED_TYPE;
    static SortedSetDocValuesField()
    {
        TYPE.SetDocValuesType(DocValuesType.SORTED_SET);
        TYPE.Freeze();
        INDEXED_TYPE = new FieldType(TYPE);
        INDEXED_TYPE.SetDocValuesSkipIndexType(DocValuesSkipIndexType.RANGE);
        INDEXED_TYPE.Freeze();
    }

    /// <summary>
    /// Creates a new <see cref="Lucene.Documents.SortedSetDocValuesField"/> with the specified 64-bit long value that also
    /// creates a <see cref="Lucene.Documents.FieldType.DocValuesSkipIndexType()">skip index</see>.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="bytes">binary content</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public static SortedSetDocValuesField IndexedField(string name, BytesRef bytes)
    {
        return new SortedSetDocValuesField(name, bytes, INDEXED_TYPE);
    }

    /// <summary>
    /// Create a new sorted DocValues field.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="bytes">binary content</param>
    /// <exception cref="ArgumentException">if the field name is null</exception>
    public SortedSetDocValuesField(string name, BytesRef bytes) : this(name, bytes, TYPE)
    {
    }

    private SortedSetDocValuesField(string name, BytesRef bytes, FieldType fieldType) : base(name, fieldType)
    {
        fieldsData = bytes;
    }

    /// <summary>
    /// <para>
    /// Create a range query that matches all documents whose value is between <c>lowerValue</c> and
    /// <c>upperValue</c>.
    /// </para>
    /// <para>
    /// This query also works with fields that have indexed <see cref="SortedDocValuesField"/>s.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an <see cref="IndexOrDocValuesQuery"/>, alongside a range query that executes on points, such as
    /// <see cref="BinaryPoint.NewRangeQuery(string, byte[], byte[])"/>.
    /// </para>
    /// </summary>
    public static Query NewSlowRangeQuery(string field, BytesRef lowerValue, BytesRef upperValue, bool lowerInclusive, bool upperInclusive)
    {
        return new SortedSetDocValuesRangeQuery(field, lowerValue, upperValue, lowerInclusive, upperInclusive);
    }

    /// <summary>
    /// <para>
    /// Create a query for matching an exact <see cref="BytesRef"/> value.
    /// </para>
    /// <para>
    /// This query also works with fields that have indexed <see cref="SortedDocValuesField"/>s.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an <see cref="IndexOrDocValuesQuery"/>, alongside a range query that executes on points, such as
    /// <see cref="BinaryPoint.NewExactQuery"/>.
    /// </para>
    /// </summary>
    public static Query NewSlowExactQuery(string field, BytesRef value)
    {
        return NewSlowRangeQuery(field, value, value, true, true);
    }

    /// <summary>
    /// <para>
    /// Create a query matching any of the specified values.
    /// </para>
    /// <para>
    /// This query also works with fields that have indexed <see cref="SortedDocValuesField"/>s.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: Such queries cannot efficiently advance to the next match, which makes them
    /// slow if they are not ANDed with a selective query. As a consequence, they are best used wrapped
    /// in an <see cref="IndexOrDocValuesQuery"/>, alongside a set query that executes on postings, such as
    /// <see cref="TermInSetQuery"/>.
    /// </para>
    /// </summary>
    public static Query NewSlowSetQuery(string field, ICollection<BytesRef> values)
    {
        return new TermInSetQuery(MultiTermQuery.DOC_VALUES_REWRITE, field, values);
    }
}
