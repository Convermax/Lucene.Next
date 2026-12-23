using static Lucene.Geo.GeoUtils;
using Lucene.Geo;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Geo.GeoUtils;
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

namespace Lucene.Tests.Geo;
public class GeoTestUtil
{
    /// <summary>
    /// returns next pseudorandom latitude (anywhere)
    /// </summary>
    public static double NextLatitude()
    {
        return NextDoubleInternal(MIN_LAT_INCL, MAX_LAT_INCL);
    }

    /// <summary>
    /// returns next pseudorandom longitude (anywhere)
    /// </summary>
    public static double NextLongitude()
    {
        return NextDoubleInternal(MIN_LON_INCL, MAX_LON_INCL);
    }

    /// <summary>
    /// Returns next double within range.
    /// 
    /// <p>Don't pass huge numbers or infinity or anything like that yet. may have bugs!
    /// </summary>
     // the goal is to adjust random number generation to test edges, create more duplicates, create
    // "one-offs" in floating point space, etc.
    // we do this by first picking a good "base value" (explicitly targeting edges, zero if allowed,
    // or "discrete values"). but it also
    // ensures we pick any double in the range and generally still produces randomish looking numbers.
    // then we sometimes perturb that by one ulp.
    private static double NextDoubleInternal(double low, double high)
    {
        if (Asserts.Enabled && !(low >= int.MinValue))
            throw new InvalidOperationException("low>=int.MinValue");
        if (Asserts.Enabled && !(high <= int.MaxValue))
            throw new InvalidOperationException("high<=int.MaxValue");
        if (Asserts.Enabled && !(double.IsFinite(low)))
            throw new InvalidOperationException("Double.IsFinite(low)");
        if (Asserts.Enabled && !(double.IsFinite(high)))
            throw new InvalidOperationException("Double.IsFinite(high)");
        if (Asserts.Enabled && !(high >= low))
            throw new InvalidOperationException("low=" + low + " high=" + high);
        // if they are equal, not much we can do
        if (low == high)
        {
            return low;
        }

        // first pick a base value.
        double baseValue;
        int surpriseMe = Random().NextInt(17);
        if (surpriseMe == 0)
        {
            // random bits
            long lowBits = NumericUtils.DoubleToSortableLong(low);
            long highBits = NumericUtils.DoubleToSortableLong(high);
            baseValue = NumericUtils.SortableLongToDouble(TestUtil.NextLong(Random(), lowBits, highBits));
        }
        else if (surpriseMe == 1)
        {
            // edge case
            baseValue = low;
        }
        else if (surpriseMe == 2)
        {
            // edge case
            baseValue = high;
        }
        else if (surpriseMe == 3 && low <= 0 && high >= 0)
        {
            // may trigger divide by 0
            baseValue = 0.0;
        }
        else if (surpriseMe == 4)
        {
            // divide up space into block of 360
            double delta = (high - low) / 360d;
            int block = Random().NextInt(360);
            baseValue = low + delta * block;
        }
        else
        {
            // distributed ~ evenly
            baseValue = low + (high - low) * Random().NextDouble();
        }

        if (Asserts.Enabled && !(baseValue >= low))
            throw new InvalidOperationException("baseValue>=low");
        if (Asserts.Enabled && !(baseValue <= high))
            throw new InvalidOperationException("baseValue<=high");
        // either return the base value or adjust it by 1 ulp in a random direction (if possible)
        int adjustMe = Random().NextInt(17);
        if (adjustMe == 0)
        {
            return MathUtils.NextAfter(adjustMe, high);
        }
        else if (adjustMe == 1)
        {
            return MathUtils.NextAfter(adjustMe, low);
        }
        else
        {
            return baseValue;
        }
    }

