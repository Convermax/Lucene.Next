using System.Text;
using static Lucene.Geo.XYEncodingUtils;

namespace Lucene.Geo;

/// <summary>
/// Represents a x/y cartesian rectangle.
/// </summary>
public sealed class XYRectangle : XYGeometry
{
    /// <summary>
    /// minimum x value
    /// </summary>
    public readonly float MinX;
    /// <summary>
    /// minimum y value
    /// </summary>
    public readonly float MaxX;
    /// <summary>
    /// maximum x value
    /// </summary>
    public readonly float MinY;
    /// <summary>
    /// maximum y value
    /// </summary>
    public readonly float MaxY;
    /// <summary>
    /// Constructs a bounding box by first validating the provided x and y coordinates
    /// </summary>
    public XYRectangle(float minX, float maxX, float minY, float maxY)
    {
        if (minX > maxX)
        {
            throw new ArgumentException("minX must be lower than maxX, got " + minX + " > " + maxX);
        }

        if (minY > maxY)
        {
            throw new ArgumentException("minY must be lower than maxY, got " + minY + " > " + maxY);
        }

        this.MinX = CheckVal(minX);
        this.MaxX = CheckVal(maxX);
        this.MinY = CheckVal(minY);
        this.MaxY = CheckVal(maxY);
    }

    protected internal override IComponent2D ToComponent2D()
    {
        return Rectangle2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        XYRectangle rectangle = (XYRectangle)o;
        if (FloatUtils.Compare(rectangle.MinX, MinX) != 0)
            return false;
        if (FloatUtils.Compare(rectangle.MinY, MinY) != 0)
            return false;
        if (FloatUtils.Compare(rectangle.MaxX, MaxX) != 0)
            return false;
        return FloatUtils.Compare(rectangle.MaxY, MaxY) == 0;
    }

    /// <summary>
    /// Compute Bounding Box for a circle in cartesian geometry
    /// </summary>
    public static XYRectangle FromPointDistance(float x, float y, float radius)
    {
        CheckVal(x);
        CheckVal(y);
        if (radius < 0)
        {
            throw new ArgumentException("radius must be bigger than 0, got " + radius);
        }

        if (float.IsFinite(radius) == false)
        {
            throw new ArgumentException("radius must be finite, got " + radius);
        }

        // LUCENE-9243: We round up the bounding box to avoid
        // numerical errors.
        float distanceBox = FloatUtils.NextUp(radius);
        float minX = Math.Max(-float.MaxValue, x - distanceBox);
        float maxX = Math.Min(float.MaxValue, x + distanceBox);
        float minY = Math.Max(-float.MaxValue, y - distanceBox);
        float maxY = Math.Min(float.MaxValue, y + distanceBox);
        return new XYRectangle(minX, maxX, minY, maxY);
    }

    public override int GetHashCode()
    {
        int result;
        long temp;
        temp = FloatUtils.FloatToIntBits(MinX);
        result = (int)(temp ^ (temp >>> 32));
        temp = FloatUtils.FloatToIntBits(MinY);
        result = 31 * result + (int)(temp ^ (temp >>> 32));
        temp = FloatUtils.FloatToIntBits(MaxX);
        result = 31 * result + (int)(temp ^ (temp >>> 32));
        temp = FloatUtils.FloatToIntBits(MaxY);
        result = 31 * result + (int)(temp ^ (temp >>> 32));
        return result;
    }

    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append("XYRectangle(x=");
        b.Append(JavaText.Format(MinX));
        b.Append(" TO ");
        b.Append(JavaText.Format(MaxX));
        b.Append(" y=");
        b.Append(JavaText.Format(MinY));
        b.Append(" TO ");
        b.Append(JavaText.Format(MaxY));
        b.Append(")");
        return b.ToString();
    }
}
