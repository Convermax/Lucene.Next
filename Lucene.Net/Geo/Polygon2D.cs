using static Org.Apache.Lucene.Index.PointValues;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Geo;
internal sealed class Polygon2D : Component2D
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
    /// tree of holes, or null
    /// </summary>
    protected readonly Component2D holes;
    /// <summary>
    /// Edges of the polygon represented as a 2-d interval tree.
    /// </summary>
    internal readonly EdgeTree tree;
    private Polygon2D(double minX, double maxX, double minY, double maxY, double[] x, double[] y, Component2D holes)
    {
        this.minY = minY;
        this.maxY = maxY;
        this.minX = minX;
        this.maxX = maxX;
        this.holes = holes;
        this.tree = EdgeTree.CreateTree(x, y);
    }

    private Polygon2D(XYPolygon polygon, Component2D holes) : this(polygon.minX, polygon.maxX, polygon.minY, polygon.maxY, XYEncodingUtils.FloatArrayToDoubleArray(polygon.GetPolyX()), XYEncodingUtils.FloatArrayToDoubleArray(polygon.GetPolyY()), holes)
    {
    }

    private Polygon2D(Polygon polygon, Component2D holes) : this(polygon.minLon, polygon.maxLon, polygon.minLat, polygon.maxLat, polygon.GetPolyLons(), polygon.GetPolyLats(), holes)
    {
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

    /// <summary>
    /// Returns true if the point is contained within this polygon.
    /// 
    /// <p>See <a href="https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html">
    /// https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html</a> for more information.
    /// </summary>
    public bool Contains(double x, double y)
    {
        if (Component2D.ContainsPoint(x, y, minX, maxX, minY, maxY) && tree.Contains(x, y))
        {
            return holes == null || holes.Contains(x, y) == false;
        }

        return false;
    }

    public Org.Apache.Lucene.Index.PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }

        if (Component2D.Within(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        // check any holes
        if (holes != null)
        {
            Org.Apache.Lucene.Index.PointValues.Relation holeRelation = holes.Relate(minX, maxX, minY, maxY);
            if (holeRelation == Relation.CELL_CROSSES_QUERY)
            {
                return Relation.CELL_CROSSES_QUERY;
            }
            else if (holeRelation == Relation.CELL_INSIDE_QUERY)
            {
                return Relation.CELL_OUTSIDE_QUERY;
            }
        }

        // check each corner: if < 4 && > 0 are present, its cheaper than crossesSlowly
        int numCorners = NumberOfCorners(minX, maxX, minY, maxY);
        if (numCorners == 4)
        {
            if (tree.CrossesBox(minX, maxX, minY, maxY, true))
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            return Relation.CELL_INSIDE_QUERY;
        }
        else if (numCorners == 0)
        {
            if (Component2D.ContainsPoint(tree.x1, tree.y1, minX, maxX, minY, maxY))
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            if (tree.CrossesBox(minX, maxX, minY, maxY, true))
            {
                return Relation.CELL_CROSSES_QUERY;
            }

            return Relation.CELL_OUTSIDE_QUERY;
        }

        return Relation.CELL_CROSSES_QUERY;
    }

    public bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        if (Contains(aX, aY) || Contains(bX, bY) || tree.CrossesLine(minX, maxX, minY, maxY, aX, aY, bX, bY, true))
        {
            return holes == null || holes.ContainsLine(minX, maxX, minY, maxY, aX, aY, bX, bY) == false;
        }

        return false;
    }

    public bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        if (Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY) || Component2D.PointInTriangle(minX, maxX, minY, maxY, tree.x1, tree.y1, aX, aY, bX, bY, cX, cY) || tree.CrossesTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, true))
        {
            return holes == null || holes.ContainsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY) == false;
        }

        return false;
    }

    public bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        if (Contains(aX, aY) && Contains(bX, bY) && tree.CrossesLine(minX, maxX, minY, maxY, aX, aY, bX, bY, false) == false)
        {
            return holes == null || holes.IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY) == false;
        }

        return false;
    }

    public bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        if (Contains(aX, aY) && Contains(bX, bY) && Contains(cX, cY) && tree.CrossesTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY, false) == false)
        {
            return holes == null || holes.IntersectsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY) == false;
        }

        return false;
    }

    public WithinRelation WithinPoint(double x, double y)
    {
        return Contains(x, y) ? WithinRelation.NOTWITHIN : WithinRelation.DISJOINT;
    }

    public WithinRelation WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return WithinRelation.DISJOINT;
        }

        if (Contains(aX, aY) || Contains(bX, bY))
        {
            return WithinRelation.NOTWITHIN;
        }

        if (ab == true && tree.CrossesLine(minX, maxX, minY, maxY, aX, aY, bX, bY, true))
        {
            return WithinRelation.NOTWITHIN;
        }

        return WithinRelation.DISJOINT;
    }

    public WithinRelation WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return WithinRelation.DISJOINT;
        }

        // if any of the points is inside the polygon, the polygon cannot be within this indexed
        // shape because points belong to the original indexed shape.
        if (Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY))
        {
            return WithinRelation.NOTWITHIN;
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
        if (Component2D.PointInTriangle(minX, maxX, minY, maxY, tree.x1, tree.y1, aX, aY, bX, bY, cX, cY) == true)
        {
            return WithinRelation.CANDIDATE;
        }

        return relation;
    }

    // returns 0, 4, or something in between
    private int NumberOfCorners(double minX, double maxX, double minY, double maxY)
    {
        int containsCount = 0;
        if (Contains(minX, minY))
        {
            containsCount++;
        }

        if (Contains(maxX, minY))
        {
            containsCount++;
        }

        if (containsCount == 1)
        {
            return containsCount;
        }

        if (Contains(maxX, maxY))
        {
            containsCount++;
        }

        if (containsCount == 2)
        {
            return containsCount;
        }

        if (Contains(minX, maxY))
        {
            containsCount++;
        }

        return containsCount;
    }

    /// <summary>
    /// Builds a Polygon2D from LatLon polygon
    /// </summary>
    internal static Component2D Create(Polygon polygon)
    {
        Polygon[] gonHoles = polygon.GetHoles();
        Component2D holes = null;
        if (gonHoles.Length > 0)
        {
            holes = LatLonGeometry.Create(gonHoles);
        }

        return new Polygon2D(polygon, holes);
    }

    /// <summary>
    /// Builds a Polygon2D from XY polygon
    /// </summary>
    internal static Component2D Create(XYPolygon polygon)
    {
        XYPolygon[] gonHoles = polygon.GetHoles();
        Component2D holes = null;
        if (gonHoles.Length > 0)
        {
            holes = XYGeometry.Create(gonHoles);
        }

        return new Polygon2D(polygon, holes);
    }

    Org.Apache.Lucene.Geo.Component2D.WithinRelation Org.Apache.Lucene.Geo.Component2D.WithinPoint(double x, double y)
    {
        return WithinPoint(x, y);
    }

    Org.Apache.Lucene.Geo.Component2D.WithinRelation Org.Apache.Lucene.Geo.Component2D.WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        return WithinLine(minX, maxX, minY, maxY, aX, aY, ab, bX, bY);
    }

    Org.Apache.Lucene.Geo.Component2D.WithinRelation Org.Apache.Lucene.Geo.Component2D.WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        return WithinTriangle(minX, maxX, minY, maxY, aX, aY, ab, bX, bY, bc, cX, cY, ca);
    }
}