    /// <summary>
    /// returns next pseudorandom latitude, kinda close to {@code otherLatitude}
    /// </summary>
    private static double NextLatitudeNear(double otherLatitude, double delta)
    {
        delta = Math.Abs(delta);
        GeoUtils.CheckLatitude(otherLatitude);
        int surpriseMe = Random().NextInt(97);
        if (surpriseMe == 0)
        {
            // purely random
            return NextLatitude();
        }
        else if (surpriseMe < 49)
        {
            // upper half of region (the exact point or 1 ulp difference is still likely)
            return NextDoubleInternal(otherLatitude, Math.Min(90, otherLatitude + delta));
        }
        else
        {
            // lower half of region (the exact point or 1 ulp difference is still likely)
            return NextDoubleInternal(Math.Max(-90, otherLatitude - delta), otherLatitude);
        }
    }

    /// <summary>
    /// returns next pseudorandom longitude, kinda close to {@code otherLongitude}
    /// </summary>
    private static double NextLongitudeNear(double otherLongitude, double delta)
    {
        delta = Math.Abs(delta);
        GeoUtils.CheckLongitude(otherLongitude);
        int surpriseMe = Random().NextInt(97);
        if (surpriseMe == 0)
        {
            // purely random
            return NextLongitude();
        }
        else if (surpriseMe < 49)
        {
            // upper half of region (the exact point or 1 ulp difference is still likely)
            return NextDoubleInternal(otherLongitude, Math.Min(180, otherLongitude + delta));
        }
        else
        {
            // lower half of region (the exact point or 1 ulp difference is still likely)
            return NextDoubleInternal(Math.Max(-180, otherLongitude - delta), otherLongitude);
        }
    }

    /// <summary>
    /// returns next pseudorandom latitude, kinda close to {@code minLatitude/maxLatitude}
    /// <b>NOTE:</b>minLatitude/maxLatitude are merely guidelines. the returned value is sometimes
    /// outside of that range! this is to facilitate edge testing of lines
    /// </summary>
    private static double NextLatitudeBetween(double minLatitude, double maxLatitude)
    {
        if (Asserts.Enabled && !(maxLatitude >= minLatitude))
            throw new InvalidOperationException("maxLatitude>=minLatitude");
        GeoUtils.CheckLatitude(minLatitude);
        GeoUtils.CheckLatitude(maxLatitude);
        if (Random().NextInt(47) == 0)
        {
            // purely random
            return NextLatitude();
        }
        else
        {
            // extend the range by 1%
            double difference = (maxLatitude - minLatitude) / 100;
            double lower = Math.Max(-90, minLatitude - difference);
            double upper = Math.Min(90, maxLatitude + difference);
            return NextDoubleInternal(lower, upper);
        }
    }

    /// <summary>
    /// returns next pseudorandom longitude, kinda close to {@code minLongitude/maxLongitude}
    /// <b>NOTE:</b>minLongitude/maxLongitude are merely guidelines. the returned value is sometimes
    /// outside of that range! this is to facilitate edge testing of lines
    /// </summary>
    private static double NextLongitudeBetween(double minLongitude, double maxLongitude)
    {
        if (Asserts.Enabled && !(maxLongitude >= minLongitude))
            throw new InvalidOperationException("maxLongitude>=minLongitude");
        GeoUtils.CheckLongitude(minLongitude);
        GeoUtils.CheckLongitude(maxLongitude);
        if (Random().NextInt(47) == 0)
        {
            // purely random
            return NextLongitude();
        }
        else
        {
            // extend the range by 1%
            double difference = (maxLongitude - minLongitude) / 100;
            double lower = Math.Max(-180, minLongitude - difference);
            double upper = Math.Min(180, maxLongitude + difference);
            return NextDoubleInternal(lower, upper);
        }
    }

