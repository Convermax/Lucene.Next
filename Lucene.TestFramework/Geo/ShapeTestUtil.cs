using Lucene.Geo;
using Lucene.Tests.Util;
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
public class ShapeTestUtil
{
    /// <summary>
    /// returns next pseudorandom polygon
    /// </summary>
    public static XYPolygon NextPolygon()
    {
        Random random = Random();
        if (random.NextBoolean())
        {
            return SurpriseMePolygon(random);
        }
        else if (LuceneTestCase.TEST_NIGHTLY && random.NextInt(10) == 1)
        {
            // this poly is slow to create ... only do it 10% of the time:
            while (true)
            {
                int gons = TestUtil.NextInt(random, 4, 500);
                // So the poly can cover at most 50% of the earth's surface:
                double radius = random.NextDouble() * 0.5 * float.MaxValue + 1.0;
                try
                {
                    return CreateRegularPolygon(NextFloat(random), NextFloat(random), radius, gons);
                }
                catch (ArgumentException _)
                {
                }
            }
        }

        XYRectangle box = NextBox(random);
        if (random.NextBoolean())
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

    public static XYPoint NextXYPoint()
    {
        Random random = Random();
        float x = NextFloat(random);
        float y = NextFloat(random);
        return new XYPoint(x, y);
    }

    public static XYLine NextLine()
    {
        XYPolygon poly = ShapeTestUtil.NextPolygon();
        float[] x = new float[poly.NumPoints() - 1];
        float[] y = new float[x.Length];
        for (int i = 0; i < x.Length; ++i)
        {
            x[i] = poly.GetPolyX(i);
            y[i] = poly.GetPolyY(i);
        }

        return new XYLine(x, y);
    }

    public static XYCircle NextCircle()
    {
        Random random = Random();
        float x = NextFloat(random);
        float y = NextFloat(random);
        float radius = 0;
        while (radius == 0)
        {
            radius = Random().NextFloat() * float.MaxValue / 2;
        }

        if (Asserts.Enabled && !(radius != 0))
            throw new InvalidOperationException("radius!=0");
        return new XYCircle(x, y, radius);
    }

    private static XYPolygon TrianglePolygon(XYRectangle box)
    {
        float[] polyX = new float[4];
        float[] polyY = new float[4];
        polyX[0] = box.minX;
        polyY[0] = box.minY;
        polyX[1] = box.maxX;
        polyY[1] = box.minY;
        polyX[2] = box.maxX;
        polyY[2] = box.maxY;
        polyX[3] = box.minX;
        polyY[3] = box.minY;
        return new XYPolygon(polyX, polyY);
    }

    public static XYRectangle NextBox(Random random)
    {
        // prevent lines instead of boxes
        float x0 = NextFloat(random);
        float x1 = NextFloat(random);
        while (x0 == x1)
        {
            x1 = NextFloat(random);
        }

        // prevent lines instead of boxes
        float y0 = NextFloat(random);
        float y1 = NextFloat(random);
        while (y0 == y1)
        {
            y1 = NextFloat(random);
        }

        if (x1 < x0)
        {
            float x = x0;
            x0 = x1;
            x1 = x;
        }

        if (y1 < y0)
        {
            float y = y0;
            y0 = y1;
            y1 = y;
        }

        return new XYRectangle(x0, x1, y0, y1);
    }

    private static XYPolygon BoxPolygon(XYRectangle box)
    {
        float[] polyX = new float[5];
        float[] polyY = new float[5];
        polyX[0] = box.minX;
        polyY[0] = box.minY;
        polyX[1] = box.maxX;
        polyY[1] = box.minY;
        polyX[2] = box.maxX;
        polyY[2] = box.maxY;
        polyX[3] = box.minX;
        polyY[3] = box.maxY;
        polyX[4] = box.minX;
        polyY[4] = box.minY;
        return new XYPolygon(polyX, polyY);
    }

    private static XYPolygon SurpriseMePolygon(Random random)
    {
        while (true)
        {
            float centerX = NextFloat(random);
            float centerY = NextFloat(random);
            double radius = 0.1 + 20 * random.NextDouble();
            double radiusDelta = random.NextDouble();
            List<float> xList = new List<float>();
            List<float> yList = new List<float>();
            double angle = 0.0;
            while (true)
            {
                angle += random.NextDouble() * 40.0;
                if (angle > 360)
                {
                    break;
                }

                double len = radius * (1.0 - radiusDelta + radiusDelta * random.NextDouble());
                float maxX = StrictMath.Min(StrictMath.Abs(float.MaxValue - centerX), StrictMath.Abs(-float.MaxValue - centerX));
                float maxY = StrictMath.Min(StrictMath.Abs(float.MaxValue - centerY), StrictMath.Abs(-float.MaxValue - centerY));
                len = StrictMath.Min(len, StrictMath.Min(maxX, maxY));
                float x = (float)((centerX + len * Math.Cos(MathUtils.ToRadians(angle))));
                float y = (float)((centerY + len * Math.Sin(MathUtils.ToRadians(angle))));
                xList.Add(x);
                yList.Add(y);
            }

            // close it
            xList.Add(xList[0]);
            yList.Add(yList[0]);
            float[] xArray = new float[xList.Count];
            float[] yArray = new float[yList.Count];
            for (int i = 0; i < xList.Count; i++)
            {
                xArray[i] = xList[i];
                yArray[i] = yList[i];
            }

            return new XYPolygon(xArray, yArray);
        }
    }

    /// <summary>
    /// Makes an n-gon, centered at the provided x/y, and each vertex approximately distanceMeters away
    /// from the center.
    /// 
    /// <p>Do not invoke me across the dateline or a pole!!
    /// </summary>
    public static XYPolygon CreateRegularPolygon(double centerX, double centerY, double radius, int gons)
    {
        double maxX = StrictMath.Min(StrictMath.Abs(float.MaxValue - centerX), StrictMath.Abs(-float.MaxValue - centerX));
        double maxY = StrictMath.Min(StrictMath.Abs(float.MaxValue - centerY), StrictMath.Abs(-float.MaxValue - centerY));
        radius = StrictMath.Min(radius, StrictMath.Min(maxX, maxY));
        float[][] result = new float[2][];
        result[0] = new float[gons + 1];
        result[1] = new float[gons + 1];
        // System.out.println("make gon=" + gons);
        for (int i = 0; i < gons; i++)
        {
            double angle = 360.0 - i * (360.0 / gons);
            // System.out.println("  angle " + angle);
            double x = Math.Cos(StrictMath.ToRadians(angle));
            double y = Math.Sin(StrictMath.ToRadians(angle));
            result[0][i] = (float)((centerY + y * radius));
            result[1][i] = (float)((centerX + x * radius));
        }

        // close poly
        result[0][gons] = result[0][0];
        result[1][gons] = result[1][0];
        return new XYPolygon(result[0], result[1]);
    }

    public static float NextFloat(Random random)
    {
        return BiasedNumbers.RandomFloatBetween(random, -float.MaxValue, float.MaxValue);
    }

    /// <summary>
    /// Keep it simple, we don't need to take arbitrary Random for geo tests
    /// </summary>
    private static Random Random()
    {
        return LuceneTestCase.NonAssertingRandom(LuceneTestCase.Random());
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
    public static bool ContainsSlowly(XYPolygon polygon, double x, double y)
    {
        if (polygon.GetHoles().Length > 0)
        {
            throw new NotSupportedException("this testing method does not support holes");
        }

        double[] polyXs = XYEncodingUtils.FloatArrayToDoubleArray(polygon.GetPolyX());
        double[] polyYs = XYEncodingUtils.FloatArrayToDoubleArray(polygon.GetPolyY());
        // bounding box check required due to rounding errors (we don't solve that problem)
        if (x < polygon.minX || x > polygon.maxX || y < polygon.minY || y > polygon.maxY)
        {
            return false;
        }

        bool c = false;
        int i, j;
        int nvert = polyYs.Length;
        double[] vertY = polyYs;
        double[] vertX = polyXs;
        double testy = y;
        double testx = x;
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
}