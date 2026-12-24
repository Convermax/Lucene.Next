using Lucene.Index;
using Lucene.Util;
using static Lucene.Index.PointValues;
using static Lucene.Util.SloppyMath;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Utility methods for geo-spatial calculations and coordinate validation.
/// </para>
/// <para>
/// This class provides:
/// </para>
/// <list type="bullet">
/// <item><description>Coordinate validation methods</description></item>
/// <item><description>Earth model constants</description></item>
/// <item><description>Common geometric calculations</description></item>
/// <item><description>Coordinate normalization utilities</description></item>
/// </list>
/// <para>
/// Important Constants:
/// </para>
/// <list type="bullet">
/// <item><description>Earth's mean radius: 6,371,008.7714 meters</description></item>
/// <item><description>Latitude range: -90° to +90°</description></item>
/// <item><description>Longitude range: -180° to +180°</description></item>
/// </list>
/// <para>
/// Note: This class uses a spherical Earth model for simplicity and performance. For applications
/// requiring higher precision, consider using a geodetic library that implements the WGS84 ellipsoid
/// model.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class GeoUtils
{
    /// <summary>
    /// Minimum longitude value.
    /// </summary>
    public static readonly double MIN_LON_INCL = -180.0D;
    /// <summary>
    /// Maximum longitude value.
    /// </summary>
    public static readonly double MAX_LON_INCL = 180.0D;
    /// <summary>
    /// Minimum latitude value.
    /// </summary>
    public static readonly double MIN_LAT_INCL = -90.0D;
    /// <summary>
    /// Maximum latitude value.
    /// </summary>
    public static readonly double MAX_LAT_INCL = 90.0D;
    /// <summary>
    /// min longitude value in radians
    /// </summary>
    public static readonly double MIN_LON_RADIANS = MathUtils.ToRadians(MIN_LON_INCL);
    /// <summary>
    /// min latitude value in radians
    /// </summary>
    public static readonly double MIN_LAT_RADIANS = MathUtils.ToRadians(MIN_LAT_INCL);
    /// <summary>
    /// max longitude value in radians
    /// </summary>
    public static readonly double MAX_LON_RADIANS = MathUtils.ToRadians(MAX_LON_INCL);
    /// <summary>
    /// max latitude value in radians
    /// </summary>
    public static readonly double MAX_LAT_RADIANS = MathUtils.ToRadians(MAX_LAT_INCL);
    // WGS84 earth-ellipsoid parameters
    // see http://earth-info.nga.mil/GandG/publications/tr8350.2/wgs84fin.pdf
    /// <summary>
    /// mean earth axis in meters
    /// </summary>
    public static readonly double EARTH_MEAN_RADIUS_METERS = 6371008.7714;
    // No instance:
    private GeoUtils()
    {
    }

    /// <summary>
    /// validates latitude value is within standard +/-90 coordinate bounds
    /// </summary>
    public static void CheckLatitude(double latitude)
    {
        if (double.IsNaN(latitude) || latitude < MIN_LAT_INCL || latitude > MAX_LAT_INCL)
        {
            throw new ArgumentException("invalid latitude " + JavaText.Format(latitude) + "; must be between " + JavaText.Format(MIN_LAT_INCL) + " and " + JavaText.Format(MAX_LAT_INCL));
        }
    }

    /// <summary>
    /// validates longitude value is within standard +/-180 coordinate bounds
    /// </summary>
    public static void CheckLongitude(double longitude)
    {
        if (double.IsNaN(longitude) || longitude < MIN_LON_INCL || longitude > MAX_LON_INCL)
        {
            throw new ArgumentException("invalid longitude " + JavaText.Format(longitude) + "; must be between " + JavaText.Format(MIN_LON_INCL) + " and " + JavaText.Format(MAX_LON_INCL));
        }
    }

    /// <summary>
    /// binary search to find the exact sortKey needed to match the specified radius any sort key lte
    /// this is a query match.
    /// </summary>
    public static double DistanceQuerySortKey(double radius)
    {
        // effectively infinite
        if (radius >= HaversinMeters(double.MaxValue))
        {
            return HaversinMeters(double.MaxValue);
        }

        // this is a search through non-negative long space only
        long lo = 0;
        long hi = DoubleUtils.DoubleToRawInt64Bits(double.MaxValue);
        while (lo <= hi)
        {
            long mid = (lo + hi) >>> 1;
            double sortKey = BitConverter.Int64BitsToDouble(mid);
            double midRadius = HaversinMeters(sortKey);
            if (midRadius == radius)
            {
                return sortKey;
            }
            else if (midRadius > radius)
            {
                hi = mid - 1;
            }
            else
            {
                lo = mid + 1;
            }
        }

        // not found: this is because a user can supply an arbitrary radius, one that we will never
        // calculate exactly via our haversin method.
        double ceil = BitConverter.Int64BitsToDouble(lo);
        if (Asserts.Enabled && !(HaversinMeters(ceil) > radius))
            throw new InvalidOperationException("HaversinMeters(ceil)>radius");
        return ceil;
    }

    /// <summary>
    /// Compute the relation between the provided box and distance query. This only works for boxes
    /// that do not cross the dateline.
    /// </summary>
    public static PointValues.Relation Relate(double minLat, double maxLat, double minLon, double maxLon, double lat, double lon, double distanceSortKey, double axisLat)
    {
        if (minLon > maxLon)
        {
            throw new ArgumentException("Box crosses the dateline");
        }

        if ((lon < minLon || lon > maxLon) && (axisLat + Rectangle.AXISLAT_ERROR < minLat || axisLat - Rectangle.AXISLAT_ERROR > maxLat))
        {
            // circle not fully inside / crossing axis
            if (SloppyMath.HaversinSortKey(lat, lon, minLat, minLon) > distanceSortKey && SloppyMath.HaversinSortKey(lat, lon, minLat, maxLon) > distanceSortKey && SloppyMath.HaversinSortKey(lat, lon, maxLat, minLon) > distanceSortKey && SloppyMath.HaversinSortKey(lat, lon, maxLat, maxLon) > distanceSortKey)
            {
                // no points inside
                return Relation.CELL_OUTSIDE_QUERY;
            }
        }

        if (Within90LonDegrees(lon, minLon, maxLon) && SloppyMath.HaversinSortKey(lat, lon, minLat, minLon) <= distanceSortKey && SloppyMath.HaversinSortKey(lat, lon, minLat, maxLon) <= distanceSortKey && SloppyMath.HaversinSortKey(lat, lon, maxLat, minLon) <= distanceSortKey && SloppyMath.HaversinSortKey(lat, lon, maxLat, maxLon) <= distanceSortKey)
        {
            // we are fully enclosed, collect everything within this subtree
            return Relation.CELL_INSIDE_QUERY;
        }

        return Relation.CELL_CROSSES_QUERY;
    }

    /// <summary>
    /// Return whether all points of <c>[minLon,maxLon]</c> are within 90 degrees of <c>lon</c>.
    /// </summary>
    internal static bool Within90LonDegrees(double lon, double minLon, double maxLon)
    {
        if (maxLon <= lon - 180)
        {
            lon -= 360;
        }
        else if (minLon >= lon + 180)
        {
            lon += 360;
        }

        return maxLon - lon < 90 && lon - minLon < 90;
    }

    // see the "Orient2D" method described here:
    // http://www.cs.berkeley.edu/~jrs/meshpapers/robnotes.pdf
    // https://www.cs.cmu.edu/~quake/robust.html
    // Note that this one does not yet have the floating point tricks to be exact!
    /// <summary>
    /// Returns a positive value if points a, b, and c are arranged in counter-clockwise order,
    /// negative value if clockwise, zero if collinear.
    /// </summary>
    public static int Orient(double ax, double ay, double bx, double by, double cx, double cy)
    {
        double v1 = (bx - ax) * (cy - ay);
        double v2 = (cx - ax) * (by - ay);
        if (v1 > v2)
        {
            return 1;
        }
        else if (v1 < v2)
        {
            return -1;
        }
        else
        {
            return 0;
        }
    }

    /// <summary>
    /// uses orient method to compute whether two line segments cross
    /// </summary>
    public static bool LineCrossesLine(double a1x, double a1y, double b1x, double b1y, double a2x, double a2y, double b2x, double b2y)
    {
        return Orient(a2x, a2y, b2x, b2y, a1x, a1y) * Orient(a2x, a2y, b2x, b2y, b1x, b1y) < 0 && Orient(a1x, a1y, b1x, b1y, a2x, a2y) * Orient(a1x, a1y, b1x, b1y, b2x, b2y) < 0;
    }

    /// <summary>
    /// uses orient method to compute whether two line overlap each other
    /// </summary>
    public static bool LineOverlapLine(double a1x, double a1y, double b1x, double b1y, double a2x, double a2y, double b2x, double b2y)
    {
        return Orient(a2x, a2y, b2x, b2y, a1x, a1y) == 0 && Orient(a2x, a2y, b2x, b2y, b1x, b1y) == 0 && Orient(a1x, a1y, b1x, b1y, a2x, a2y) == 0 && Orient(a1x, a1y, b1x, b1y, b2x, b2y) == 0;
    }

    /// <summary>
    /// <para>
    /// uses orient method to compute whether two line segments cross; boundaries included - returning
    /// true for lines that terminate on each other.
    /// </para>
    /// <para>
    /// e.g., (plus sign) + == true, and (capital 't') T == true
    /// </para>
    /// <para>
    /// Use <see cref="LineCrossesLine"/> to exclude lines that terminate on each other from the truth
    /// table
    /// </para>
    /// </summary>
    public static bool LineCrossesLineWithBoundary(double a1x, double a1y, double b1x, double b1y, double a2x, double a2y, double b2x, double b2y)
    {
        if (Orient(a2x, a2y, b2x, b2y, a1x, a1y) * Orient(a2x, a2y, b2x, b2y, b1x, b1y) <= 0 && Orient(a1x, a1y, b1x, b1y, a2x, a2y) * Orient(a1x, a1y, b1x, b1y, b2x, b2y) <= 0)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// used to define the orientation of 3 points -1 = Clockwise 0 = Collinear 1 = Counter-clockwise
    /// </summary>
    public enum WindingOrder
    {
        // CW(-1)
        CW = -1,
        // COLINEAR(0)
        COLINEAR = 0,
        // CCW(1)
        CCW = 1
        // --------------------
        // TODO enum body members
        // private final int sign;
        // WindingOrder(int sign) {
        //     this.sign = sign;
        // }
        // public int sign() {
        //     return sign;
        // }
        // public static WindingOrder fromSign(final int sign) {
        //     if (sign == CW.sign)
        //         return CW;
        //     if (sign == COLLINEAR.sign)
        //         return COLLINEAR;
        //     if (sign == CCW.sign)
        //         return CCW;
        //     throw new IllegalArgumentException("Invalid WindingOrder sign: " + sign);
        // }
        // --------------------
    }
}
