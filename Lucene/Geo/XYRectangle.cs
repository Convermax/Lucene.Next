using static Lucene.Geo.XYEncodingUtils;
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

namespace Lucene.Geo;
public sealed class XYRectangle : XYGeometry
{
    /// <summary>
    /// minimum x value
    /// </summary>
    public readonly float minX;
    /// <summary>
    /// minimum y value
    /// </summary>
    public readonly float maxX;
    /// <summary>
    /// maximum x value
    /// </summary>
    public readonly float minY;
    /// <summary>
    /// maximum y value
    /// </summary>
    public readonly float maxY;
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

        this.minX = CheckVal(minX);
        this.maxX = CheckVal(maxX);
        this.minY = CheckVal(minY);
        this.maxY = CheckVal(maxY);
    }

    public override Component2D ToComponent2D()
    {
        return Rectangle2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        XYRectangle rectangle = (XYRectangle)(o);
        if (FloatUtils.Compare(rectangle.minX, minX) != 0)
            return false;
        if (FloatUtils.Compare(rectangle.minY, minY) != 0)
            return false;
        if (FloatUtils.Compare(rectangle.maxX, maxX) != 0)
            return false;
        return FloatUtils.Compare(rectangle.maxY, maxY) == 0;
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
        temp = FloatUtils.FloatToIntBits(minX);
        result = (int)((temp ^ (temp >>> 32)));
        temp = FloatUtils.FloatToIntBits(minY);
        result = 31 * result + (int)((temp ^ (temp >>> 32)));
        temp = FloatUtils.FloatToIntBits(maxX);
        result = 31 * result + (int)((temp ^ (temp >>> 32)));
        temp = FloatUtils.FloatToIntBits(maxY);
        result = 31 * result + (int)((temp ^ (temp >>> 32)));
        return result;
    }

    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append("XYRectangle(x=");
        b.Append(JavaText.Format(minX));
        b.Append(" TO ");
        b.Append(JavaText.Format(maxX));
        b.Append(" y=");
        b.Append(JavaText.Format(minY));
        b.Append(" TO ");
        b.Append(JavaText.Format(maxY));
        b.Append(")");
        return b.ToString();
    }
}