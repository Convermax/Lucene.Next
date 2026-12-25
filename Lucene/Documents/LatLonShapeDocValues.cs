using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A concrete implementation of <see cref="ShapeDocValues"/> for storing binary doc value representation
/// of <see cref="LatLonShape"/> geometries in a <see cref="LatLonShapeDocValuesField"/>
/// </para>
/// <para>
/// Note: This class cannot be instantiated directly. See <see cref="LatLonShape"/> for factory API
/// based on different geometries.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class LatLonShapeDocValues : ShapeDocValues
{
    /// <summary>
    /// protected ctor for instantiating a lat lon doc value based on a tessellation
    /// </summary>
    internal LatLonShapeDocValues(IList<ShapeField.DecodedTriangle> tessellation) : base(tessellation)
    {
    }

    /// <summary>
    /// protected ctor for instantiating a lat lon doc value based on an already retrieved binary
    /// format
    /// </summary>
    internal LatLonShapeDocValues(BytesRef binaryValue) : base(binaryValue)
    {
    }

    public override Point GetCentroid()
    {
        return (Point)centroid;
    }

    public override Rectangle GetBoundingBox()
    {
        return (Rectangle)boundingBox;
    }

    protected override Point ComputeCentroid()
    {
        IEncoder encoder = GetEncoder();
        return new Point(encoder.DecodeY(GetEncodedCentroidY()), encoder.DecodeX(GetEncodedCentroidX()));
    }

    protected override Rectangle ComputeBoundingBox()
    {
        IEncoder encoder = GetEncoder();
        return new Rectangle(encoder.DecodeY(GetEncodedMinY()), encoder.DecodeY(GetEncodedMaxY()), encoder.DecodeX(GetEncodedMinX()), encoder.DecodeX(GetEncodedMaxX()));
    }

    protected override IEncoder GetEncoder()
    {
        return new AnonymousEncoder();
    }

    private sealed class AnonymousEncoder : IEncoder
    {
        public int EncodeX(double x)
        {
            return GeoEncodingUtils.EncodeLongitude(x);
        }

        public int EncodeY(double y)
        {
            return GeoEncodingUtils.EncodeLatitude(y);
        }

        public double DecodeX(int encoded)
        {
            return GeoEncodingUtils.DecodeLongitude(encoded);
        }

        public double DecodeY(int encoded)
        {
            return GeoEncodingUtils.DecodeLatitude(encoded);
        }
    }
}
