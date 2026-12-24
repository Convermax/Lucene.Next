using Lucene.Geo;
using Lucene.Tests.Geo;

namespace Lucene.Documents;

public class TestLatLonShapeEncoding : BaseShapeEncodingTestCase
{
    protected override int EncodeX(double x)
    {
        return GeoEncodingUtils.EncodeLongitude(x);
    }

    protected override int EncodeY(double y)
    {
        return GeoEncodingUtils.EncodeLatitude(y);
    }

    protected override double DecodeX(int xEncoded)
    {
        return GeoEncodingUtils.DecodeLongitude(xEncoded);
    }

    protected override double DecodeY(int yEncoded)
    {
        return GeoEncodingUtils.DecodeLatitude(yEncoded);
    }

    protected override double NextX()
    {
        return GeoTestUtil.NextLongitude();
    }

    protected override double NextY()
    {
        return GeoTestUtil.NextLatitude();
    }

    protected override Polygon NextPolygon()
    {
        return GeoTestUtil.NextPolygon();
    }

    protected override Component2D CreatePolygon2D(object polygon)
    {
        return LatLonGeometry.Create((Polygon)(polygon));
    }
}
