using Lucene.Geo;
using Lucene.Util;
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
public class EarthDebugger
{
    internal readonly StringBuilder b = new StringBuilder();
    private int nextShape;
    private bool finished;
    public EarthDebugger()
    {
        b.Append("<!DOCTYPE HTML>\n");
        b.Append("<html>\n");
        b.Append("  <head>\n");
        b.Append("    <script src=\"http://www.webglearth.com/v2/api.js\"></script>\n");
        b.Append("    <script>\n");
        b.Append("      function initialize() {\n");
        b.Append("        var earth = new WE.map('earth_div');\n");
    }

    public EarthDebugger(double centerLat, double centerLon, double altitudeMeters)
    {
        b.Append("<!DOCTYPE HTML>\n");
        b.Append("<html>\n");
        b.Append("  <head>\n");
        b.Append("    <script src=\"http://www.webglearth.com/v2/api.js\"></script>\n");
        b.Append("    <script>\n");
        b.Append("      function initialize() {\n");
        b.Append("        var earth = new WE.map('earth_div', {center: [").Append(centerLat).Append(", ").Append(centerLon).Append("], altitude: ").Append(altitudeMeters).Append("});\n");
    }

    public virtual void AddPolygon(Polygon poly)
    {
        AddPolygon(poly, "#00ff00");
    }

    public virtual void AddPolygon(Polygon poly, string color)
    {
        string name = "poly" + nextShape;
        nextShape++;
        b.Append("        var ").Append(name).Append(" = WE.polygon([\n");
        double[] polyLats = poly.GetPolyLats();
        double[] polyLons = poly.GetPolyLons();
        for (int i = 0; i < polyLats.Length; i++)
        {
            b.Append("          [").Append(polyLats[i]).Append(", ").Append(polyLons[i]).Append("],\n");
        }

        b.Append("        ], {color: '").Append(color).Append("', fillColor: \"#000000\", fillOpacity: 0.0001});\n");
        b.Append("        ").Append(name).Append(".addTo(earth);\n");
        foreach (Polygon hole in poly.GetHoles())
        {
            AddPolygon(hole, "#ffffff");
        }
    }

    private static readonly double MAX_KM_PER_STEP = 100.0;
    // Web GL earth connects dots by tunneling under the earth, so we approximate a great circle by
    // sampling it, to minimize how deep in the
    // earth each segment tunnels:
    private int GetStepCount(double minLat, double maxLat, double minLon, double maxLon)
    {
        double distanceMeters = SloppyMath.HaversinMeters(minLat, minLon, maxLat, maxLon);
        return Math.Max(1, (int)(MathUtils.Round((distanceMeters / 1000.0) / MAX_KM_PER_STEP)));
    }

    // first point is inclusive, last point is exclusive!
    private void DrawSegment(double minLat, double maxLat, double minLon, double maxLon)
    {
        int steps = GetStepCount(minLat, maxLat, minLon, maxLon);
        for (int i = 0; i < steps; i++)
        {
            b.Append("          [").Append(minLat + (maxLat - minLat) * i / steps).Append(", ").Append(minLon + (maxLon - minLon) * i / steps).Append("],\n");
        }
    }

    public virtual void AddRect(double minLat, double maxLat, double minLon, double maxLon)
    {
        AddRect(minLat, maxLat, minLon, maxLon, "#ff0000");
    }

    public virtual void AddRect(double minLat, double maxLat, double minLon, double maxLon, string color)
    {
        string name = "rect" + nextShape;
        nextShape++;
        b.Append("        // lat: ").Append(minLat).Append(" TO ").Append(maxLat).Append("; lon: ").Append(minLon).Append(" TO ").Append(maxLon).Append("\n");
        b.Append("        var ").Append(name).Append(" = WE.polygon([\n");
        b.Append("          // min -> max lat, min lon\n");
        DrawSegment(minLat, maxLat, minLon, minLon);
        b.Append("          // max lat, min -> max lon\n");
        DrawSegment(maxLat, maxLat, minLon, maxLon);
        b.Append("          // max -> min lat, max lon\n");
        DrawSegment(maxLat, minLat, maxLon, maxLon);
        b.Append("          // min lat, max -> min lon\n");
        DrawSegment(minLat, minLat, maxLon, minLon);
        b.Append("          // min lat, min lon\n");
        b.Append("          [").Append(minLat).Append(", ").Append(minLon).Append("]\n");
        b.Append("        ], {color: \"").Append(color).Append("\", fillColor: \"").Append(color).Append("\"});\n");
        b.Append("        ").Append(name).Append(".addTo(earth);\n");
    }

    /// <summary>
    /// Draws a line a fixed latitude, spanning the min/max longitude
    /// </summary>
    public virtual void AddLatLine(double lat, double minLon, double maxLon)
    {
        string name = "latline" + nextShape;
        nextShape++;
        b.Append("        var ").Append(name).Append(" = WE.polygon([\n");
        double lon;
        int steps = GetStepCount(lat, minLon, lat, maxLon);
        for (lon = minLon; lon <= maxLon; lon += (maxLon - minLon) / steps)
        {
            b.Append("          [").Append(lat).Append(", ").Append(lon).Append("],\n");
        }

        b.Append("          [").Append(lat).Append(", ").Append(maxLon).Append("],\n");
        lon -= (maxLon - minLon) / steps;
        for (; lon >= minLon; lon -= (maxLon - minLon) / steps)
        {
            b.Append("          [").Append(lat).Append(", ").Append(lon).Append("],\n");
        }

        b.Append("        ], {color: \"#ff0000\", fillColor: \"#ffffff\", opacity: 1, fillOpacity: 0.0001});\n");
        b.Append("        ").Append(name).Append(".addTo(earth);\n");
    }