    /// <summary>
    /// Returns the next point around a line (more or less)
    /// </summary>
    private static double[] NextPointAroundLine(double lat1, double lon1, double lat2, double lon2)
    {
        double x1 = lon1;
        double x2 = lon2;
        double y1 = lat1;
        double y2 = lat2;
        double minX = Math.Min(x1, x2);
        double maxX = Math.Max(x1, x2);
        double minY = Math.Min(y1, y2);
        double maxY = Math.Max(y1, y2);
        if (minX == maxX)
        {
            return new double[]
            {
                NextLatitudeBetween(minY, maxY),
                NextLongitudeNear(minX, 0.01 * (maxY - minY))
            };
        }
        else if (minY == maxY)
        {
            return new double[]
            {
                NextLatitudeNear(minY, 0.01 * (maxX - minX)),
                NextLongitudeBetween(minX, maxX)
            };
        }
        else
        {
            double x = NextLongitudeBetween(minX, maxX);
            double y = (y1 - y2) / (x1 - x2) * (x - x1) + y1;
            if (double.IsFinite(y) == false)
            {
                // this can happen due to underflow when delta between x values is wonderfully tiny!
                y = Math.CopySign(90, x1);
            }

            double delta = (maxY - minY) * 0.01;
            // our formula may put the targeted Y out of bounds
            y = Math.Min(90, y);
            y = Math.Max(-90, y);
            return new double[]
            {
                NextLatitudeNear(y, delta),
                x
            };
        }
    }

    /// <summary>
    /// Returns next point (lat/lon) for testing near a Box. It may cross the dateline
    /// </summary>
    public static double[] NextPointNear(Rectangle rectangle)
    {
        if (rectangle.CrossesDateline())
        {
            // pick a "side" of the two boxes we really are
            if (Random().NextBoolean())
            {
                return NextPointNear(new Rectangle(rectangle.minLat, rectangle.maxLat, -180, rectangle.maxLon));
            }
            else
            {
                return NextPointNear(new Rectangle(rectangle.minLat, rectangle.maxLat, rectangle.minLon, 180));
            }
        }
        else
        {
            return NextPointNear(BoxPolygon(rectangle));
        }
    }

    /// <summary>
    /// Returns next point (lat/lon) for testing near a Polygon
    /// </summary>
     // see http://www-ma2.upc.es/geoc/Schirra-pointPolygon.pdf for more info on some of these
    // strategies
    public static double[] NextPointNear(Polygon polygon)
    {
        double[] polyLats = polygon.GetPolyLats();
        double[] polyLons = polygon.GetPolyLons();
        Polygon[] holes = polygon.GetHoles();
        // if there are any holes, target them aggressively
        if (holes.Length > 0 && Random().NextInt(3) == 0)
        {
            return NextPointNear(holes[Random().NextInt(holes.Length)]);
        }

        int surpriseMe = Random().NextInt(97);
        if (surpriseMe == 0)
        {
            // purely random
            return new double[]
            {
                NextLatitude(),
                NextLongitude()
            };
        }
        else if (surpriseMe < 5)
        {
            // purely random within bounding box
            return new double[]
            {
                NextLatitudeBetween(polygon.minLat, polygon.maxLat),
                NextLongitudeBetween(polygon.minLon, polygon.maxLon)
            };
        }
        else if (surpriseMe < 20)
        {
            // target a vertex
            int vertex = Random().NextInt(polyLats.Length - 1);
            return new double[]
            {
                NextLatitudeNear(polyLats[vertex], polyLats[vertex + 1] - polyLats[vertex]),
                NextLongitudeNear(polyLons[vertex], polyLons[vertex + 1] - polyLons[vertex])
            };
        }
        else if (surpriseMe < 30)
        {
            // target points around the bounding box edges
            Polygon container = BoxPolygon(new Rectangle(polygon.minLat, polygon.maxLat, polygon.minLon, polygon.maxLon));
            double[] containerLats = container.GetPolyLats();
            double[] containerLons = container.GetPolyLons();
            int startVertex = Random().NextInt(containerLats.Length - 1);
            return NextPointAroundLine(containerLats[startVertex], containerLons[startVertex], containerLats[startVertex + 1], containerLons[startVertex + 1]);
        }
        else
        {
            // target points around diagonals between vertices
            int startVertex = Random().NextInt(polyLats.Length - 1);
            // but favor edges heavily
            int endVertex = Random().NextBoolean() ? startVertex + 1 : Random().NextInt(polyLats.Length - 1);
            return NextPointAroundLine(polyLats[startVertex], polyLons[startVertex], polyLats[endVertex], polyLons[endVertex]);
        }
    }

