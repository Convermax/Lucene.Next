using static Org.Apache.Lucene.Geo.XYEncodingUtils;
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
public sealed class XYPoint : XYGeometry
{
    /// <summary>
    /// latitude coordinate
    /// </summary>
    private readonly float x;
    /// <summary>
    /// longitude coordinate
    /// </summary>
    private readonly float y;
    /// <summary>
    /// Creates a new Point from the supplied latitude/longitude.
    /// </summary>
    public XYPoint(float x, float y)
    {
        this.x = CheckVal(x);
        this.y = CheckVal(y);
    }

    /// <summary>
    /// Returns latitude value at given index
    /// </summary>
    public float GetX()
    {
        return x;
    }

    /// <summary>
    /// Returns longitude value at given index
    /// </summary>
    public float GetY()
    {
        return y;
    }

    protected override Component2D ToComponent2D()
    {
        return Point2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is XYPoint))
            return false;
        XYPoint point = (XYPoint)(o);
        return Float.Compare(point.x, x) == 0 && Float.Compare(point.y, y) == 0;
    }

    public override int GetHashCode()
    {
        int result = Float.GetHashCode(x);
        result = 31 * result + Float.GetHashCode(y);
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("XYPoint(");
        sb.Append(x);
        sb.Append(",");
        sb.Append(y);
        sb.Append(')');
        return sb.ToString();
    }
}