    /// <summary>
    /// Draws a line a fixed longitude, spanning the min/max latitude
    /// </summary>
    public virtual void AddLonLine(double minLat, double maxLat, double lon)
    {
        string name = "lonline" + nextShape;
        nextShape++;
        b.Append("        var ").Append(name).Append(" = WE.polygon([\n");
        double lat;
        int steps = GetStepCount(minLat, lon, maxLat, lon);
        for (lat = minLat; lat <= maxLat; lat += (maxLat - minLat) / steps)
        {
            b.Append("          [").Append(lat).Append(", ").Append(lon).Append("],\n");
        }

        b.Append("          [").Append(maxLat).Append(", ").Append(lon).Append("],\n");
        lat -= (maxLat - minLat) / 36;
        for (; lat >= minLat; lat -= (maxLat - minLat) / steps)
        {
            b.Append("          [").Append(lat).Append(", ").Append(lon).Append("],\n");
        }

        b.Append("        ], {color: \"#ff0000\", fillColor: \"#ffffff\", opacity: 1, fillOpacity: 0.0001});\n");
        b.Append("        ").Append(name).Append(".addTo(earth);\n");
    }

    public virtual void AddPoint(double lat, double lon)
    {
        b.Append("        WE.marker([").Append(lat).Append(", ").Append(lon).Append("]).addTo(earth);\n");
    }

    public virtual void AddCircle(double centerLat, double centerLon, double radiusMeters, bool alsoAddBBox)
    {
        AddPoint(centerLat, centerLon);
        string name = "circle" + nextShape;
        nextShape++;
        b.Append("        var ").Append(name).Append(" = WE.polygon([\n");
        InverseHaversin(b, centerLat, centerLon, radiusMeters);
        b.Append("        ], {color: '#00ff00', fillColor: \"#000000\", fillOpacity: 0.0001 });\n");
        b.Append("        ").Append(name).Append(".addTo(earth);\n");
        if (alsoAddBBox)
        {
            Rectangle box = Rectangle.FromPointDistance(centerLat, centerLon, radiusMeters);
            AddRect(box.minLat, box.maxLat, box.minLon, box.maxLon);
            AddLatLine(Rectangle.AxisLat(centerLat, radiusMeters), box.minLon, box.maxLon);
        }
    }

    public virtual string Finish()
    {
        if (finished)
        {
            throw new InvalidOperationException("already finished");
        }

        finished = true;
        b.Append("        WE.tileLayer('http://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png',{\n");
        b.Append("          attribution: '© OpenStreetMap contributors'\n");
        b.Append("        }).addTo(earth);\n");
        b.Append("      }\n");
        b.Append("    </script>\n");
        b.Append("    <style>\n");
        b.Append("      html, body{padding: 0; margin: 0;}\n");
        b.Append("      #earth_div{top: 0; right: 0; bottom: 0; left: 0; position: absolute !important;}\n");
        b.Append("    </style>\n");
        b.Append("    <title>WebGL Earth API: Hello World</title>\n");
        b.Append("  </head>\n");
        b.Append("  <body onload=\"initialize()\">\n");
        b.Append("    <div id=\"earth_div\"></div>\n");
        b.Append("  </body>\n");
        b.Append("</html>\n");
        return b.ToString();
    }

    private static void InverseHaversin(StringBuilder b, double centerLat, double centerLon, double radiusMeters)
    {
        double angle = 0;
        int steps = 100;
            while (angle < 360)
            {
                double x = Math.Cos(MathUtils.ToRadians(angle));
                double y = Math.Sin(MathUtils.ToRadians(angle));
                double factor = 2.0;
                double step = 1.0;
                int last = 0;
                double lastDistanceMeters = 0.0;
                // System.out.println("angle " + angle + " slope=" + slope);
                while (true)
                {
                    double lat = WrapLat(centerLat + y * factor);
                    double lon = WrapLon(centerLon + x * factor);
                    double distanceMeters = SloppyMath.HaversinMeters(centerLat, centerLon, lat, lon);
                    if (last == 1 && distanceMeters < lastDistanceMeters)
                    {
                        // For large enough circles, some angles are not possible:
                        // System.out.println("  done: give up on angle " + angle);
                        angle += 360.0 / steps;
                        goto continueNewAngle;
                    }

                    if (last == -1 && distanceMeters > lastDistanceMeters)
                    {
                        // For large enough circles, some angles are not possible:
                        // System.out.println("  done: give up on angle " + angle);
                        angle += 360.0 / steps;
                        goto continueNewAngle;
                    }

                    lastDistanceMeters = distanceMeters;
                    // System.out.println("  iter lat=" + lat + " lon=" + lon + " distance=" + distanceMeters +
                    // " vs " + radiusMeters);
                    if (Math.Abs(distanceMeters - radiusMeters) < 0.1)
                    {
                        b.Append("          [").Append(lat).Append(", ").Append(lon).Append("],\n");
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

                angle += 360.0 / steps;
                continueNewAngle:;
            }
    }

    private static double WrapLat(double lat)
    {
        // System.out.println("wrapLat " + lat);
        if (lat > 90)
        {
            // System.out.println("  " + (180 - lat));
            return 180 - lat;
        }
        else if (lat < -90)
        {
            // System.out.println("  " + (-180 - lat));
            return -180 - lat;
        }
        else
        {
            // System.out.println("  " + lat);
            return lat;
        }
    }

    private static double WrapLon(double lon)
    {
        // System.out.println("wrapLon " + lon);
        if (lon > 180)
        {
            // System.out.println("  " + (lon - 360));
            return lon - 360;
        }
        else if (lon < -180)
        {
            // System.out.println("  " + (lon + 360));
            return lon + 360;
        }
        else
        {
            // System.out.println("  " + lon);
            return lon;
        }
    }
}