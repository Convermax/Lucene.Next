using Lucene.Tests.Geo;
using Lucene.Tests.Util;

namespace Lucene.Geo;

public class TestPoint : LuceneTestCase
{
    public virtual void TestInvalidLat()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new Point(134.14, 45.23);
        });
        AssertTrue(expected.GetMessage().Contains("invalid latitude 134.14; must be between -90.0 and 90.0"));
    }

    public virtual void TestInvalidLon()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            new Point(43.5, 180.5);
        });
        AssertTrue(expected.GetMessage().Contains("invalid longitude 180.5; must be between -180.0 and 180.0"));
    }

    public virtual void TestEqualsAndHashCode()
    {
        Point point = GeoTestUtil.NextPoint();
        Point copy = new Point(point.Lat, point.Lon);
        AssertEquals(point, copy);
        AssertEquals(point.GetHashCode(), copy.GetHashCode());
        Point otherPoint = GeoTestUtil.NextPoint();
        if (DoubleUtils.Compare(point.Lat, otherPoint.Lat) != 0 || DoubleUtils.Compare(point.Lon, otherPoint.Lon) != 0)
        {
            AssertNotEquals(point, otherPoint); // it is possible to have hashcode collisions
        }
        else
        {
            AssertEquals(point, otherPoint);
            AssertEquals(point.GetHashCode(), otherPoint.GetHashCode());
        }
    }
}
