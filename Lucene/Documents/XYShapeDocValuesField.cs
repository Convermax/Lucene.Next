using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Concrete implementation of a <see cref="ShapeDocValuesField"/> for cartesian geometries.
/// </para>
/// <para>
/// This field should be instantiated through <see cref="XYShape.CreateDocValueField(string, XYLine)"/>
/// </para>
/// <list type="bullet">
/// <item><description><see cref="XYShape.CreateDocValueField(string, XYPolygon)"/> for indexing a cartesian polygon doc
///       value field.</description></item>
/// <item><description><see cref="XYShape.CreateDocValueField(string, XYLine)"/> for indexing a cartesian linestring doc
///       value.</description></item>
/// <item><description><see cref="XYShape.CreateDocValueField(string, float, float)"/> for indexing a x, y cartesian
///       point doc value.</description></item>
/// <item><description><see cref="XYShape.CreateDocValueField(string, XYLine)"/> for indexing a cartesian doc value from a
///       precomputed tessellation.</description></item>
/// <item><description><see cref="XYShape.CreateDocValueField(string, BytesRef)"/> for indexing a cartesian doc value
///       from existing encoding.</description></item>
/// </list>
/// <para>
/// <b>WARNING</b>: Like <see cref="LatLonPoint"/>, vertex values are indexed with some loss of precision
/// from the original <c>double</c> values.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="Lucene.Index.PointValues"/>
/// <seealso cref="XYDocValuesField"/>
public sealed class XYShapeDocValuesField : ShapeDocValuesField
{
    /// <summary>
    /// constructs a <c>XYShapeDocValueField</c> from a pre-tessellated geometry
    /// </summary>
    internal XYShapeDocValuesField(string name, IList<ShapeField.DecodedTriangle> tessellation) : base(name, new XYShapeDocValues(tessellation))
    {
    }

    /// <summary>
    /// Creates a <c>XYShapeDocValueField</c> from a given serialized value
    /// </summary>
    internal XYShapeDocValuesField(string name, BytesRef binaryValue) : base(name, new XYShapeDocValues(binaryValue))
    {
    }

    /// <summary>
    /// retrieves the centroid location for the geometry
    /// </summary>
    public override XYPoint GetCentroid()
    {
        return (XYPoint)shapeDocValues.GetCentroid();
    }

    public override XYRectangle GetBoundingBox()
    {
        return (XYRectangle)shapeDocValues.GetBoundingBox();
    }

    protected override double DecodeX(int encoded)
    {
        return XYEncodingUtils.Decode(encoded);
    }

    protected override double DecodeY(int encoded)
    {
        return XYEncodingUtils.Decode(encoded);
    }
}
