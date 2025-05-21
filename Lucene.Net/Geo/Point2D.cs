using static Org.Apache.Lucene.Geo.GeoUtils;
using Org.Apache.Lucene.Index;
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
internal sealed class Point2D : Component2D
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
        if (Component2D.ContainsPoint(x, y, minX, maxX, minY, maxY))
        {
            return PointValues.Relation.CELL_CROSSES_QUERY;
        }

        return PointValues.Relation.CELL_OUTSIDE_QUERY;
    }

    public bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        return Component2D.ContainsPoint(x, y, minX, maxX, minY, maxY) && Orient(aX, aY, bX, bY, x, y) == 0;
    }

    public bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        return Component2D.PointInTriangle(minX, maxX, minY, maxY, x, y, aX, aY, bX, bY, cX, cY);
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
        if (Component2D.PointInTriangle(minX, maxX, minY, maxY, x, y, aX, aY, bX, bY, cX, cY))
        {
            return WithinRelation.CANDIDATE;
        }

        return WithinRelation.DISJOINT;
    }

    /// <summary>
    /// create a Point2D component tree from a LatLon point
    /// </summary>
    internal static Component2D Create(Point point)
    {
        // Points behave as rectangles
        double qLat = point.GetLat() == GeoUtils.MAX_LAT_INCL ? point.GetLat() : GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitudeCeil(point.GetLat()));
        double qLon = point.GetLon() == GeoUtils.MAX_LON_INCL ? point.GetLon() : GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitudeCeil(point.GetLon()));
        return new Point2D(qLon, qLat);
    }

    /// <summary>
    /// create a Point2D component tree from a XY point
    /// </summary>
    internal static Component2D Create(XYPoint xyPoint)
    {
        return new Point2D(xyPoint.GetX(), xyPoint.GetY());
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