    /// <summary>
    /// Returns next box for testing near a Polygon
    /// </summary>
    public static Rectangle NextBoxNear(Polygon polygon)
    {
        double[] point1;
        double[] point2;
        // if there are any holes, target them aggressively
        Polygon[] holes = polygon.GetHoles();
        if (holes.Length > 0 && Random().NextInt(3) == 0)
        {
            return NextBoxNear(holes[Random().NextInt(holes.Length)]);
        }

        int surpriseMe = Random().NextInt(97);
        if (surpriseMe == 0)
        {
            // formed from two interesting points
            point1 = NextPointNear(polygon);
            point2 = NextPointNear(polygon);
        }
        else
        {
            // formed from one interesting point: then random within delta.
            point1 = NextPointNear(polygon);
            point2 = new double[2];
            // now figure out a good delta: we use a rough heuristic, up to the length of an edge
            double[] polyLats = polygon.GetPolyLats();
            double[] polyLons = polygon.GetPolyLons();
            int vertex = Random().NextInt(polyLats.Length - 1);
            double deltaX = polyLons[vertex + 1] - polyLons[vertex];
            double deltaY = polyLats[vertex + 1] - polyLats[vertex];
            double edgeLength = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
            point2[0] = NextLatitudeNear(point1[0], edgeLength);
            point2[1] = NextLongitudeNear(point1[1], edgeLength);
        }

        // form a box from the two points
        double minLat = Math.Min(point1[0], point2[0]);
        double maxLat = Math.Max(point1[0], point2[0]);
        double minLon = Math.Min(point1[1], point2[1]);
        double maxLon = Math.Max(point1[1], point2[1]);
        return new Rectangle(minLat, maxLat, minLon, maxLon);
    }

    /// <summary>
    /// returns next pseudorandom box: can cross the 180th meridian
    /// </summary>
    public static Rectangle NextBox()
    {
        return NextBoxInternal(true);
    }

    /// <summary>
    /// returns next pseudorandom box: does not cross the 180th meridian
    /// </summary>
    public static Rectangle NextBoxNotCrossingDateline()
    {
        return NextBoxInternal(false);
    }

    /// <summary>
    /// Makes an n-gon, centered at the provided lat/lon, and each vertex approximately distanceMeters
    /// away from the center.
    /// 
    /// <p>Do not invoke me across the dateline or a pole!!
    /// </summary>
    public static Polygon CreateRegularPolygon(double centerLat, double centerLon, double radiusMeters, int gons)
    {
        double[][] result = new double[2][];
        result[0] = new double[gons + 1];
        result[1] = new double[gons + 1];
        // System.out.println("make gon=" + gons);
        for (int i = 0; i < gons; i++)
        {
            double angle = 360.0 - i * (360.0 / gons);
            // System.out.println("  angle " + angle);
            double x = Math.Cos(MathUtils.ToRadians(angle));
            double y = Math.Sin(MathUtils.ToRadians(angle));
            double factor = 2.0;
            double step = 1.0;
            int last = 0;
            // System.out.println("angle " + angle + " slope=" + slope);
            // Iterate out along one spoke until we hone in on the point that's nearly exactly
            // radiusMeters from the center:
            while (true)
            {
                // TODO: we could in fact cross a pole?  Just do what surpriseMePolygon does?
                double lat = centerLat + y * factor;
                GeoUtils.CheckLatitude(lat);
                double lon = centerLon + x * factor;
                GeoUtils.CheckLongitude(lon);
                double distanceMeters = SloppyMath.HaversinMeters(centerLat, centerLon, lat, lon);
                // System.out.println("  iter lat=" + lat + " lon=" + lon + " distance=" + distanceMeters +
                // " vs " + radiusMeters);
                if (Math.Abs(distanceMeters - radiusMeters) < 0.1)
                {
                    // Within 10 cm: close enough!
                    result[0][i] = lat;
                    result[1][i] = lon;
                    break;
                }

                if (distanceMeters > radiusMeters)
                {
                    // too big
                    // System.out.println("    smaller");
                    factor -= step;
                    if (last == 1)
                    {
                        // System.out.println("      half-step");
                        step /= 2.0;
                    }

                    last = -1;
                }
                else if (distanceMeters < radiusMeters)
                {
                    // too small
                    // System.out.println("    bigger");
                    factor += step;
                    if (last == -1)
                    {
                        // System.out.println("      half-step");
                        step /= 2.0;
                    }

                    last = 1;
                }
            }
        }

        // close poly
        result[0][gons] = result[0][0];
        result[1][gons] = result[1][0];
        return new Polygon(result[0], result[1]);
    }

