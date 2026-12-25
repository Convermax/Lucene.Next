using System.Text;
using static Lucene.Geo.GeoUtils;
using static Lucene.Util.SloppyMath;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Represents a rectangular bounding box on Earth's surface.
/// </para>
/// <para>
/// A rectangle is defined by its minimum and maximum latitude/longitude coordinates. It can cross
/// the dateline, in which case minLon &gt; maxLon.
/// </para>
/// <para>
/// Key Features:
/// </para>
/// <list type="bullet">
/// <item><description>Handles dateline crossing automatically</description></item>
/// <item><description>Supports point-in-box testing</description></item>
/// <item><description>Can be used to create spatial queries</description></item>
/// <item><description>Useful for creating bounding boxes around other shapes</description></item>
/// </list>
/// <para>
/// Example usage:
/// </para>
/// <code>
/// // Create a rectangle covering central London
/// Rectangle bbox = new Rectangle(51.4, 51.6, -0.2, 0.0);
///
/// // Create a rectangle crossing the dateline
/// Rectangle datelineBox = new Rectangle(20, 30, 170, -170);
///
/// // Create a bounding box around a point with given radius
/// Rectangle circle = Rectangle.fromPointDistance(lat, lon, radiusMeters);
/// </code>
/// <para>
/// Note: When working with areas near poles, consider that rectangles become highly distorted and
/// may not provide accurate representation of the actual area.
/// </para>
/// </summary>
public class Rectangle : LatLonGeometry
{
    /// <summary>
    /// Minimum latitude in degrees (-90 to 90)
    /// </summary>
    public readonly double minLat;
    /// <summary>
    /// Maximum latitude in degrees (-90 to 90)
    /// </summary>
    public readonly double maxLat;
    /// <summary>
    /// Minimum longitude in degrees (-180 to 180). May be greater than maxLon when crossing the
    /// dateline.
    /// </summary>
    public readonly double minLon;
    /// <summary>
    /// Maximum longitude in degrees (-180 to 180)
    /// </summary>
    public readonly double maxLon;
    /// <summary>
    /// Constructs a bounding box by first validating the provided latitude and longitude coordinates
    /// </summary>
    public Rectangle(double minLat, double maxLat, double minLon, double maxLon)
    {
        GeoUtils.CheckLatitude(minLat);
        GeoUtils.CheckLatitude(maxLat);
        GeoUtils.CheckLongitude(minLon);
        GeoUtils.CheckLongitude(maxLon);
        this.minLon = minLon;
        this.maxLon = maxLon;
        this.minLat = minLat;
        this.maxLat = maxLat;
        if (Asserts.Enabled && !(maxLat >= minLat))
            throw new InvalidOperationException("maxLat>=minLat"); // NOTE: cannot assert maxLon >= minLon since this rect could cross the dateline
    }

    protected internal override IComponent2D ToComponent2D()
    {
        return Rectangle2D.Create(this);
    }

    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append("Rectangle(lat=");
        b.Append(JavaText.Format(minLat));
        b.Append(" TO ");
        b.Append(JavaText.Format(maxLat));
        b.Append(" lon=");
        b.Append(JavaText.Format(minLon));
        b.Append(" TO ");
        b.Append(JavaText.Format(maxLon));
        if (maxLon < minLon)
        {
            b.Append(" [crosses dateline!]");
        }

