using System.Text;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An per-document location field.
/// </para>
/// <para>
/// Sorting by distance is efficient. Multiple values for the same field in one document is
/// allowed.
/// </para>
/// <para>
/// This field defines static factory methods for common operations:
/// </para>
/// <list type="bullet">
/// <item><description>newSlowBoxQuery() for matching points within a bounding box.</description></item>
/// <item><description>newSlowDistanceQuery() for matching points within a specified
///       distance.</description></item>
/// <item><description>newSlowPolygonQuery() for matching points within an arbitrary
///       polygon.</description></item>
/// <item><description>newSlowGeometryQuery() for matching points within an
///       arbitrary geometry.</description></item>
/// <item><description>newDistanceSort() for ordering documents by distance from a
///       specified location.</description></item>
/// </list>
/// <para>
/// If you also need query operations, you should add a separate <see cref="XYPointField"/> instance. If
/// you also need to store the value, you should add a separate <see cref="StoredField"/> instance.
/// </para>
/// </summary>
/// <seealso cref="XYPointField"/>
public class XYDocValuesField : Field
{
    /// <summary>
    /// <para>
    /// Type for a XYDocValuesField
    /// </para>
    /// <para>
    /// Each value stores a 64-bit long where the upper 32 bits are the encoded x value, and the
    /// lower 32 bits are the encoded y value.
    /// </para>
    /// </summary>
    /// <remarks>@seelucene.geo.XYEncodingUtils#decode(int)</remarks>
    public static readonly FieldType Type = new FieldType();
    static XYDocValuesField()
    {
        Type.SetDocValuesType(DocValuesType.SortedNumeric);
        Type.Freeze();
    }

    /// <summary>
    /// Creates a new XYDocValuesField with the specified x and y
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="x">x value.</param>
    /// <param name="y">y values.</param>
    /// <exception cref="ArgumentException">if the field name is null or x or y are infinite or NaN.</exception>
    public XYDocValuesField(string name, float x, float y) : base(name, Type)
    {
        SetLocationValue(x, y);
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    /// <param name="x">x value.</param>
    /// <param name="y">y value.</param>
    /// <exception cref="ArgumentException">if x or y are infinite or NaN.</exception>
    public virtual void SetLocationValue(float x, float y)
    {
        int xEncoded = XYEncodingUtils.Encode(x);
        int yEncoded = XYEncodingUtils.Encode(y);
        fieldsData = (long)((((long)xEncoded) << 32) | (yEncoded & 0xFFFFFFFFL));
    }

    /// <summary>
    /// helper: checks a fieldinfo and throws exception if its definitely not a XYDocValuesField
    /// </summary>
    internal static void CheckCompatible(FieldInfo fieldInfo)
    {
        // dv properties could be "unset", if you e.g. used only StoredField with this same name in the
        // segment.
        if (fieldInfo.GetDocValuesType() != DocValuesType.None && fieldInfo.GetDocValuesType() != Type.DocValuesType())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with docValuesType=" + fieldInfo.GetDocValuesType().Name() + " but this type has docValuesType=" + Type.DocValuesType().Name() + ", is the field really a XYDocValuesField?");
        }
    }

    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(GetType().GetSimpleName());
        result.Append(" <");
        result.Append(name);
        result.Append(':');
        long currentValue = (long)fieldsData;
        result.Append(JavaText.Format(XYEncodingUtils.Decode((int)(currentValue >> 32))));
        result.Append(',');
        result.Append(JavaText.Format(XYEncodingUtils.Decode((int)(currentValue & 0xFFFFFFFF))));
        result.Append('>');
        return result.ToString();
    }

    /// <summary>
    /// <para>
    /// Creates a SortField for sorting by distance from a location.
    /// </para>
    /// <para>
    /// This sort orders documents by ascending distance from the location. The value returned in
    /// <see cref="FieldDoc"/> for the hits contains a Double instance with the distance in meters.
    /// </para>
    /// <para>
    /// If a document is missing the field, then by default it is treated as having <c>double.PositiveInfinity</c> distance (missing values sort last).
    /// </para>
    /// <para>
    /// If a document contains multiple values for the field, the <i>closest</i> distance to the
    /// location is used.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="x">x at the center.</param>
    /// <param name="y">y at the center.</param>
    /// <returns>SortField ordering documents by distance</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null or location has invalid coordinates.</exception>
    public static SortField NewDistanceSort(string field, float x, float y)
    {
        return new XYPointSortField(field, x, y);
    }

    /// <summary>
    /// Create a query for matching a bounding box using doc values. This query is usually slow as it
    /// does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a
    /// <see cref="XYPointField.NewBoxQuery"/>.
    /// </summary>
    public static Query NewSlowBoxQuery(string field, float minX, float maxX, float minY, float maxY)
    {
        XYRectangle rectangle = new XYRectangle(minX, maxX, minY, maxY);
        return new XYDocValuesPointInGeometryQuery(field, rectangle);
    }

    /// <summary>
    /// Create a query for matching points within the specified distance of the supplied location. This
    /// query is usually slow as it does not use an index structure and needs to verify documents
    /// one-by-one in order to know whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a <see cref="XYPointField.NewDistanceQuery"/>.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="x">x at the center.</param>
    /// <param name="y">y at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name="radius">maximum distance from the center in cartesian distance: must be non-negative and
    ///     finite.</param>
    /// <returns>query matching points within this distance</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, location has invalid coordinates, or
    ///     radius is invalid.</exception>
    public static Query NewSlowDistanceQuery(string field, float x, float y, float radius)
    {
        XYCircle circle = new XYCircle(x, y, radius);
        return new XYDocValuesPointInGeometryQuery(field, circle);
    }

    /// <summary>
    /// Create a query for matching points within the supplied polygons. This query is usually slow as
    /// it does not use an index structure and needs to verify documents one-by-one in order to know
    /// whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a
    /// <see cref="XYPointField.NewPolygonQuery(string, XYPolygon[])"/>.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="polygons">array of polygons. must not be null or empty.</param>
    /// <returns>query matching points within the given polygons.</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null or polygons is empty or contain a
    ///     null polygon.</exception>
    public static Query NewSlowPolygonQuery(string field, params XYPolygon[] polygons)
    {
        return NewSlowGeometryQuery(field, polygons);
    }

    /// <summary>
    /// Create a query for matching points within the supplied geometries. XYLine geometries are not
    /// supported. This query is usually slow as it does not use an index structure and needs to verify
    /// documents one-by-one in order to know whether they match. It is best used wrapped in an <see cref="IndexOrDocValuesQuery"/> alongside a <see cref="XYPointField.NewGeometryQuery(string, XYGeometry[])"/>.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="geometries">array of XY geometries. must not be null or empty.</param>
    /// <returns>query matching points within the given geometries.</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>polygons</c> is null, empty or
    ///     contains a null or XYLine geometry.</exception>
    public static Query NewSlowGeometryQuery(string field, params XYGeometry[] geometries)
    {
        return new XYDocValuesPointInGeometryQuery(field, geometries);
    }
}