    public static Point NextPoint()
    {
        double lat = NextLatitude();
        double lon = NextLongitude();
        return new Point(lat, lon);
    }

    public static Line NextLine()
    {
        Polygon p = NextPolygon();
        double[] lats = new double[p.NumPoints() - 1];
        double[] lons = new double[lats.Length];
        for (int i = 0; i < lats.Length; ++i)
        {
            lats[i] = p.GetPolyLat(i);
            lons[i] = p.GetPolyLon(i);
        }

        return new Line(lats, lons);
    }

    public static Circle NextCircle()
    {
        double lat = NextLatitude();
        double lon = NextLongitude();
        double radiusMeters = Random().NextDouble() * GeoUtils.EARTH_MEAN_RADIUS_METERS * Math.PI / 2.0 + 1.0;
        return new Circle(lat, lon, radiusMeters);
    }

    /// <summary>
    /// returns next pseudorandom polygon
    /// </summary>
    public static Polygon NextPolygon()
    {
        if (Random().NextBoolean())
        {
            return SurpriseMePolygon();
        }
        else if (Random().NextInt(10) == 1)
        {
            // this poly is slow to create ... only do it 10% of the time:
            while (true)
            {
                int gons = TestUtil.NextInt(Random(), 4, 500);
                // So the poly can cover at most 50% of the earth's surface:
                double radiusMeters = Random().NextDouble() * GeoUtils.EARTH_MEAN_RADIUS_METERS * Math.PI / 2.0 + 1.0;
                try
                {
                    return CreateRegularPolygon(NextLatitude(), NextLongitude(), radiusMeters, gons);
                }
                catch (ArgumentException _)
                {
                }
            }
        }

        Rectangle box = NextBoxInternal(false);
        if (Random().NextBoolean())
        {
            // box
            return BoxPolygon(box);
        }
        else
        {
            // triangle
            return TrianglePolygon(box);
        }
    }

    private static Rectangle NextBoxInternal(bool canCrossDateLine)
    {
        // prevent lines instead of boxes
        double lat0 = NextLatitude();
        double lat1 = NextLatitude();
        while (lat0 == lat1)
        {
            lat1 = NextLatitude();
        }

        // prevent lines instead of boxes
        double lon0 = NextLongitude();
        double lon1 = NextLongitude();
        while (lon0 == lon1)
        {
            lon1 = NextLongitude();
        }

        if (lat1 < lat0)
        {
            double x = lat0;
            lat0 = lat1;
            lat1 = x;
        }

        if (canCrossDateLine == false && lon1 < lon0)
        {
            double x = lon0;
            lon0 = lon1;
            lon1 = x;
        }

        return new Rectangle(lat0, lat1, lon0, lon1);
    }

