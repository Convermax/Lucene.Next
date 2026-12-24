using System.Text;
using J2N;

namespace Lucene.Geo;

public sealed class Point : LatLonGeometry
{
    /// <summary>
    /// latitude coordinate
    /// </summary>
    private readonly double lat;
    /// <summary>
    /// longitude coordinate
    /// </summary>
    private readonly double lon;
    /// <summary>
    /// Creates a new Point from the supplied latitude/longitude.
    /// </summary>
    public Point(double lat, double lon)
    {
        GeoUtils.CheckLatitude(lat);
        GeoUtils.CheckLongitude(lon);
        this.lat = lat;
        this.lon = lon;
    }

    /// <summary>
    /// Returns latitude value at given index
    /// </summary>
    public double GetLat()
    {
        return lat;
    }

    /// <summary>
    /// Returns longitude value at given index
    /// </summary>
    public double GetLon()
    {
        return lon;
    }

    public override Component2D ToComponent2D()
    {
        return Point2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is Point point))
        {
            return false;
        }

        return DoubleUtils.Compare(point.lat, lat) == 0 && DoubleUtils.Compare(point.lon, lon) == 0;
    }

    public override int GetHashCode()
    {
        int result = lat.GetHashCode();
        result = 31 * result + lon.GetHashCode();
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Point(");
        sb.Append(JavaText.Format(lon));
        sb.Append(",");
        sb.Append(JavaText.Format(lat));
        sb.Append(')');
        return sb.ToString();
    }
}
