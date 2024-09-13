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
public class XYLine : XYGeometry
{
    /// <summary>
    /// array of x coordinates
    /// </summary>
    private readonly float[] x;
    /// <summary>
    /// array of y coordinates
    /// </summary>
    private readonly float[] y;
    /// <summary>
    /// minimum x of this line's bounding box
    /// </summary>
    public readonly float minX;
    /// <summary>
    /// maximum y of this line's bounding box
    /// </summary>
    public readonly float maxX;
    /// <summary>
    /// minimum y of this line's bounding box
    /// </summary>
    public readonly float minY;
    /// <summary>
    /// maximum y of this line's bounding box
    /// </summary>
    public readonly float maxY;
    /// <summary>
    /// Creates a new Line from the supplied X/Y array.
    /// </summary>
    public XYLine(float[] x, float[] y)
    {
        if (x == null)
        {
            throw new ArgumentException("x must not be null");
        }

        if (y == null)
        {
            throw new ArgumentException("y must not be null");
        }

        if (x.Length != y.Length)
        {
            throw new ArgumentException("x and y must be equal length");
        }

        if (x.Length < 2)
        {
            throw new ArgumentException("at least 2 line points required");
        }

        // compute bounding box
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = -float.MaxValue;
        float maxY = -float.MaxValue;
        for (int i = 0; i < x.Length; ++i)
        {
            minX = Math.Min(CheckVal(x[i]), minX);
            minY = Math.Min(CheckVal(y[i]), minY);
            maxX = Math.Max(x[i], maxX);
            maxY = Math.Max(y[i], maxY);
        }

        this.x = (float[])x.Clone();
        this.y = (float[])y.Clone();
        this.minX = minX;
        this.maxX = maxX;
        this.minY = minY;
        this.maxY = maxY;
    }

    /// <summary>
    /// returns the number of vertex points
    /// </summary>
    public virtual int NumPoints()
    {
        return x.Length;
    }

    /// <summary>
    /// Returns x value at given index
    /// </summary>
    public virtual float GetX(int vertex)
    {
        return x[vertex];
    }

    /// <summary>
    /// Returns y value at given index
    /// </summary>
    public virtual float GetY(int vertex)
    {
        return y[vertex];
    }

    /// <summary>
    /// Returns a copy of the internal x array
    /// </summary>
    public virtual float[] GetX()
    {
        return (float[])x.Clone();
    }

    /// <summary>
    /// Returns a copy of the internal y array
    /// </summary>
    public virtual float[] GetY()
    {
        return (float[])y.Clone();
    }

    protected override Component2D ToComponent2D()
    {
        return Line2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is XYLine line))
        {
            return false;
        }

        return DummyArrays.Equals(x, line.x) && DummyArrays.Equals(y, line.y);
    }

    public override int GetHashCode()
    {
        int result = DummyArrays.GetHashCode(x);
        result = 31 * result + DummyArrays.GetHashCode(y);
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("XYLine(");
        for (int i = 0; i < x.Length; i++)
        {
            sb.Append("[").Append(x[i]).Append(", ").Append(y[i]).Append("]");
        }

        sb.Append(')');
        return sb.ToString();
    }
}