    private static Polygon BoxPolygon(Rectangle box)
    {
        if (Asserts.Enabled && !(box.CrossesDateline() == false))
            throw new InvalidOperationException("box.CrossesDateline()==false");
        double[] polyLats = new double[5];
        double[] polyLons = new double[5];
        polyLats[0] = box.minLat;
        polyLons[0] = box.minLon;
        polyLats[1] = box.maxLat;
        polyLons[1] = box.minLon;
        polyLats[2] = box.maxLat;
        polyLons[2] = box.maxLon;
        polyLats[3] = box.minLat;
        polyLons[3] = box.maxLon;
        polyLats[4] = box.minLat;
        polyLons[4] = box.minLon;
        return new Polygon(polyLats, polyLons);
    }

    private static Polygon TrianglePolygon(Rectangle box)
    {
        if (Asserts.Enabled && !(box.CrossesDateline() == false))
            throw new InvalidOperationException("box.CrossesDateline()==false");
        double[] polyLats = new double[4];
        double[] polyLons = new double[4];
        polyLats[0] = box.minLat;
        polyLons[0] = box.minLon;
        polyLats[1] = box.maxLat;
        polyLons[1] = box.minLon;
        polyLats[2] = box.maxLat;
        polyLons[2] = box.maxLon;
        polyLats[3] = box.minLat;
        polyLons[3] = box.minLon;
        return new Polygon(polyLats, polyLons);
    }

    private static Polygon SurpriseMePolygon()
    {
        // repeat until we get a poly that doesn't cross dateline:
        
            while (true)
            {
            newPoly:
                // System.out.println("\nPOLY ITER");
                double centerLat = NextLatitude();
                double centerLon = NextLongitude();
                double radius = 0.1 + 20 * Random().NextDouble();
                double radiusDelta = Random().NextDouble();
                List<double> lats = new List<double>();
                List<double> lons = new List<double>();
                double angle = 0.0;
                while (true)
                {
                    angle += Random().NextDouble() * 40.0;
                    // System.out.println("  angle " + angle);
                    if (angle > 360)
                    {
                        break;
                    }

                    double len = radius * (1.0 - radiusDelta + radiusDelta * Random().NextDouble());
                    // System.out.println("    len=" + len);
                    double lat = centerLat + len * Math.Cos(MathUtils.ToRadians(angle));
                    double lon = centerLon + len * Math.Sin(MathUtils.ToRadians(angle));
                    if (lon <= GeoUtils.MIN_LON_INCL || lon >= GeoUtils.MAX_LON_INCL || lat > 90 || lat < -90)
                    {
                        // cannot cross dateline or pole: try again!
                        goto newPoly;
                    }

                    lats.Add(lat);
                if (lats.Count > 1000000)
                    Debugger.Launch();
                    lons.Add(lon); // System.out.println("    lat=" + lats.get(lats.size()-1) + " lon=" +
                // lons.get(lons.size()-1));
                }

                // close it
                lats.Add(lats[0]);
                lons.Add(lons[0]);
                double[] latsArray = new double[lats.Count];
                double[] lonsArray = new double[lons.Count];
                for (int i = 0; i < lats.Count; i++)
                {
                    latsArray[i] = lats[i];
                    lonsArray[i] = lons[i];
                }

                return new Polygon(latsArray, lonsArray);
            }
    }

    /// <summary>
    /// Keep it simple, we don't need to take arbitrary Random for geo tests
    /// </summary>
    private static Random Random()
    {
        return LuceneTestCase.NonAssertingRandom(LuceneTestCase.Random());
    }