        b.Append(")");
        return b.ToString();
    }

    /// <summary>
    /// Returns true if this bounding box crosses the dateline
    /// </summary>
    public virtual bool CrossesDateline()
    {
        return maxLon < minLon;
    }

    /// <summary>
    /// returns true if rectangle (defined by minLat, maxLat, minLon, maxLon) contains the lat lon
    /// point
    /// </summary>
    public static bool ContainsPoint(double lat, double lon, double minLat, double maxLat, double minLon, double maxLon)
    {
        return lat >= minLat && lat <= maxLat && lon >= minLon && lon <= maxLon;
    }

    /// <summary>
    /// Compute Bounding Box for a circle using WGS-84 parameters
    /// </summary>
    public static Rectangle FromPointDistance(double centerLat, double centerLon, double radiusMeters)
    {
        CheckLatitude(centerLat);
        CheckLongitude(centerLon);
        double radLat = MathUtils.ToRadians(centerLat);
        double radLon = MathUtils.ToRadians(centerLon);
        // LUCENE-7143
        double radDistance = (radiusMeters + 7E-2) / EARTH_MEAN_RADIUS_METERS;
        double minLat = radLat - radDistance;
        double maxLat = radLat + radDistance;
        double minLon;
        double maxLon;
        if (minLat > MIN_LAT_RADIANS && maxLat < MAX_LAT_RADIANS)
        {
            double deltaLon = Asin(Sin(radDistance) / Cos(radLat));
            minLon = radLon - deltaLon;
            if (minLon < MIN_LON_RADIANS)
            {
                minLon += 2D * Math.PI;
            }

            maxLon = radLon + deltaLon;
            if (maxLon > MAX_LON_RADIANS)
            {
                maxLon -= 2D * Math.PI;
            }
        }
        else
        {
            // a pole is within the distance
            minLat = Math.Max(minLat, MIN_LAT_RADIANS);
            maxLat = Math.Min(maxLat, MAX_LAT_RADIANS);
            minLon = MIN_LON_RADIANS;
            maxLon = MAX_LON_RADIANS;
        }

        return new Rectangle(MathUtils.ToDegrees(minLat), MathUtils.ToDegrees(maxLat), MathUtils.ToDegrees(minLon), MathUtils.ToDegrees(maxLon));
    }

    /// <summary>
    /// maximum error from <see cref="AxisLat(double, double)"/>. logic must be prepared to handle this
    /// </summary>
    public static readonly double AXISLAT_ERROR = MathUtils.ToDegrees(0.1D / EARTH_MEAN_RADIUS_METERS);
    /// <summary>
    /// <para>
    /// Calculate the latitude of a circle's intersections with its bbox meridians.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> the returned value will be +/- <see cref="AXISLAT_ERROR"/> of the actual value.
    /// </para>
    /// </summary>
    /// <param name="centerLat">The latitude of the circle center</param>
    /// <param name="radiusMeters">The radius of the circle in meters</param>
    /// <returns>A latitude</returns>
    public static double AxisLat(double centerLat, double radiusMeters)
    {
        // A spherical triangle with:
        // r is the radius of the circle in radians
        // l1 is the latitude of the circle center
        // l2 is the latitude of the point at which the circle intersect's its bbox longitudes
        // We know r is tangent to the bbox meridians at l2, therefore it is a right angle.
        // So from the law of cosines, with the angle of l1 being 90, we have:
        // cos(l1) = cos(r) * cos(l2) + sin(r) * sin(l2) * cos(90)
        // The second part cancels out because cos(90) == 0, so we have:
        // cos(l1) = cos(r) * cos(l2)
        // Solving for l2, we get:
        // l2 = acos( cos(l1) / cos(r) )
        // We ensure r is in the range (0, PI/2) and l1 in the range (0, PI/2]. This means we
        // cannot divide by 0, and we will always get a positive value in the range [0, 1) as
        // the argument to arc cosine, resulting in a range (0, PI/2].
        double PIO2 = Math.PI / 2D;
        double l1 = MathUtils.ToRadians(centerLat);
        double r = (radiusMeters + 7E-2) / EARTH_MEAN_RADIUS_METERS;
        // if we are within radius range of a pole, the lat is the pole itself
        if (Math.Abs(l1) + r >= MAX_LAT_RADIANS)
        {
            return centerLat >= 0 ? MAX_LAT_INCL : MIN_LAT_INCL;
        }

        // adjust l1 as distance from closest pole, to form a right triangle with bbox meridians
        // and ensure it is in the range (0, PI/2]
        l1 = centerLat >= 0 ? PIO2 - l1 : l1 + PIO2;
        double l2 = Math.Acos(Math.Cos(l1) / Math.Cos(r));
        if (Asserts.Enabled && !(!double.IsNaN(l2)))
            throw new InvalidOperationException("!Double.IsNaN(l2)");
        // now adjust back to range [-pi/2, pi/2], ie latitude in radians
        l2 = centerLat >= 0 ? PIO2 - l2 : l2 - PIO2;
        return MathUtils.ToDegrees(l2);
    }

    /// <summary>
    /// Returns the bounding box over an array of polygons
    /// </summary>
    public static Rectangle FromPolygon(Polygon[] polygons)
    {
        // compute bounding box
        double minLat = double.PositiveInfinity;
        double maxLat = double.NegativeInfinity;
        double minLon = double.PositiveInfinity;
        double maxLon = double.NegativeInfinity;
        for (int i = 0; i < polygons.Length; i++)
        {
            minLat = Math.Min(polygons[i].minLat, minLat);
            maxLat = Math.Max(polygons[i].maxLat, maxLat);
            minLon = Math.Min(polygons[i].minLon, minLon);
            maxLon = Math.Max(polygons[i].maxLon, maxLon);
        }

        return new Rectangle(minLat, maxLat, minLon, maxLon);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        Rectangle rectangle = (Rectangle)o;
        if (DoubleUtils.Compare(rectangle.minLat, minLat) != 0)
            return false;
        if (DoubleUtils.Compare(rectangle.minLon, minLon) != 0)
            return false;
        if (DoubleUtils.Compare(rectangle.maxLat, maxLat) != 0)
            return false;
        return DoubleUtils.Compare(rectangle.maxLon, maxLon) == 0;
    }

    public override int GetHashCode()
    {
        int result;
        long temp;
        temp = DoubleUtils.DoubleToInt64Bits(minLat);
        result = (int)(temp ^ (temp >>> 32));
        temp = DoubleUtils.DoubleToInt64Bits(minLon);
        result = 31 * result + (int)(temp ^ (temp >>> 32));
        temp = DoubleUtils.DoubleToInt64Bits(maxLat);
        result = 31 * result + (int)(temp ^ (temp >>> 32));
        temp = DoubleUtils.DoubleToInt64Bits(maxLon);
        result = 31 * result + (int)(temp ^ (temp >>> 32));
        return result;
    }
}
