using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Concrete implementation of a <see cref="ShapeDocValuesField"/> for geographic geometries.
/// </para>
/// <para>
/// This field should be instantiated through <see cref="LatLonShape.CreateDocValueField(string, Line)"/>
/// </para>
/// <list type="bullet">
/// <item><description><see cref="LatLonShape.CreateDocValueField(string, Polygon)"/> for indexing a geographic polygon
///       doc value field.</description></item>
/// <item><description><see cref="LatLonShape.CreateDocValueField(string, Line)"/> for indexing a geographic linestring
///       doc value.</description></item>
/// <item><description><see cref="LatLonShape.CreateDocValueField(string, double, double)"/> for indexing a lat, lon
///       geographic point doc value.</description></item>
/// <item><description><see cref="LatLonShape.CreateDocValueField(string, Line)"/> for indexing a geographic doc value
///       from a precomputed tessellation.</description></item>
/// <item><description><see cref="LatLonShape.CreateDocValueField(string, BytesRef)"/> for indexing a geographic doc
///       value from existing encoding.</description></item>
/// </list>
/// <para>
/// <b>WARNING</b>: Like <see cref="LatLonShape"/>, vertex values are indexed with some loss of precision
/// from the original <c>double</c> values.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="Lucene.Index.PointValues"/>
/// <seealso cref="LatLonDocValuesField"/>
public sealed class LatLonShapeDocValuesField : ShapeDocValuesField
{
    /// <summary>
    /// constructs a <c>LatLonShapeDocValueField</c> from a pre-tessellated geometry
    /// </summary>
    internal LatLonShapeDocValuesField(string name, IList<ShapeField.DecodedTriangle> tessellation) : base(name, new LatLonShapeDocValues(tessellation))
    {
    }

    /// <summary>
    /// Creates a <c>LatLonShapeDocValueField</c> from a given serialized value
    /// </summary>
    internal LatLonShapeDocValuesField(string name, BytesRef binaryValue) : base(name, new LatLonShapeDocValues(binaryValue))
    {
    }

    /// <summary>
    /// retrieves the centroid location for the geometry
    /// </summary>
    public override Point GetCentroid()
    {
        return (Point)shapeDocValues.GetCentroid();
    }

    /// <summary>
    /// retrieves the bounding box for the geometry
    /// </summary>
    public override Rectangle GetBoundingBox()
    {
        return (Rectangle)shapeDocValues.GetBoundingBox();
    }

    protected override double DecodeX(int encoded)
    {
        return GeoEncodingUtils.DecodeLongitude(encoded);
    }

    protected override double DecodeY(int encoded)
    {
        return GeoEncodingUtils.DecodeLatitude(encoded);
    }
}
