using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

public sealed class XYShapeDocValuesField : ShapeDocValuesField
{
    /// <summary>
    /// constructs a {@code XYShapeDocValueField} from a pre-tessellated geometry
    /// </summary>
    internal XYShapeDocValuesField(string name, IList<ShapeField.DecodedTriangle> tessellation) : base(name, new XYShapeDocValues(tessellation))
    {
    }

    /// <summary>
    /// Creates a {@code XYShapeDocValueField} from a given serialized value
    /// </summary>
    internal XYShapeDocValuesField(string name, BytesRef binaryValue) : base(name, new XYShapeDocValues(binaryValue))
    {
    }

    /// <summary>
    /// retrieves the centroid location for the geometry
    /// </summary>
    public override XYPoint GetCentroid()
    {
        return (XYPoint)(shapeDocValues.GetCentroid());
    }

    public override XYRectangle GetBoundingBox()
    {
        return (XYRectangle)(shapeDocValues.GetBoundingBox());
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
