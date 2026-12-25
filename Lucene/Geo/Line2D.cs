using Lucene.Index;
using static Lucene.Geo.IComponent2D;
using static Lucene.Index.PointValues;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// 2D geo line implementation represented as a balanced interval tree of edges.
/// </para>
/// <para>
/// Line <c>Line2D</c> Construction takes <c>O(n log n)</c> time for sorting and tree
/// construction. relate() are <c>O(n)</c>, but for most practical lines are much
/// faster than brute force.
/// </para>
/// </summary>
internal sealed class Line2D : IComponent2D
{
    /// <summary>
    /// minimum Y of this geometry's bounding box area
    /// </summary>
    private readonly double minY;
    /// <summary>
    /// maximum Y of this geometry's bounding box area
    /// </summary>
    private readonly double maxY;
    /// <summary>
    /// minimum X of this geometry's bounding box area
    /// </summary>
    private readonly double minX;
    /// <summary>
    /// maximum X of this geometry's bounding box area
    /// </summary>
    private readonly double maxX;
    /// <summary>
    /// lines represented as a 2-d interval tree.
    /// </summary>
    private readonly EdgeTree tree;
    private Line2D(Line line)
    {
        this.minY = line.minLat;
        this.maxY = line.maxLat;
        this.minX = line.minLon;
        this.maxX = line.maxLon;
        this.tree = EdgeTree.CreateTree(line.GetLons(), line.GetLats());
    }

    private Line2D(XYLine line)
    {
        this.minY = line.minY;
        this.maxY = line.maxY;
        this.minX = line.minX;
        this.maxX = line.maxX;
        this.tree = EdgeTree.CreateTree(XYEncodingUtils.FloatArrayToDoubleArray(line.GetX()), XYEncodingUtils.FloatArrayToDoubleArray(line.GetY()));
    }

    public double GetMinX()
    {
        return minX;
    }

    public double GetMaxX()
    {
        return maxX;
    }

    public double GetMinY()
    {
        return minY;
    }

    public double GetMaxY()
    {
        return maxY;
    }

    public bool Contains(double x, double y)
    {
        if (IComponent2D.ContainsPoint(x, y, this.minX, this.maxX, this.minY, this.maxY))
        {
            return tree.IsPointOnLine(x, y);
        }

        return false;
    }

    public PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
    {
        if (IComponent2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }

        if (IComponent2D.Within(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        if (tree.CrossesBox(minX, maxX, minY, maxY, true))
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        return Relation.CELL_OUTSIDE_QUERY;
    }

    public bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        if (IComponent2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        return tree.CrossesLine(minX, maxX, minY, maxY, aX, aY, bX, bY, true);
    }

    public bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        if (IComponent2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        return IComponent2D.PointInTriangle(minX, maxX, minY, maxY, tree.x1, tree.y1, aX, aY, bX, bY, cX, cY) || tree.CrossesTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, true);
    }

    public bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        // can be improved?
        return false;
    }

    public bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return false;
    }

    public WithinRelation WithinPoint(double x, double y)
    {
        return Contains(x, y) ? WithinRelation.NOTWITHIN : WithinRelation.DISJOINT;
    }

    public WithinRelation WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        if (ab && IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY))
        {
            return WithinRelation.NOTWITHIN;
        }

        return WithinRelation.DISJOINT;
    }

    public WithinRelation WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        if (IComponent2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return WithinRelation.DISJOINT;
        }

        WithinRelation relation = WithinRelation.DISJOINT;
        // if any of the edges intersects an the edge belongs to the shape then it cannot be within.
        // if it only intersects edges that do not belong to the shape, then it is a candidate
        // we skip edges at the dateline to support shapes crossing it
        if (tree.CrossesLine(minX, maxX, minY, maxY, aX, aY, bX, bY, true))
        {
            if (ab == true)
            {
                return WithinRelation.NOTWITHIN;
            }
            else
            {
                relation = WithinRelation.CANDIDATE;
            }
        }

        if (tree.CrossesLine(minX, maxX, minY, maxY, bX, bY, cX, cY, true))
        {
            if (bc == true)
            {
                return WithinRelation.NOTWITHIN;
            }
            else
            {
                relation = WithinRelation.CANDIDATE;
            }
        }

        if (tree.CrossesLine(minX, maxX, minY, maxY, cX, cY, aX, aY, true))
        {
            if (ca == true)
            {
                return WithinRelation.NOTWITHIN;
            }
            else
            {
                relation = WithinRelation.CANDIDATE;
            }
        }

        // if any of the edges crosses and edge that does not belong to the shape
        // then it is a candidate for within
        if (relation == WithinRelation.CANDIDATE)
        {
            return WithinRelation.CANDIDATE;
        }

        // Check if shape is within the triangle
        if (IComponent2D.PointInTriangle(minX, maxX, minY, maxY, tree.x1, tree.y1, aX, aY, bX, bY, cX, cY) == true)
        {
            return WithinRelation.CANDIDATE;
        }

        return relation;
    }

    /// <summary>
    /// create a Line2D from the provided LatLon Linestring
    /// </summary>
    internal static IComponent2D Create(Line line)
    {
        return new Line2D(line);
    }

    /// <summary>
    /// create a Line2D from the provided XY Linestring
    /// </summary>
    internal static IComponent2D Create(XYLine line)
    {
        return new Line2D(line);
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
