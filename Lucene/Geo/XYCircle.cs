using System.Text;
using static Lucene.Geo.XYEncodingUtils;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Represents a circle on the XY plane.
/// </para>
/// <para>
/// NOTES:
/// </para>
/// <list type="number">
/// <item><description>X/Y precision is float.</description></item>
/// <item><description>Radius precision is float.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class XYCircle : XYGeometry
{
    /// <summary>
    /// Center x
    /// </summary>
    private readonly float x;
    /// <summary>
    /// Center y
    /// </summary>
    private readonly float y;
    /// <summary>
    /// radius
    /// </summary>
    private readonly float radius;
    /// <summary>
    /// Creates a new circle from the supplied x/y center and radius.
    /// </summary>
    public XYCircle(float x, float y, float radius)
    {
        if (radius <= 0)
        {
            throw new ArgumentException("radius must be bigger than 0, got " + JavaText.Format(radius));
        }

        if (float.IsFinite(radius) == false)
        {
            throw new ArgumentException("radius must be finite, got " + JavaText.Format(radius));
        }

        this.x = CheckVal(x);
        this.y = CheckVal(y);
        this.radius = radius;
    }

    /// <summary>
    /// Returns the center's x
    /// </summary>
    public float GetX()
    {
        return x;
    }

    /// <summary>
    /// Returns the center's y
    /// </summary>
    public float GetY()
    {
        return y;
    }

    /// <summary>
    /// Returns the radius
    /// </summary>
    public float GetRadius()
    {
        return radius;
    }

    protected internal override IComponent2D ToComponent2D()
    {
        return Circle2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is XYCircle circle))
        {
            return false;
        }

        return FloatUtils.Compare(x, circle.x) == 0 && FloatUtils.Compare(y, circle.y) == 0 && FloatUtils.Compare(radius, circle.radius) == 0;
    }

    public override int GetHashCode()
    {
        int result = x.GetHashCode();
        result = 31 * result + y.GetHashCode();
        result = 31 * result + radius.GetHashCode();
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("XYCircle(");
        sb.Append("[" + JavaText.Format(x) + "," + JavaText.Format(y) + "]");
        sb.Append(" radius = " + JavaText.Format(radius));
        sb.Append(')');
        return sb.ToString();
    }
}