    /// <summary>
    /// Returns svg of polygon for debugging.
    /// 
    /// <p>You can pass any number of objects: Polygon: polygon with optional holes Polygon[]: arrays
    /// of polygons for convenience Rectangle: for a box double[2]: as latitude,longitude for a point
    /// 
    /// <p>At least one object must be a polygon. The viewBox is formed around all polygons found in
    /// the arguments.
    /// </summary>
    public static string ToSVG(params object[] objects)
    {
        IList<object> flattened = new List<object>();
        foreach (object o in objects)
        {
            if (o is Polygon[])
            {
                flattened.AddAll(DummyArrays.AsList((Polygon[])(o)));
            }
            else
            {
                flattened.Add(o);
            }
        }

        // first compute bounding area of all the objects
        double minLat = double.PositiveInfinity;
        double maxLat = double.NegativeInfinity;
        double minLon = double.PositiveInfinity;
        double maxLon = double.NegativeInfinity;
        foreach (object o in flattened)
        {
            Rectangle r;
            if (o is Polygon)
            {
                r = Rectangle.FromPolygon(new Polygon[] { (Polygon)(o) });
                minLat = Math.Min(minLat, r.minLat);
                maxLat = Math.Max(maxLat, r.maxLat);
                minLon = Math.Min(minLon, r.minLon);
                maxLon = Math.Max(maxLon, r.maxLon);
            }
        }

        if (double.IsFinite(minLat) == false || double.IsFinite(maxLat) == false || double.IsFinite(minLon) == false || double.IsFinite(maxLon) == false)
        {
            throw new ArgumentException("you must pass at least one polygon");
        }

        // add some additional padding so we can really see what happens on the edges too
        double xpadding = (maxLon - minLon) / 64;
        double ypadding = (maxLat - minLat) / 64;
        // expand points to be this large
        double pointX = xpadding * 0.1;
        double pointY = ypadding * 0.1;
        StringBuilder sb = new StringBuilder();
        sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" height=\"640\" width=\"480\" viewBox=\"");
        sb.Append(minLon - xpadding).Append(" ").Append(90 - maxLat - ypadding).Append(" ").Append(maxLon - minLon + (2 * xpadding)).Append(" ").Append(maxLat - minLat + (2 * ypadding));
        sb.Append("\">\n");
        // encode each object
        foreach (object o in flattened)
        {
            // tostring
            if (o is double[] point)
            {
                sb.Append("<!-- point: ");
                sb.Append(point[0]).Append(',').Append(point[1]);
                sb.Append(" -->\n");
            }
            else
            {
                sb.Append("<!-- ").Append(o.GetType().GetSimpleName()).Append(": \n");
                sb.Append(o.ToString());
                sb.Append("\n-->\n");
            }

            Polygon gon;
            string style;
            string opacity;
            if (o is Rectangle)
            {
                gon = BoxPolygon((Rectangle)(o));
                style = "fill:lightskyblue;stroke:black;stroke-width:0.2%;stroke-dasharray:0.5%,1%;";
                opacity = "0.3";
            }
            else if (o is double[] pt)
            {
                gon = BoxPolygon(new Rectangle(Math.Max(-90, pt[0] - pointY), Math.Min(90, pt[0] + pointY), Math.Max(-180, pt[1] - pointX), Math.Min(180, pt[1] + pointX)));
                style = "fill:red;stroke:red;stroke-width:0.1%;";
                opacity = "0.7";
            }
            else
            {
                gon = (Polygon)(o);
                style = "fill:lawngreen;stroke:black;stroke-width:0.3%;";
                opacity = "0.5";
            }

            // polygon
            double[] polyLats = gon.GetPolyLats();
            double[] polyLons = gon.GetPolyLons();
            sb.Append("<polygon fill-opacity=\"").Append(opacity).Append("\" points=\"");
            for (int i = 0; i < polyLats.Length; i++)
            {
                if (i > 0)
                {
                    sb.Append(" ");
                }

                sb.Append(polyLons[i]).Append(",").Append(90 - polyLats[i]);
            }

            sb.Append("\" style=\"").Append(style).Append("\"/>\n");
            foreach (Polygon hole in gon.GetHoles())
            {
                double[] holeLats = hole.GetPolyLats();
                double[] holeLons = hole.GetPolyLons();
                sb.Append("<polygon points=\"");
                for (int i = 0; i < holeLats.Length; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(" ");
                    }

                    sb.Append(holeLons[i]).Append(",").Append(90 - holeLats[i]);
                }

                sb.Append("\" style=\"fill:lightgray\"/>\n");
            }
        }

        sb.Append("</svg>\n");
        return sb.ToString();
    }

    /// <summary>
    /// Simple slow point in polygon check (for testing)
    /// </summary>
     // direct port of PNPOLY C code (https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html)
    // this allows us to improve the code yet still ensure we have its properties
    // it is under the BSD license
    // (https://www.ecse.rpi.edu/~wrf/Research/Short_Notes/pnpoly.html#License%20to%20Use)
    //
    // Copyright (c) 1970-2003, Wm. Randolph Franklin
    //
    // Permission is hereby granted, free of charge, to any person obtaining a copy of this software
    // and associated
    // documentation files (the "Software"), to deal in the Software without restriction, including
    // without limitation
    // the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of
    // the Software, and
    // to permit persons to whom the Software is furnished to do so, subject to the following
    // conditions:
    //
    // 1. Redistributions of source code must retain the above copyright
    //    notice, this list of conditions and the following disclaimers.
    // 2. Redistributions in binary form must reproduce the above copyright
    //    notice in the documentation and/or other materials provided with
    //    the distribution.
    // 3. The name of W. Randolph Franklin may not be used to endorse or
    //    promote products derived from this Software without specific
    //    prior written permission.
    //
    // THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
    // BUT NOT LIMITED
    // TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN
    // NO EVENT SHALL
    // THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
    // IN AN ACTION OF
    // CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE
    // OR OTHER DEALINGS
    // IN THE SOFTWARE.
    public static bool ContainsSlowly(Polygon polygon, double latitude, double longitude)
    {
        if (polygon.GetHoles().Length > 0)
        {
            throw new NotSupportedException("this testing method does not support holes");
        }

        double[] polyLats = polygon.GetPolyLats();
        double[] polyLons = polygon.GetPolyLons();
        // bounding box check required due to rounding errors (we don't solve that problem)
        if (latitude < polygon.minLat || latitude > polygon.maxLat || longitude < polygon.minLon || longitude > polygon.maxLon)
        {
            return false;
        }

        bool c = false;
        int i, j;
        int nvert = polyLats.Length;
        double[] vertY = polyLats;
        double[] vertX = polyLons;
        double testy = latitude;
        double testx = longitude;
        for (i = 0, j = 1; j < nvert; ++i, ++j)
        {
            if (testy == vertY[j] && testy == vertY[i] || ((testy <= vertY[j] && testy >= vertY[i]) != (testy >= vertY[j] && testy <= vertY[i])))
            {
                if ((testx == vertX[j] && testx == vertX[i]) || ((testx <= vertX[j] && testx >= vertX[i]) != (testx >= vertX[j] && testx <= vertX[i]) && GeoUtils.Orient(vertX[i], vertY[i], vertX[j], vertY[j], testx, testy) == 0))
                {
                    // return true if point is on boundary
                    return true;
                }
                else if (((vertY[i] > testy) != (vertY[j] > testy)) && (testx < (vertX[j] - vertX[i]) * (testy - vertY[i]) / (vertY[j] - vertY[i]) + vertX[i]))
                {
                    c = !c;
                }
            }
        }

        return c;
    }

    /// <summary>
    /// reads a shape from file
    /// </summary>
    public static string ReadShape(string name)
    {
        return Loader.LOADER.ReadShape(name);
    }

    private class Loader
    {
        internal static readonly Loader LOADER = new Loader();
        internal virtual string ReadShape(string name)
        {
            System.IO.Stream @is = GetType().GetResourceAsStream($"Lucene.TestFramework.Util.{name}");
            if (@is == null)
            {
                throw new FileNotFoundException("classpath resource not found: " + name);
            }

            if (name.EndsWith(".gz", StringComparison.Ordinal))
            {
                @is = new GZIPInputStream(@is);
            }

            System.IO.StreamReader reader = new System.IO.StreamReader(@is, Encoding.UTF8);
            StringBuilder builder = new StringBuilder();
            reader.Lines().ForEach(((s) => builder.Append(s)));
            return builder.ToString();
        }
    }
}