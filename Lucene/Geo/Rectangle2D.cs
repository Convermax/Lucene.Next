using static Lucene.Geo.GeoEncodingUtils;
using Lucene.Index;
using static Lucene.Geo.Component2D;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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

namespace Lucene.Geo;
internal sealed class Rectangle2D : Component2D
{
    private readonly double minX;
    private readonly double maxX;
    private readonly double minY;
    private readonly double maxY;
    private Rectangle2D(double minX, double maxX, double minY, double maxY)
    {
        this.minX = minX;
        this.maxX = maxX;
        this.minY = minY;
        this.maxY = maxY;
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
        return Component2D.ContainsPoint(x, y, this.minX, this.maxX, this.minY, this.maxY);
    }

    public PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return PointValues.Relation.CELL_OUTSIDE_QUERY;
        }

        if (Component2D.Within(minX, maxX, minY, maxY, this.minX, this.maxX, this.minY, this.maxY))
        {
            return PointValues.Relation.CELL_INSIDE_QUERY;
        }

        return PointValues.Relation.CELL_CROSSES_QUERY;
    }

    public bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        return Contains(aX, aY) || Contains(bX, bY) || EdgesIntersect(aX, aY, bX, bY);
    }

    public bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return false;
        }

        return Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY) || Component2D.PointInTriangle(minX, maxX, minY, maxY, this.minX, this.minY, aX, aY, bX, bY, cX, cY) || EdgesIntersect(aX, aY, bX, bY) || EdgesIntersect(bX, bY, cX, cY) || EdgesIntersect(cX, cY, aX, aY);
    }

    public bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        return Component2D.Within(minX, maxX, minY, maxY, this.minX, this.maxX, this.minY, this.maxY);
    }

    public bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return Component2D.Within(minX, maxX, minY, maxY, this.minX, this.maxX, this.minY, this.maxY);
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

        if (ab == true && EdgesIntersect(aX, aY, bX, bY))
        {
            return WithinRelation.NOTWITHIN;
        }

        return WithinRelation.DISJOINT;
    }

    public WithinRelation WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        // Bounding boxes disjoint?
        if (Component2D.Disjoint(this.minX, this.maxX, this.minY, this.maxY, minX, maxX, minY, maxY))
        {
            return WithinRelation.DISJOINT;
        }

        // Points belong to the shape so if points are inside the rectangle then it cannot be within.
        if (Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY))
        {
            return WithinRelation.NOTWITHIN;
        }

        // If any of the edges intersects an edge belonging to the shape then it cannot be within.
        WithinRelation relation = WithinRelation.DISJOINT;
        if (EdgesIntersect(aX, aY, bX, bY) == true)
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

        if (EdgesIntersect(bX, bY, cX, cY) == true)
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

        if (EdgesIntersect(cX, cY, aX, aY) == true)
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

        // If any of the rectangle edges crosses a triangle edge that does not belong to the shape
        // then it is a candidate for within
        if (relation == WithinRelation.CANDIDATE)
        {
            return WithinRelation.CANDIDATE;
        }

        // Check if shape is within the triangle
        if (Component2D.PointInTriangle(minX, maxX, minY, maxY, this.minX, this.minY, aX, aY, bX, bY, cX, cY))
        {
            return WithinRelation.CANDIDATE;
        }

        return relation;
    }

    private bool EdgesIntersect(double aX, double aY, double bX, double bY)
    {
        // shortcut: check bboxes of edges are disjoint
        if (Math.Max(aX, bX) < minX || Math.Min(aX, bX) > maxX || Math.Min(aY, bY) > maxY || Math.Max(aY, bY) < minY)
        {
            return false;
        }

        return GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, minX, maxY, maxX, maxY) || GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, maxX, maxY, maxX, minY) || GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, maxX, minY, minX, minY) || GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, minX, minY, minX, maxY); // right
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is Rectangle2D that))
        {
            return false;
        }

        return DoubleUtils.Compare(minX, that.minX) == 0 && DoubleUtils.Compare(maxX, that.maxX) == 0 && DoubleUtils.Compare(minY, that.minY) == 0 && DoubleUtils.Compare(maxY, that.maxY) == 0;
    }

    public override int GetHashCode()
    {
        int result = Objects.Hash(minX, maxX, minY, maxY);
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Rectangle2D(x=");
        sb.Append(JavaText.Format(minX));
        sb.Append(" TO ");
        sb.Append(JavaText.Format(maxX));
        sb.Append(" y=");
        sb.Append(JavaText.Format(minY));
        sb.Append(" TO ");
        sb.Append(JavaText.Format(maxY));
        sb.Append(")");
        return sb.ToString();
    }

    /// <summary>
    /// create a component2D from the provided XY rectangle
    /// </summary>
    internal static Component2D Create(XYRectangle rectangle)
    {
        return new Rectangle2D(rectangle.minX, rectangle.maxX, rectangle.minY, rectangle.maxY);
    }

    private static readonly double MIN_LON_INCL_QUANTIZE = DecodeLongitude(MIN_LON_ENCODED);
    private static readonly double MAX_LON_INCL_QUANTIZE = DecodeLongitude(MAX_LON_ENCODED);
    /// <summary>
    /// create a component2D from the provided LatLon rectangle
    /// </summary>
    internal static Component2D Create(Rectangle rectangle)
    {
        // behavior of LatLonPoint.newBoxQuery()
        double minLongitude = rectangle.minLon;
        bool crossesDateline = rectangle.minLon > rectangle.maxLon;
        if (minLongitude == 180.0 && crossesDateline)
        {
            minLongitude = -180;
            crossesDateline = false;
        }

        // need to quantize!
        double qMinLat = DecodeLatitude(EncodeLatitudeCeil(rectangle.minLat));
        double qMaxLat = DecodeLatitude(EncodeLatitude(rectangle.maxLat));
        double qMinLon = DecodeLongitude(EncodeLongitudeCeil(minLongitude));
        double qMaxLon = DecodeLongitude(EncodeLongitude(rectangle.maxLon));
        if (crossesDateline)
        {
            // for rectangles that cross the dateline we need to create two components
            Component2D[] components = new Component2D[2];
            components[0] = new Rectangle2D(MIN_LON_INCL_QUANTIZE, qMaxLon, qMinLat, qMaxLat);
            components[1] = new Rectangle2D(qMinLon, MAX_LON_INCL_QUANTIZE, qMinLat, qMaxLat);
            return ComponentTree.Create(components);
        }
        else
        {
            return new Rectangle2D(qMinLon, qMaxLon, qMinLat, qMaxLat);
        }
    }

    Lucene.Geo.Component2D.WithinRelation Lucene.Geo.Component2D.WithinPoint(double x, double y)
    {
        return WithinPoint(x, y);
    }

    Lucene.Geo.Component2D.WithinRelation Lucene.Geo.Component2D.WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        return WithinLine(minX, maxX, minY, maxY, aX, aY, ab, bX, bY);
    }

    Lucene.Geo.Component2D.WithinRelation Lucene.Geo.Component2D.WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        return WithinTriangle(minX, maxX, minY, maxY, aX, aY, ab, bX, bY, bc, cX, cY, ca);
    }
}