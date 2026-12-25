using Lucene.Index;
using static Lucene.Geo.IComponent2D;
using static Lucene.Geo.GeoUtils;

namespace Lucene.Geo;

/// <summary>
/// 2D point implementation containing geo spatial logic.
/// </summary>
internal sealed class Point2D : IComponent2D
{
    private readonly double x;
    private readonly double y;
    private Point2D(double x, double y)
    {
        this.x = x;
        this.y = y;
    }

    public double GetMinX()
    {
        return x;
    }

    public double GetMaxX()
    {
        return x;
    }

    public double GetMinY()
    {
        return y;
    }

    public double GetMaxY()
    {
        return y;
    }

    public bool Contains(double x, double y)
    {
        return x == this.x && y == this.y;
    }

    public PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
    {
        if (IComponent2D.ContainsPoint(x, y, minX, maxX, minY, maxY))
        {
            return PointValues.Relation.CELL_CROSSES_QUERY;
        }

        return PointValues.Relation.CELL_OUTSIDE_QUERY;
    }

    public bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        return IComponent2D.ContainsPoint(x, y, minX, maxX, minY, maxY) && Orient(aX, aY, bX, bY, x, y) == 0;
    }

    public bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return IComponent2D.PointInTriangle(minX, maxX, minY, maxY, x, y, aX, aY, bX, bY, cX, cY);
    }

    public bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        return false;
    }

    public bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return false;
    }

    public WithinRelation WithinPoint(double x, double y)
    {
        return Contains(x, y) ? WithinRelation.CANDIDATE : WithinRelation.DISJOINT;
    }

    public WithinRelation WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        // can be improved?
        return IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY) ? WithinRelation.CANDIDATE : WithinRelation.DISJOINT;
    }

    public WithinRelation WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        if (IComponent2D.PointInTriangle(minX, maxX, minY, maxY, x, y, aX, aY, bX, bY, cX, cY))
        {
            return WithinRelation.CANDIDATE;
        }

        return WithinRelation.DISJOINT;
    }

    /// <summary>
    /// create a Point2D component tree from a LatLon point
    /// </summary>
    internal static IComponent2D Create(Point point)
    {
        // Points behave as rectangles
        double qLat = point.GetLat() == GeoUtils.MAX_LAT_INCL ? point.GetLat() : GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitudeCeil(point.GetLat()));
        double qLon = point.GetLon() == GeoUtils.MAX_LON_INCL ? point.GetLon() : GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitudeCeil(point.GetLon()));
        return new Point2D(qLon, qLat);
    }

    /// <summary>
    /// create a Point2D component tree from a XY point
    /// </summary>
    internal static IComponent2D Create(XYPoint xyPoint)
    {
        return new Point2D(xyPoint.GetX(), xyPoint.GetY());
    }

    IComponent2D.WithinRelation IComponent2D.WithinPoint(double x, double y)
    {
        return WithinPoint(x, y);
    }

    IComponent2D.WithinRelation IComponent2D.WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        return WithinLine(minX, maxX, minY, maxY, aX, aY, ab, bX, bY);
    }

    IComponent2D.WithinRelation IComponent2D.WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        return WithinTriangle(minX, maxX, minY, maxY, aX, aY, ab, bX, bY, bc, cX, cY, ca);
    }
}
