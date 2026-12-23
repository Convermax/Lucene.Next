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
using System.Globalization;

namespace Lucene.Geo;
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

    public override Component2D ToComponent2D()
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