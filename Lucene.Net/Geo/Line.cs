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
public class Line : LatLonGeometry
{
    /// <summary>
    /// array of latitude coordinates
    /// </summary>
    private readonly double[] lats;
    /// <summary>
    /// array of longitude coordinates
    /// </summary>
    private readonly double[] lons;
    /// <summary>
    /// minimum latitude of this line's bounding box
    /// </summary>
    public readonly double minLat;
    /// <summary>
    /// maximum latitude of this line's bounding box
    /// </summary>
    public readonly double maxLat;
    /// <summary>
    /// minimum longitude of this line's bounding box
    /// </summary>
    public readonly double minLon;
    /// <summary>
    /// maximum longitude of this line's bounding box
    /// </summary>
    public readonly double maxLon;
    /// <summary>
    /// Creates a new Line from the supplied latitude/longitude array.
    /// </summary>
    public Line(double[] lats, double[] lons)
    {
        if (lats == null)
        {
            throw new ArgumentException("lats must not be null");
        }

        if (lons == null)
        {
            throw new ArgumentException("lons must not be null");
        }

        if (lats.Length != lons.Length)
        {
            throw new ArgumentException("lats and lons must be equal length");
        }

        if (lats.Length < 2)
        {
            throw new ArgumentException("at least 2 line points required");
        }

        // compute bounding box
        double minLat = lats[0];
        double minLon = lons[0];
        double maxLat = lats[0];
        double maxLon = lons[0];
        for (int i = 0; i < lats.Length; ++i)
        {
            GeoUtils.CheckLatitude(lats[i]);
            GeoUtils.CheckLongitude(lons[i]);
            minLat = Math.Min(lats[i], minLat);
            minLon = Math.Min(lons[i], minLon);
            maxLat = Math.Max(lats[i], maxLat);
            maxLon = Math.Max(lons[i], maxLon);
        }

        this.lats = (double[])lats.Clone();
        this.lons = (double[])lons.Clone();
        this.minLat = minLat;
        this.maxLat = maxLat;
        this.minLon = minLon;
        this.maxLon = maxLon;
    }

    /// <summary>
    /// returns the number of vertex points
    /// </summary>
    public virtual int NumPoints()
    {
        return lats.Length;
    }

    /// <summary>
    /// Returns latitude value at given index
    /// </summary>
    public virtual double GetLat(int vertex)
    {
        return lats[vertex];
    }

    /// <summary>
    /// Returns longitude value at given index
    /// </summary>
    public virtual double GetLon(int vertex)
    {
        return lons[vertex];
    }

    /// <summary>
    /// Returns a copy of the internal latitude array
    /// </summary>
    public virtual double[] GetLats()
    {
        return (double[])lats.Clone();
    }

    /// <summary>
    /// Returns a copy of the internal longitude array
    /// </summary>
    public virtual double[] GetLons()
    {
        return (double[])lons.Clone();
    }

    protected override Component2D ToComponent2D()
    {
        return Line2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is Line line))
        {
            return false;
        }

        return DummyArrays.Equals(lats, line.lats) && DummyArrays.Equals(lons, line.lons);
    }

    public override int GetHashCode()
    {
        int result = DummyArrays.GetHashCode(lats);
        result = 31 * result + DummyArrays.GetHashCode(lons);
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Line(");
        for (int i = 0; i < lats.Length; i++)
        {
            sb.Append("[").Append(lons[i]).Append(", ").Append(lats[i]).Append("]");
        }

        sb.Append(')');
        return sb.ToString();
    }

    /// <summary>
    /// prints lines as geojson
    /// </summary>
    public virtual string ToGeoJSON()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("[");
        sb.Append(Polygon.VerticesToGeoJSON(lats, lons));
        sb.Append("]");
        return sb.ToString();
    }
}