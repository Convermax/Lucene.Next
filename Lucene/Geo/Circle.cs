using System.Text;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Represents a circle on the Earth's surface defined by a center point and radius.
/// </para>
/// <para>
/// The circle is defined using:
/// </para>
/// <list type="bullet">
/// <item><description>Center point (latitude/longitude in degrees)</description></item>
/// <item><description>Radius in meters</description></item>
/// </list>
/// <para>
/// Important Notes:
/// </para>
/// <list type="bullet">
/// <item><description>The circle is approximated on the spherical Earth model</description></item>
/// <item><description>For very large circles or circles near poles, consider using polygons instead</description></item>
/// <item><description>Dateline crossing is handled automatically</description></item>
/// </list>
/// <para>
/// Example usage:
/// </para>
/// <code>
/// // Create a circle with 1km radius around the Eiffel Tower
/// Circle circle = new Circle(48.8584, 2.2945, 1000);
///
/// // Create a query using this circle
/// Query query = LatLonShape.newDistanceQuery("location", circle);
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Circle : LatLonGeometry
{
    /// <summary>
    /// Center latitude of the circle in degrees (-90 to 90)
    /// </summary>
    private readonly double lat;
    /// <summary>
    /// Center longitude of the circle in degrees (-180 to 180)
    /// </summary>
    private readonly double lon;
    /// <summary>
    /// radius of the circle in meters
    /// </summary>
    private readonly double radiusMeters;
    /// <summary>
    /// Creates a new circle from the supplied latitude/longitude center and a radius in meters..
    /// </summary>
    public Circle(double lat, double lon, double radiusMeters)
    {
        GeoUtils.CheckLatitude(lat);
        GeoUtils.CheckLongitude(lon);
        if (double.IsFinite(radiusMeters) == false || radiusMeters < 0)
        {
            throw new ArgumentException("radiusMeters: '" + JavaText.Format(radiusMeters) + "' is invalid");
        }

        this.lat = lat;
        this.lon = lon;
        this.radiusMeters = radiusMeters;
    }

    /// <summary>
    /// Returns the center's latitude
    /// </summary>
    public double GetLat()
    {
        return lat;
    }

    /// <summary>
    /// Returns the center's longitude
    /// </summary>
    public double GetLon()
    {
        return lon;
    }

    /// <summary>
    /// Returns the radius in meters
    /// </summary>
    public double GetRadius()
    {
        return radiusMeters;
    }

    protected internal override IComponent2D ToComponent2D()
    {
        return Circle2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is Circle circle))
        {
            return false;
        }

        return DoubleUtils.Compare(lat, circle.lat) == 0 && DoubleUtils.Compare(lon, circle.lon) == 0 && DoubleUtils.Compare(radiusMeters, circle.radiusMeters) == 0;
    }

    public override int GetHashCode()
    {
        int result = lat.GetHashCode();
        result = 31 * result + lon.GetHashCode();
        result = 31 * result + radiusMeters.GetHashCode();
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Circle(");
        sb.Append("[" + JavaText.Format(lat) + "," + JavaText.Format(lon) + "]");
        sb.Append(" radius = " + JavaText.Format(radiusMeters) + " meters");
        sb.Append(')');
        return sb.ToString();
    }
}
