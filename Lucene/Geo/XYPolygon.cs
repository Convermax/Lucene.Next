using System.Text;
using static Lucene.Geo.XYEncodingUtils;

namespace Lucene.Geo;

/// <summary>
/// Represents a polygon in cartesian space. You can construct the Polygon directly with <c>float[]</c>, <c>float[]</c> x, y arrays coordinates.
/// </summary>
public sealed class XYPolygon : XYGeometry
{
    private readonly float[] x;
    private readonly float[] y;
    private readonly XYPolygon[] holes;
    /// <summary>
    /// minimum x of this polygon's bounding box area
    /// </summary>
    public readonly float minX;
    /// <summary>
    /// maximum x of this polygon's bounding box area
    /// </summary>
    public readonly float maxX;
    /// <summary>
    /// minimum y of this polygon's bounding box area
    /// </summary>
    public readonly float minY;
    /// <summary>
    /// maximum y of this polygon's bounding box area
    /// </summary>
    public readonly float maxY;
    /// <summary>
    /// winding order of the vertices
    /// </summary>
    private readonly GeoUtils.WindingOrder windingOrder;
    /// <summary>
    /// Creates a new Polygon from the supplied x, y arrays, and optionally any holes.
    /// </summary>
    public XYPolygon(float[] x, float[] y, params XYPolygon[] holes)
    {
        if (x == null)
        {
            throw new ArgumentException("x must not be null");
        }

        if (y == null)
        {
            throw new ArgumentException("y must not be null");
        }

        if (holes == null)
        {
            throw new ArgumentException("holes must not be null");
        }

        if (x.Length != y.Length)
        {
            throw new ArgumentException("x and y must be equal length");
        }

        if (x.Length < 4)
        {
            throw new ArgumentException("at least 4 polygon points required");
        }

        if (x[0] != x[x.Length - 1])
        {
            throw new ArgumentException("first and last points of the polygon must be the same (it must close itself): x[0]=" + x[0] + " x[" + (x.Length - 1) + "]=" + x[x.Length - 1]);
        }

        if (y[0] != y[y.Length - 1])
        {
            throw new ArgumentException("first and last points of the polygon must be the same (it must close itself): y[0]=" + y[0] + " y[" + (y.Length - 1) + "]=" + y[y.Length - 1]);
        }

        for (int i = 0; i < holes.Length; i++)
        {
            XYPolygon inner = holes[i];
            if (inner.holes.Length > 0)
            {
                throw new ArgumentException("holes may not contain holes: polygons may not nest.");
            }
        }

        this.x = (float[])x.Clone();
        this.y = (float[])y.Clone();
        this.holes = (XYPolygon[])holes.Clone();
        // compute bounding box
        float minX = CheckVal(x[0]);
        float maxX = x[0];
        float minY = CheckVal(y[0]);
        float maxY = y[0];
        double windingSum = 0D;
        int numPts = x.Length - 1;
        for (int i = 1, j = 0; i < numPts; j = i++)
        {
            minX = Math.Min(CheckVal(x[i]), minX);
            maxX = Math.Max(x[i], maxX);
            minY = Math.Min(CheckVal(y[i]), minY);
            maxY = Math.Max(y[i], maxY);
            // compute signed area
            windingSum += (x[j] - x[numPts]) * (y[i] - y[numPts]) - (y[j] - y[numPts]) * (x[i] - x[numPts]);
        }

        this.minX = minX;
        this.maxX = maxX;
        this.minY = minY;
        this.maxY = maxY;
        this.windingOrder = (windingSum < 0) ? GeoUtils.WindingOrder.Ccw : GeoUtils.WindingOrder.Cw;
    }

    /// <summary>
    /// returns the number of vertex points
    /// </summary>
    public int NumPoints()
    {
        return x.Length;
    }

    /// <summary>
    /// Returns a copy of the internal x array
    /// </summary>
    public float[] GetPolyX()
    {
        return (float[])x.Clone();
    }

    /// <summary>
    /// Returns x value at given index
    /// </summary>
    public float GetPolyX(int vertex)
    {
        return x[vertex];
    }

    /// <summary>
    /// Returns a copy of the internal y array
    /// </summary>
    public float[] GetPolyY()
    {
        return (float[])y.Clone();
    }

    /// <summary>
    /// Returns y value at given index
    /// </summary>
    public float GetPolyY(int vertex)
    {
        return y[vertex];
    }

    /// <summary>
    /// Returns a copy of the internal holes array
    /// </summary>
    public XYPolygon[] GetHoles()
    {
        return (XYPolygon[])holes.Clone();
    }

    internal XYPolygon GetHole(int i)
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
        result = prime * result + Arrays.GetHashCode(x);
        result = prime * result + Arrays.GetHashCode(y);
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
        XYPolygon other = (XYPolygon)obj;
        if (!Arrays.Equals(holes, other.holes))
            return false;
        if (!Arrays.Equals(x, other.x))
            return false;
        if (!Arrays.Equals(y, other.y))
            return false;
        return true;
    }

    public static string VerticesToGeoJSON(float[] xs, float[] ys)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('[');
        for (int i = 0; i < xs.Length; i++)
        {
            sb.Append("[").Append(JavaText.Format(xs[i])).Append(", ").Append(JavaText.Format(ys[i])).Append("]");
            if (i != xs.Length - 1)
            {
                sb.Append(", ");
            }
        }

        sb.Append(']');
        return sb.ToString();
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("XYPolygon");
        for (int i = 0; i < x.Length; i++)
        {
            sb.Append("[").Append(x[i]).Append(", ").Append(y[i]).Append("] ");
        }

        if (holes.Length > 0)
        {
            sb.Append(", holes=");
            sb.Append(Arrays.ToString(holes));
        }

        return sb.ToString();
    }
}
