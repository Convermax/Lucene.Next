using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A concrete implementation of <see cref="ShapeDocValues"/> for storing binary doc value representation
/// of <see cref="XYShape"/> geometries in a <see cref="XYShapeDocValuesField"/>
/// </para>
/// <para>
/// Note: This class cannot be instantiated directly. See <see cref="XYShape"/> for factory API based on
/// different geometries.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class XYShapeDocValues : ShapeDocValues
{
    /// <summary>
    /// protected ctor for instantiating a cartesian doc value based on a tessellation
    /// </summary>
    internal XYShapeDocValues(IList<ShapeField.DecodedTriangle> tessellation) : base(tessellation)
    {
    }

    /// <summary>
    /// protected ctor for instantiating a cartesian doc value based on an already retrieved binary
    /// format
    /// </summary>
    internal XYShapeDocValues(BytesRef binaryValue) : base(binaryValue)
    {
    }

    public override XYPoint GetCentroid()
    {
        return (XYPoint)centroid;
    }

    public override XYRectangle GetBoundingBox()
    {
        return (XYRectangle)boundingBox;
    }

    protected override XYPoint ComputeCentroid()
    {
        IEncoder encoder = GetEncoder();
        return new XYPoint((float)encoder.DecodeX(GetEncodedCentroidX()), (float)encoder.DecodeY(GetEncodedCentroidY()));
    }

    protected override XYRectangle ComputeBoundingBox()
    {
        IEncoder encoder = GetEncoder();
        return new XYRectangle((float)encoder.DecodeX(GetEncodedMinX()), (float)encoder.DecodeX(GetEncodedMaxX()), (float)encoder.DecodeY(GetEncodedMinY()), (float)encoder.DecodeY(GetEncodedMaxY()));
    }

    protected override IEncoder GetEncoder()
    {
        return new AnonymousEncoder();
    }

    private sealed class AnonymousEncoder : IEncoder
    {
        public int EncodeX(double x)
        {
            return XYEncodingUtils.Encode((float)x);
        }

        public int EncodeY(double y)
        {
            return XYEncodingUtils.Encode((float)y);
        }

        public double DecodeX(int encoded)
        {
            return XYEncodingUtils.Decode(encoded);
        }

        public double DecodeY(int encoded)
        {
            return XYEncodingUtils.Decode(encoded);
        }
    }
}
