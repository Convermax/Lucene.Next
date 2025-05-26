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
public interface Component2D
{
    /// <summary>
    /// min X value for the component *
    /// </summary>
    double GetMinX();
    /// <summary>
    /// max X value for the component *
    /// </summary>
    double GetMaxX();
    /// <summary>
    /// min Y value for the component *
    /// </summary>
    double GetMinY();
    /// <summary>
    /// max Y value for the component *
    /// </summary>
    double GetMaxY();
    /// <summary>
    /// relates this component2D with a point *
    /// </summary>
    bool Contains(double x, double y);
    /// <summary>
    /// relates this component2D with a bounding box *
    /// </summary>
    PointValues.Relation Relate(double minX, double maxX, double minY, double maxY);
    /// <summary>
    /// return true if this component2D intersects the provided line *
    /// </summary>
    bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY);
    /// <summary>
    /// return true if this component2D intersects the provided triangle *
    /// </summary>
    bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY);
    /// <summary>
    /// return true if this component2D contains the provided line *
    /// </summary>
    bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY);
    /// <summary>
    /// return true if this component2D contains the provided triangle *
    /// </summary>
    bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY);
    /// <summary>
    /// Used by withinTriangle to check the within relationship between a triangle and the query shape
    /// (e.g. if the query shape is within the triangle).
    /// </summary>
    internal enum WithinRelation
    {
        /// <summary>
        /// If the shape is a candidate for within. Typically this is return if the query shape is fully
        /// inside the triangle or if the query shape intersects only edges that do not belong to the
        /// original shape.
        /// </summary>
        CANDIDATE,
        /// <summary>
        /// The query shape intersects an edge that does belong to the original shape or any point of the
        /// triangle is inside the shape.
        /// </summary>
        NOTWITHIN,
        /// <summary>
        /// The query shape is disjoint with the triangle.
        /// </summary>
        DISJOINT
    }

    /// <summary>
    /// Compute the within relation of this component2D with a point *
    /// </summary>
    WithinRelation WithinPoint(double x, double y);
    /// <summary>
    /// Compute the within relation of this component2D with a line *
    /// </summary>
    WithinRelation WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY);
    /// <summary>
    /// Compute the within relation of this component2D with a triangle *
    /// </summary>
    WithinRelation WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca);
    /// <summary>
    /// return true if this component2D intersects the provided line *
    /// </summary>
    bool IntersectsLine(double aX, double aY, double bX, double bY)
    {
        double minY = StrictMath.Min(aY, bY);
        double minX = StrictMath.Min(aX, bX);
        double maxY = StrictMath.Max(aY, bY);
        double maxX = StrictMath.Max(aX, bX);
        return IntersectsLine(minX, maxX, minY, maxY, aX, aY, bX, bY);
    }

    /// <summary>
    /// return true if this component2D intersects the provided triangle *
    /// </summary>
    bool IntersectsTriangle(double aX, double aY, double bX, double bY, double cX, double cY)
    {
        double minY = StrictMath.Min(StrictMath.Min(aY, bY), cY);
        double minX = StrictMath.Min(StrictMath.Min(aX, bX), cX);
        double maxY = StrictMath.Max(StrictMath.Max(aY, bY), cY);
        double maxX = StrictMath.Max(StrictMath.Max(aX, bX), cX);
        return IntersectsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY);
    }

    /// <summary>
    /// return true if this component2D contains the provided line *
    /// </summary>
    bool ContainsLine(double aX, double aY, double bX, double bY)
    {
        double minY = StrictMath.Min(aY, bY);
        double minX = StrictMath.Min(aX, bX);
        double maxY = StrictMath.Max(aY, bY);
        double maxX = StrictMath.Max(aX, bX);
        return ContainsLine(minX, maxX, minY, maxY, aX, aY, bX, bY);
    }

    /// <summary>
    /// return true if this component2D contains the provided triangle *
    /// </summary>
    bool ContainsTriangle(double aX, double aY, double bX, double bY, double cX, double cY)
    {
        double minY = StrictMath.Min(StrictMath.Min(aY, bY), cY);
        double minX = StrictMath.Min(StrictMath.Min(aX, bX), cX);
        double maxY = StrictMath.Max(StrictMath.Max(aY, bY), cY);
        double maxX = StrictMath.Max(StrictMath.Max(aX, bX), cX);
        return ContainsTriangle(minX, maxX, minY, maxY, aX, aY, bX, bY, cX, cY);
    }

    /// <summary>
    /// Compute the within relation of this component2D with a triangle *
    /// </summary>
    WithinRelation WithinLine(double aX, double aY, bool ab, double bX, double bY)
    {
        double minY = StrictMath.Min(aY, bY);
        double minX = StrictMath.Min(aX, bX);
        double maxY = StrictMath.Max(aY, bY);
        double maxX = StrictMath.Max(aX, bX);
        return WithinLine(minX, maxX, minY, maxY, aX, aY, ab, bX, bY);
    }

    /// <summary>
    /// Compute the within relation of this component2D with a triangle *
    /// </summary>
    WithinRelation WithinTriangle(double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        double minY = StrictMath.Min(StrictMath.Min(aY, bY), cY);
        double minX = StrictMath.Min(StrictMath.Min(aX, bX), cX);
        double maxY = StrictMath.Max(StrictMath.Max(aY, bY), cY);
        double maxX = StrictMath.Max(StrictMath.Max(aX, bX), cX);
        return WithinTriangle(minX, maxX, minY, maxY, aX, aY, ab, bX, bY, bc, cX, cY, ca);
    }

    /// <summary>
    /// Compute whether the bounding boxes are disjoint *
    /// </summary>
    static bool Disjoint(double minX1, double maxX1, double minY1, double maxY1, double minX2, double maxX2, double minY2, double maxY2)
    {
        return (maxY1 < minY2 || minY1 > maxY2 || maxX1 < minX2 || minX1 > maxX2);
    }

    /// <summary>
    /// Compute whether the first bounding box 1 is within the second bounding box *
    /// </summary>
    static bool Within(double minX1, double maxX1, double minY1, double maxY1, double minX2, double maxX2, double minY2, double maxY2)
    {
        return (minY2 <= minY1 && maxY2 >= maxY1 && minX2 <= minX1 && maxX2 >= maxX1);
    }

    /// <summary>
    /// returns true if rectangle (defined by minX, maxX, minY, maxY) contains the X Y point
    /// </summary>
    static bool ContainsPoint(double x, double y, double minX, double maxX, double minY, double maxY)
    {
        return x >= minX && x <= maxX && y >= minY && y <= maxY;
    }

    /// <summary>
    /// Compute whether the given x, y point is in a triangle; uses the winding order method
    /// </summary>
    static bool PointInTriangle(double minX, double maxX, double minY, double maxY, double x, double y, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        // check the bounding box because if the triangle is degenerated, e.g points and lines, we need
        // to filter out
        // coplanar points that are not part of the triangle.
        if (x >= minX && x <= maxX && y >= minY && y <= maxY)
        {
            int a = Orient(x, y, aX, aY, bX, bY);
            int b = Orient(x, y, bX, bY, cX, cY);
            if (a == 0 || b == 0 || a < 0 == b < 0)
            {
                int c = Orient(x, y, cX, cY, aX, aY);
                return c == 0 || (c < 0 == (b < 0 || a < 0));
            }

            return false;
        }
        else
        {
            return false;
        }
    }
}