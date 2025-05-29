using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Util;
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
internal class Circle2D : Component2D
{
    private readonly DistanceCalculator calculator;
    private Circle2D(DistanceCalculator calculator)
    {
        this.calculator = calculator;
    }

    public virtual double GetMinX()
    {
        return calculator.GetMinX();
    }

    public virtual double GetMaxX()
    {
        return calculator.GetMaxX();
    }

    public virtual double GetMinY()
    {
        return calculator.GetMinY();
    }

    public virtual double GetMaxY()
    {
        return calculator.GetMaxY();
    }

    public virtual bool Contains(double x, double y)
    {
        return calculator.Contains(x, y);
    }

    public virtual Org.Apache.Lucene.Index.PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
    {
        if (calculator.Disjoint(minX, maxX, minY, maxY))
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }

        if (calculator.Within(minX, maxX, minY, maxY))
        {
            return Relation.CELL_CROSSES_QUERY;
        }

        return calculator.Relate(minX, maxX, minY, maxY);
    }

    public virtual bool IntersectsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        if (calculator.Disjoint(minX, maxX, minY, maxY))
        {
            return false;
        }

        return Contains(aX, aY) || Contains(bX, bY) || calculator.IntersectsLine(aX, aY, bX, bY);
    }

    public virtual bool IntersectsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        if (calculator.Disjoint(minX, maxX, minY, maxY))
        {
            return false;
        }

        return Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY) || Component2D.PointInTriangle(minX, maxX, minY, maxY, calculator.GeX(), calculator.GetY(), aX, aY, bX, bY, cX, cY) || calculator.IntersectsLine(aX, aY, bX, bY) || calculator.IntersectsLine(bX, bY, cX, cY) || calculator.IntersectsLine(cX, cY, aX, aY);
    }

    public virtual bool ContainsLine(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY)
    {
        if (calculator.Disjoint(minX, maxX, minY, maxY))
        {
            return false;
        }

        return Contains(aX, aY) && Contains(bX, bY);
    }

    public virtual bool ContainsTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, double bX, double bY, double cX, double cY)
    {
        if (calculator.Disjoint(minX, maxX, minY, maxY))
        {
            return false;
        }

        return Contains(aX, aY) && Contains(bX, bY) && Contains(cX, cY);
    }

    public virtual WithinRelation WithinPoint(double x, double y)
    {
        return Contains(x, y) ? WithinRelation.NOTWITHIN : WithinRelation.DISJOINT;
    }

    public virtual WithinRelation WithinLine(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY)
    {
        if (calculator.Disjoint(minX, maxX, minY, maxY))
        {
            return WithinRelation.DISJOINT;
        }

        if (Contains(aX, aY) || Contains(bX, bY))
        {
            return WithinRelation.NOTWITHIN;
        }

        if (ab == true && calculator.IntersectsLine(aX, aY, bX, bY))
        {
            return WithinRelation.NOTWITHIN;
        }

        return WithinRelation.DISJOINT;
    }

    public virtual WithinRelation WithinTriangle(double minX, double maxX, double minY, double maxY, double aX, double aY, bool ab, double bX, double bY, bool bc, double cX, double cY, bool ca)
    {
        if (calculator.Disjoint(minX, maxX, minY, maxY))
        {
            return WithinRelation.DISJOINT;
        }

        // if any of the points is inside the circle then we cannot be within this
        // indexed shape
        if (Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY))
        {
            return WithinRelation.NOTWITHIN;
        }

        // we only check edges that belong to the original polygon. If we intersect any of them, then
        // we are not within.
        if (ab == true && calculator.IntersectsLine(aX, aY, bX, bY))
        {
            return WithinRelation.NOTWITHIN;
        }

        if (bc == true && calculator.IntersectsLine(bX, bY, cX, cY))
        {
            return WithinRelation.NOTWITHIN;
        }

        if (ca == true && calculator.IntersectsLine(cX, cY, aX, aY))
        {
            return WithinRelation.NOTWITHIN;
        }

        // check if center is within the triangle. This is the only check that returns this circle as a
        // candidate but that is ol
        // is fine as the center must be inside to be one of the triangles.
        if (Component2D.PointInTriangle(minX, maxX, minY, maxY, calculator.GeX(), calculator.GetY(), aX, aY, bX, bY, cX, cY) == true)
        {
            return WithinRelation.CANDIDATE;
        }

        return WithinRelation.DISJOINT;
    }

    private static bool IntersectsLine(double centerX, double centerY, double aX, double aY, double bX, double bY, DistanceCalculator calculator)
    {
        // Algorithm based on this thread :
        // https://stackoverflow.com/questions/3120357/get-closest-point-to-a-line
        double vectorAPX = centerX - aX;
        double vectorAPY = centerY - aY;
        double vectorABX = bX - aX;
        double vectorABY = bY - aY;
        double magnitudeAB = vectorABX * vectorABX + vectorABY * vectorABY;
        double dotProduct = vectorAPX * vectorABX + vectorAPY * vectorABY;
        double distance = dotProduct / magnitudeAB;
        if (distance < 0 || distance > 1)
        {
            return false;
        }

        double pX = aX + vectorABX * distance;
        double pY = aY + vectorABY * distance;
        double minX = StrictMath.Min(aX, bX);
        double minY = StrictMath.Min(aY, bY);
        double maxX = StrictMath.Max(aX, bX);
        double maxY = StrictMath.Max(aY, bY);
        if (pX >= minX && pX <= maxX && pY >= minY && pY <= maxY)
        {
            return calculator.Contains(pX, pY);
        }

        return false;
    }

    private interface DistanceCalculator
    {
        /// <summary>
        /// check if the point is within a distance
        /// </summary>
        bool Contains(double x, double y);
        /// <summary>
        /// check if the line is within a distance
        /// </summary>
        bool IntersectsLine(double aX, double aY, double bX, double bY);
        /// <summary>
        /// Relates this calculator to the provided bounding box
        /// </summary>
        Org.Apache.Lucene.Index.PointValues.Relation Relate(double minX, double maxX, double minY, double maxY);
        /// <summary>
        /// check if the bounding box is disjoint with this calculator bounding box
        /// </summary>
        bool Disjoint(double minX, double maxX, double minY, double maxY);
        /// <summary>
        /// check if the bounding box is contains this calculator bounding box
        /// </summary>
        bool Within(double minX, double maxX, double minY, double maxY);
        /// <summary>
        /// get min X of this calculator
        /// </summary>
        double GetMinX();
        /// <summary>
        /// get max X of this calculator
        /// </summary>
        double GetMaxX();
        /// <summary>
        /// get min Y of this calculator
        /// </summary>
        double GetMinY();
        /// <summary>
        /// get max Y of this calculator
        /// </summary>
        double GetMaxY();
        /// <summary>
        /// get center X
        /// </summary>
        double GeX();
        /// <summary>
        /// get center Y
        /// </summary>
        double GetY();
    }

    private class CartesianDistance : DistanceCalculator
    {
        private readonly double centerX;
        private readonly double centerY;
        private readonly double radiusSquared;
        private readonly XYRectangle rectangle;
        public CartesianDistance(float centerX, float centerY, float radius)
        {
            this.centerX = centerX;
            this.centerY = centerY;
            this.rectangle = XYRectangle.FromPointDistance(centerX, centerY, radius);
            // product performed with doubles
            this.radiusSquared = (double)(radius) * radius;
        }

        public virtual Org.Apache.Lucene.Index.PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
        {
            if (Component2D.ContainsPoint(centerX, centerY, minX, maxX, minY, maxY))
            {
                if (Contains(minX, minY) && Contains(maxX, minY) && Contains(maxX, maxY) && Contains(minX, maxY))
                {
                    // we are fully enclosed, collect everything within this subtree
                    return Relation.CELL_INSIDE_QUERY;
                }
            }
            else
            {
                // circle not fully inside, compute closest distance
                double sumOfSquaredDiffs = 0.0D;
                if (centerX < minX)
                {
                    double diff = minX - centerX;
                    sumOfSquaredDiffs += diff * diff;
                }
                else if (centerX > maxX)
                {
                    double diff = maxX - centerX;
                    sumOfSquaredDiffs += diff * diff;
                }

                if (centerY < minY)
                {
                    double diff = minY - centerY;
                    sumOfSquaredDiffs += diff * diff;
                }
                else if (centerY > maxY)
                {
                    double diff = maxY - centerY;
                    sumOfSquaredDiffs += diff * diff;
                }

                if (sumOfSquaredDiffs > radiusSquared)
                {
                    // disjoint
                    return Relation.CELL_OUTSIDE_QUERY;
                }
            }

            return Relation.CELL_CROSSES_QUERY;
        }

        public virtual bool Contains(double x, double y)
        {
            if (Component2D.ContainsPoint(x, y, rectangle.minX, rectangle.maxX, rectangle.minY, rectangle.maxY))
            {
                double diffX = x - this.centerX;
                double diffY = y - this.centerY;
                return diffX * diffX + diffY * diffY <= radiusSquared;
            }

            return false;
        }

        public virtual bool IntersectsLine(double aX, double aY, double bX, double bY)
        {
            return Circle2D.IntersectsLine(centerX, centerY, aX, aY, bX, bY, this);
        }

        public virtual bool Disjoint(double minX, double maxX, double minY, double maxY)
        {
            return Component2D.Disjoint(rectangle.minX, rectangle.maxX, rectangle.minY, rectangle.maxY, minX, maxX, minY, maxY);
        }

        public virtual bool Within(double minX, double maxX, double minY, double maxY)
        {
            return Component2D.Within(rectangle.minX, rectangle.maxX, rectangle.minY, rectangle.maxY, minX, maxX, minY, maxY);
        }

        public virtual double GetMinX()
        {
            return rectangle.minX;
        }

        public virtual double GetMaxX()
        {
            return rectangle.maxX;
        }

        public virtual double GetMinY()
        {
            return rectangle.minY;
        }

        public virtual double GetMaxY()
        {
            return rectangle.maxY;
        }

        public virtual double GeX()
        {
            return centerX;
        }

        public virtual double GetY()
        {
            return centerY;
        }
    }

    private class HaversinDistance : DistanceCalculator
    {
        internal readonly double centerLat;
        internal readonly double centerLon;
        internal readonly double sortKey;
        internal readonly double axisLat;
        internal readonly Rectangle rectangle;
        internal readonly bool crossesDateline;
        public HaversinDistance(double centerLon, double centerLat, double radius)
        {
            this.centerLat = centerLat;
            this.centerLon = centerLon;
            this.sortKey = GeoUtils.DistanceQuerySortKey(radius);
            this.axisLat = Rectangle.AxisLat(centerLat, radius);
            this.rectangle = Rectangle.FromPointDistance(centerLat, centerLon, radius);
            this.crossesDateline = rectangle.minLon > rectangle.maxLon;
        }

        public virtual Org.Apache.Lucene.Index.PointValues.Relation Relate(double minX, double maxX, double minY, double maxY)
        {
            return GeoUtils.Relate(minY, maxY, minX, maxX, centerLat, centerLon, sortKey, axisLat);
        }

        public virtual bool Contains(double x, double y)
        {
            if (crossesDateline)
            {
                if (Component2D.ContainsPoint(x, y, rectangle.minLon, GeoUtils.MAX_LON_INCL, rectangle.minLat, rectangle.maxLat) || Component2D.ContainsPoint(x, y, GeoUtils.MIN_LON_INCL, rectangle.maxLon, rectangle.minLat, rectangle.maxLat))
                {
                    return SloppyMath.HaversinSortKey(y, x, this.centerLat, this.centerLon) <= sortKey;
                }
            }
            else
            {
                if (Component2D.ContainsPoint(x, y, rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat))
                {
                    return SloppyMath.HaversinSortKey(y, x, this.centerLat, this.centerLon) <= sortKey;
                }
            }

            return false;
        }

        public virtual bool IntersectsLine(double aX, double aY, double bX, double bY)
        {
            if (Circle2D.IntersectsLine(centerLon, centerLat, aX, aY, bX, bY, this))
            {
                return true;
            }

            if (crossesDateline)
            {
                double newCenterLon = (centerLon > 0) ? centerLon - 360 : centerLon + 360;
                return Circle2D.IntersectsLine(newCenterLon, centerLat, aX, aY, bX, bY, this);
            }

            return false;
        }

        public virtual bool Disjoint(double minX, double maxX, double minY, double maxY)
        {
            if (crossesDateline)
            {
                return Component2D.Disjoint(rectangle.minLon, GeoUtils.MAX_LON_INCL, rectangle.minLat, rectangle.maxLat, minX, maxX, minY, maxY) && Component2D.Disjoint(GeoUtils.MIN_LON_INCL, rectangle.maxLon, rectangle.minLat, rectangle.maxLat, minX, maxX, minY, maxY);
            }
            else
            {
                return Component2D.Disjoint(rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat, minX, maxX, minY, maxY);
            }
        }

        public virtual bool Within(double minX, double maxX, double minY, double maxY)
        {
            if (crossesDateline)
            {
                return Component2D.Within(rectangle.minLon, GeoUtils.MAX_LON_INCL, rectangle.minLat, rectangle.maxLat, minX, maxX, minY, maxY) || Component2D.Within(GeoUtils.MIN_LON_INCL, rectangle.maxLon, rectangle.minLat, rectangle.maxLat, minX, maxX, minY, maxY);
            }
            else
            {
                return Component2D.Within(rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat, minX, maxX, minY, maxY);
            }
        }

        public virtual double GetMinX()
        {
            if (crossesDateline)
            {
                // Component2D does not support boxes that crosses the dateline
                return GeoUtils.MIN_LON_INCL;
            }

            return rectangle.minLon;
        }

        public virtual double GetMaxX()
        {
            if (crossesDateline)
            {
                // Component2D does not support boxes that crosses the dateline
                return GeoUtils.MAX_LON_INCL;
            }

            return rectangle.maxLon;
        }

        public virtual double GetMinY()
        {
            return rectangle.minLat;
        }

        public virtual double GetMaxY()
        {
            return rectangle.maxLat;
        }

        public virtual double GeX()
        {
            return centerLon;
        }

        public virtual double GetY()
        {
            return centerLat;
        }
    }

    /// <summary>
    /// Builds a XYCircle2D from XYCircle. Distance calculations are performed using cartesian
    /// distance.
    /// </summary>
    internal static Component2D Create(XYCircle circle)
    {
        DistanceCalculator calculator = new CartesianDistance(circle.GetX(), circle.GetY(), circle.GetRadius());
        return new Circle2D(calculator);
    }

    /// <summary>
    /// Builds a Circle2D from Circle. Distance calculations are performed using haversin distance.
    /// </summary>
    internal static Component2D Create(Circle circle)
    {
        DistanceCalculator calculator = new HaversinDistance(circle.GetLon(), circle.GetLat(), circle.GetRadius());
        return new Circle2D(calculator);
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