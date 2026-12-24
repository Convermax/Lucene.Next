using J2N;
using Lucene.Tests.Geo;
using Lucene.Tests.Util;

namespace Lucene.Geo;

public class TestCircle : LuceneTestCase
{
    /// <summary>
    /// latitude should be on range
    /// </summary>
    public virtual void TestInvalidLat()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Circle(134.14, 45.23, 1000);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid latitude 134.14; must be between -90.0 and 90.0"));
    }

    /// <summary>
    /// longitude should be on range
    /// </summary>
    public virtual void TestInvalidLon()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Circle(43.5, 180.5, 1000);
        }));
        AssertTrue(expected.GetMessage().Contains("invalid longitude 180.5; must be between -180.0 and 180.0"));
    }

    /// <summary>
    /// radius must be positive
    /// </summary>
    public virtual void TestNegativeRadius()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Circle(43.5, 45.23, -1000);
        }));
        AssertTrue(expected.GetMessage().Contains("radiusMeters: '-1000.0' is invalid"));
    }

    /// <summary>
    /// radius must cannot be infinite
    /// </summary>
    public virtual void TestInfiniteRadius()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new Circle(43.5, 45.23, double.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("radiusMeters: 'Infinity' is invalid"));
    }

    /// <summary>
    /// equals and hashcode
    /// </summary>
    public virtual void TestEqualsAndHashCode()
    {
        Circle circle = GeoTestUtil.NextCircle();
        Circle copy = new Circle(circle.GetLat(), circle.GetLon(), circle.GetRadius());
        AssertEquals(circle, copy);
        AssertEquals(circle.GetHashCode(), copy.GetHashCode());
        Circle otherCircle = GeoTestUtil.NextCircle();
        if (DoubleUtils.Compare(circle.GetLon(), otherCircle.GetLon()) != 0 || DoubleUtils.Compare(circle.GetLat(), otherCircle.GetLat()) != 0 || DoubleUtils.Compare(circle.GetRadius(), otherCircle.GetRadius()) != 0)
        {
            AssertNotEquals(circle, otherCircle);
            AssertNotEquals(circle.GetHashCode(), otherCircle.GetHashCode());
        }
        else
        {
            AssertEquals(circle, otherCircle);
            AssertEquals(circle.GetHashCode(), otherCircle.GetHashCode());
        }
    }
}
