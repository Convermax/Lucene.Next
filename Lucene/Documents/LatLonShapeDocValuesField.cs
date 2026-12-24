using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

public sealed class LatLonShapeDocValuesField : ShapeDocValuesField
{
    /// <summary>
    /// constructs a {@code LatLonShapeDocValueField} from a pre-tessellated geometry
    /// </summary>
    internal LatLonShapeDocValuesField(string name, IList<ShapeField.DecodedTriangle> tessellation) : base(name, new LatLonShapeDocValues(tessellation))
    {
    }

    /// <summary>
    /// Creates a {@code LatLonShapeDocValueField} from a given serialized value
    /// </summary>
    internal LatLonShapeDocValuesField(string name, BytesRef binaryValue) : base(name, new LatLonShapeDocValues(binaryValue))
    {
    }

    /// <summary>
    /// retrieves the centroid location for the geometry
    /// </summary>
    public override Point GetCentroid()
    {
        return (Point)(shapeDocValues.GetCentroid());
    }

    /// <summary>
    /// retrieves the bounding box for the geometry
    /// </summary>
    public override Rectangle GetBoundingBox()
    {
        return (Rectangle)(shapeDocValues.GetBoundingBox());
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
