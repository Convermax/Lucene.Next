using Lucene.Geo;
using Lucene.Tests.Geo;

namespace Lucene.Documents;

public class TestXYShapeEncoding : BaseShapeEncodingTestCase
{
    protected override int EncodeX(double x)
    {
        return XYEncodingUtils.Encode((float)(x));
    }

    protected override int EncodeY(double y)
    {
        return XYEncodingUtils.Encode((float)(y));
    }

    protected override double DecodeX(int xEncoded)
    {
        return XYEncodingUtils.Decode(xEncoded);
    }

    protected override double DecodeY(int yEncoded)
    {
        return XYEncodingUtils.Decode(yEncoded);
    }

    protected override double NextX()
    {
        return ShapeTestUtil.NextFloat(Random());
    }

    protected override double NextY()
    {
        return ShapeTestUtil.NextFloat(Random());
    }

    protected override XYPolygon NextPolygon()
    {
        return ShapeTestUtil.NextPolygon();
    }

    protected override Component2D CreatePolygon2D(object polygon)
    {
        return XYGeometry.Create((XYPolygon)(polygon));
    }

    public virtual void TestRotationChangesOrientation()
    {
        double ay = -3.4028218437925203E38;
        double ax = 3.4028220466166163E38;
        double by = 3.4028218437925203E38;
        double bx = -3.4028218437925203E38;
        double cy = 3.4028230607370965E38;
        double cx = -3.4028230607370965E38;
        VerifyEncoding(ay, ax, by, bx, cy, cx);
    }
}
