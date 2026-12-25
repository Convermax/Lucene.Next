using System.Text;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Represents a closed polygon on the earth's surface. You can either construct the Polygon directly
/// yourself with <c>double[]</c> coordinates, or use <see cref="Polygon.FromGeoJSON"/> if you have a
/// polygon already encoded as a <see href="http://geojson.org/geojson-spec.html">GeoJSON</see> string.
/// </para>
/// <para>
/// NOTES:
/// </para>
/// <list type="number">
/// <item><description>Coordinates must be in clockwise order, except for holes. Holes must be in
///       counter-clockwise order.</description></item>
/// <item><description>The polygon must be closed: the first and last coordinates need to have the same values.</description></item>
/// <item><description>The polygon must not be self-crossing, otherwise may result in unexpected behavior.</description></item>
/// <item><description>All latitude/longitude values must be in decimal degrees.</description></item>
/// <item><description>Polygons cannot cross the 180th meridian. Instead, use two polygons: one on each side.</description></item>
/// <item><description>For more advanced GeoSpatial indexing and query operations see the <c>spatial-extras</c>
///       module</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Polygon : LatLonGeometry
{
    private readonly double[] polyLats;
    private readonly double[] polyLons;
    private readonly Polygon[] holes;
    /// <summary>
    /// minimum latitude of this polygon's bounding box area
    /// </summary>
    public readonly double minLat;
    /// <summary>
    /// maximum latitude of this polygon's bounding box area
    /// </summary>
    public readonly double maxLat;
    /// <summary>
    /// minimum longitude of this polygon's bounding box area
    /// </summary>
    public readonly double minLon;
    /// <summary>
    /// maximum longitude of this polygon's bounding box area
    /// </summary>
    public readonly double maxLon;
    /// <summary>
    /// winding order of the vertices
    /// </summary>
    private readonly GeoUtils.WindingOrder windingOrder;
    /// <summary>
    /// Creates a new Polygon from the supplied latitude/longitude array, and optionally any holes.
    /// </summary>
    public Polygon(double[] polyLats, double[] polyLons, params Polygon[] holes)
    {
        if (polyLats == null)
        {
            throw new ArgumentException("polyLats must not be null");
        }

        if (polyLons == null)
        {
            throw new ArgumentException("polyLons must not be null");
        }

        if (holes == null)
        {
            throw new ArgumentException("holes must not be null");
        }

        if (polyLats.Length != polyLons.Length)
        {
            throw new ArgumentException("polyLats and polyLons must be equal length");
        }

        if (polyLats.Length < 4)
        {
            throw new ArgumentException("at least 4 polygon points required");
        }

        if (polyLats[0] != polyLats[polyLats.Length - 1])
        {
            throw new ArgumentException("first and last points of the polygon must be the same (it must close itself): polyLats[0]=" + polyLats[0] + " polyLats[" + (polyLats.Length - 1) + "]=" + polyLats[polyLats.Length - 1]);
        }

        if (polyLons[0] != polyLons[polyLons.Length - 1])
        {
            throw new ArgumentException("first and last points of the polygon must be the same (it must close itself): polyLons[0]=" + polyLons[0] + " polyLons[" + (polyLons.Length - 1) + "]=" + polyLons[polyLons.Length - 1]);
        }

        for (int i = 0; i < polyLats.Length; i++)
        {
            GeoUtils.CheckLatitude(polyLats[i]);
            GeoUtils.CheckLongitude(polyLons[i]);
        }

        for (int i = 0; i < holes.Length; i++)
        {
            Polygon inner = holes[i];
            if (inner.holes.Length > 0)
            {
                throw new ArgumentException("holes may not contain holes: polygons may not nest.");
            }
        }

        this.polyLats = (double[])polyLats.Clone();
        this.polyLons = (double[])polyLons.Clone();
        this.holes = (Polygon[])holes.Clone();
        // compute bounding box
        double minLat = polyLats[0];
        double maxLat = polyLats[0];
        double minLon = polyLons[0];
        double maxLon = polyLons[0];
        double windingSum = 0D;
        int numPts = polyLats.Length - 1;
        for (int i = 1, j = 0; i < numPts; j = i++)
        {
            minLat = Math.Min(polyLats[i], minLat);
            maxLat = Math.Max(polyLats[i], maxLat);
            minLon = Math.Min(polyLons[i], minLon);
            maxLon = Math.Max(polyLons[i], maxLon);
            // compute signed area
            windingSum += (polyLons[j] - polyLons[numPts]) * (polyLats[i] - polyLats[numPts]) - (polyLats[j] - polyLats[numPts]) * (polyLons[i] - polyLons[numPts]);
        }

        this.minLat = minLat;
        this.maxLat = maxLat;
        this.minLon = minLon;
        this.maxLon = maxLon;
        this.windingOrder = (windingSum < 0) ? GeoUtils.WindingOrder.Ccw : GeoUtils.WindingOrder.Cw;
    }

    /// <summary>
    /// returns the number of vertex points
    /// </summary>
    public int NumPoints()
    {
        return polyLats.Length;
    }

    /// <summary>
    /// Returns a copy of the internal latitude array
    /// </summary>
    public double[] GetPolyLats()
    {
        return (double[])polyLats.Clone();
    }

    /// <summary>
    /// Returns latitude value at given index
    /// </summary>
    public double GetPolyLat(int vertex)
    {
        return polyLats[vertex];
    }

    /// <summary>
    /// Returns a copy of the internal longitude array
    /// </summary>
    public double[] GetPolyLons()
    {
        return (double[])polyLons.Clone();
    }

    /// <summary>
    /// Returns longitude value at given index
    /// </summary>
    public double GetPolyLon(int vertex)
    {
        return polyLons[vertex];
    }

    /// <summary>
    /// Returns a copy of the internal holes array
    /// </summary>
    public Polygon[] GetHoles()
    {
        return (Polygon[])holes.Clone();
    }

    internal Polygon GetHole(int i)
    {
        return holes[i];
    }

    /// <summary>
    /// Returns the winding order (CW, COLLINEAR, CCW) for the polygon shell
    /// </summary>
    public GeoUtils.WindingOrder GetWindingOrder()
    {
        return this.windingOrder;
    }

    /// <summary>
    /// returns the number of holes for the polygon
    /// </summary>
    public int NumHoles()
    {
        return holes.Length;
    }

    protected internal override IComponent2D ToComponent2D()
    {
        return Polygon2D.Create(this);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + Arrays.GetHashCode(holes);
        result = prime * result + Arrays.GetHashCode(polyLats);
        result = prime * result + Arrays.GetHashCode(polyLons);
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        Polygon other = (Polygon)obj;
        if (!Arrays.Equals(holes, other.holes))
            return false;
        if (!Arrays.Equals(polyLats, other.polyLats))
            return false;
        if (!Arrays.Equals(polyLons, other.polyLons))
            return false;
        return true;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Polygon");
        for (int i = 0; i < polyLats.Length; i++)
        {
            sb.Append("[").Append(polyLats[i]).Append(", ").Append(polyLons[i]).Append("] ");
        }

        if (holes.Length > 0)
        {
            sb.Append(", holes=");
            sb.Append(Arrays.ToString(holes));
        }

        return sb.ToString();
    }

    public static string VerticesToGeoJSON(double[] lats, double[] lons)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        for (int i = 0; i < lats.Length; i++)
        {
            sb.Append("[").Append(JavaText.Format(lons[i])).Append(", ").Append(JavaText.Format(lats[i])).Append("]");
            if (i != lats.Length - 1)
            {
                sb.Append(", ");
            }
        }

        sb.Append(']');
        return sb.ToString();
    }

    /// <summary>
    /// prints polygons as geojson
    /// </summary>
    public string ToGeoJSON()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("[");
        sb.Append(VerticesToGeoJSON(polyLats, polyLons));
        foreach (Polygon hole in holes)
        {
            sb.Append(",");
            sb.Append(VerticesToGeoJSON(hole.polyLats, hole.polyLons));
        }

        sb.Append("]");
        return sb.ToString();
    }

    /// <summary>
    /// <para>
    /// Parses a standard GeoJSON polygon string. The type of the incoming GeoJSON object must be a
    /// Polygon or MultiPolygon, optionally embedded under a "type: Feature". A Polygon will return as
    /// a length 1 array, while a MultiPolygon will be 1 or more in length.
    /// </para>
    /// <para>
    /// See <see href="http://geojson.org/geojson-spec.html">the GeoJSON specification</see>.
    /// </para>
    /// </summary>
    public static Polygon[] FromGeoJSON(string geojson)
    {
        return new SimpleGeoJSONPolygonParser(geojson).Parse();
    }
}
