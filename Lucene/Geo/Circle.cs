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
public sealed class Circle : LatLonGeometry
{
    /// <summary>
    /// Center latitude of the circle in degrees (-90 to 90)
    /// </summary>
    private readonly double lat;
    /// <summary>
    /// Center longitude of the circle in degrees (-180 to 180)
    /// </summary>
    private readonly double lon;
    /// <summary>
    /// radius of the circle in meters
    /// </summary>
    private readonly double radiusMeters;
    /// <summary>
    /// Creates a new circle from the supplied latitude/longitude center and a radius in meters..
    /// </summary>
    public Circle(double lat, double lon, double radiusMeters)
    {
        GeoUtils.CheckLatitude(lat);
        GeoUtils.CheckLongitude(lon);
        if (double.IsFinite(radiusMeters) == false || radiusMeters < 0)
        {
            var radius = double.IsFinite(radiusMeters)
                ? radiusMeters.ToString("F1", CultureInfo.InvariantCulture)
                : radiusMeters.ToString(CultureInfo.InvariantCulture);
            throw new ArgumentException("radiusMeters: '" + radius + "' is invalid");
        }

        this.lat = lat;
        this.lon = lon;
        this.radiusMeters = radiusMeters;
    }

    /// <summary>
    /// Returns the center's latitude
    /// </summary>
    public double GetLat()
    {
        return lat;
    }

    /// <summary>
    /// Returns the center's longitude
    /// </summary>
    public double GetLon()
    {
        return lon;
    }

    /// <summary>
    /// Returns the radius in meters
    /// </summary>
    public double GetRadius()
    {
        return radiusMeters;
    }

    public override Component2D ToComponent2D()
    {
        return Circle2D.Create(this);
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is Circle circle))
        {
            return false;
        }

        return DoubleUtils.Compare(lat, circle.lat) == 0 && DoubleUtils.Compare(lon, circle.lon) == 0 && DoubleUtils.Compare(radiusMeters, circle.radiusMeters) == 0;
    }

    public override int GetHashCode()
    {
        int result = lat.GetHashCode();
        result = 31 * result + lon.GetHashCode();
        result = 31 * result + radiusMeters.GetHashCode();
        return result;
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Circle(");
        sb.Append("[" + lat.ToString(CultureInfo.InvariantCulture) + "," + lon.ToString(CultureInfo.InvariantCulture) + "]");
        sb.Append(" radius = " + radiusMeters.ToString(CultureInfo.InvariantCulture) + " meters");
        sb.Append(')');
        return sb.ToString();
    }
}