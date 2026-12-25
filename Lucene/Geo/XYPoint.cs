using System.Text;
using static Lucene.Geo.XYEncodingUtils;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Represents a point on the earth's surface. You can construct the point directly with <c>double</c> coordinates.
/// </para>
/// <para>
/// NOTES:
/// </para>
/// <list type="number">
/// <item><description>latitude/longitude values must be in decimal degrees.</description></item>
/// <item><description>For more advanced GeoSpatial indexing and query operations see the <c>spatial-extras</c>
///       module</description></item>
/// </list>
/// </summary>
public sealed class XYPoint : XYGeometry
{
    /// <summary>
    /// latitude coordinate
    /// </summary>
    private readonly float x;
    /// <summary>
    /// longitude coordinate
    /// </summary>
    private readonly float y;
    /// <summary>
    /// Creates a new Point from the supplied latitude/longitude.
    /// </summary>
    public XYPoint(float x, float y)
    {
        this.x = CheckVal(x);
        this.y = CheckVal(y);
    }

    /// <summary>
    /// Returns latitude value at given index
    /// </summary>
    public float GetX()
    {
        return x;
    }

    /// <summary>
    /// Returns longitude value at given index
    /// </summary>
    public float GetY()
    {
        return y;
    }

    protected internal override IComponent2D ToComponent2D()
    {
        return Point2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is XYPoint point))
        {
            return false;
        }

        return FloatUtils.Compare(point.x, x) == 0 && FloatUtils.Compare(point.y, y) == 0;
    }

    public override int GetHashCode()
    {
        int result = x.GetHashCode();
        result = 31 * result + y.GetHashCode();
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("XYPoint(");
        sb.Append(JavaText.Format(x));
        sb.Append(",");
        sb.Append(JavaText.Format(y));
        sb.Append(')');
        return sb.ToString();
    }
}
