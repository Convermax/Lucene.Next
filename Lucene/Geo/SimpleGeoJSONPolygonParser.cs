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
using Number = System.DummyNumber;
using System.Globalization;

namespace Lucene.Geo;
internal class SimpleGeoJSONPolygonParser
{
    internal readonly string input;
    private int upto;
    private string polyType;
    private IList<object> coordinates;
    public SimpleGeoJSONPolygonParser(string input)
    {
        this.input = input;
    }

    public virtual Polygon[] Parse()
    {
        // parse entire object
        ParseObject("");
        // make sure there's nothing left:
        ReadEnd();
        if (coordinates == null)
        {
            throw NewParseException("did not see any polygon coordinates");
        }

        if (polyType == null)
        {
            throw NewParseException("did not see type: Polygon or MultiPolygon");
        }

        if (polyType.Equals("Polygon"))
        {
            return new Polygon[]
            {
                ParsePolygon(coordinates)
            };
        }
        else
        {
            IList<Polygon> polygons = new List<Polygon>();
            for (int i = 0; i < coordinates.Count; i++)
            {
                object o = coordinates[i];
                if (o is IList<object> == false)
                {
                    throw NewParseException("elements of coordinates array should be an array, but got: " + o.GetType());
                }

                polygons.Add(ParsePolygon((IList<object>)(o)));
            }

            return polygons.ToArray();
        }
    }

    /// <summary>
    /// path is the "address" by keys of where we are, e.g. geometry.coordinates
    /// </summary>
    private void ParseObject(string path)
    {
        Scan('{');
        bool first = true;
        while (true)
        {
            char ch = Peek();
            if (ch == '}')
            {
                break;
            }
            else if (first == false)
            {
                if (ch == ',')
                {
                    // ok
                    upto++;
                    ch = Peek();
                    if (ch == '}')
                    {
                        break;
                    }
                }
                else
                {
                    throw NewParseException("expected , but got " + ch);
                }
            }

            first = false;
            int uptoStart = upto;
            string key = ParseString();
            if (path.Equals("crs.properties") && key.Equals("href"))
            {
                upto = uptoStart;
                throw NewParseException("cannot handle linked crs");
            }

            Scan(':');
            object o;
            ch = Peek();
            uptoStart = upto;
            if (ch == '[')
            {
                string newPath;
                if (path.Length == 0)
                {
                    newPath = key;
                }
                else
                {
                    newPath = path + "." + key;
                }

                o = ParseArray(newPath);
            }
            else if (ch == '{')
            {
                string newPath;
                if (path.Length == 0)
                {
                    newPath = key;
                }
                else
                {
                    newPath = path + "." + key;
                }

                ParseObject(newPath);
                o = null;
            }
            else if (ch == '"')
            {
                o = ParseString();
            }
            else if (ch == 't')
            {
                Scan("true");
                o = true;
            }
            else if (ch == 'f')
            {
                Scan("false");
                o = false;
            }
            else if (ch == 'n')
            {
                Scan("null");
                o = null;
            }
            else if (ch == '-' || ch == '.' || (ch >= '0' && ch <= '9'))
            {
                o = ParseNumber();
            }
            else if (ch == '}')
            {
                break;
            }
            else
            {
                throw NewParseException("expected array, object, string or literal value, but got: " + ch);
            }

            if (path.Equals("crs.properties") && key.Equals("name"))
            {
                if (o is string == false)
                {
                    upto = uptoStart;
                    throw NewParseException("crs.properties.name should be a string, but saw: " + o);
                }

                string crs = (string)(o);
                if (crs.StartsWith("urn:ogc:def:crs:OGC", StringComparison.Ordinal) == false || crs.EndsWith(":CRS84", StringComparison.Ordinal) == false)
                {
                    upto = uptoStart;
                    throw NewParseException("crs must be CRS84 from OGC, but saw: " + o);
                }
            }

            if (key.Equals("type") && path.StartsWith("crs", StringComparison.Ordinal) == false)
            {
                if (o is string == false)
                {
                    upto = uptoStart;
                    throw NewParseException("type should be a string, but got: " + o);
                }

                string type = (string)(o);
                if (type.Equals("Polygon") && IsValidGeometryPath(path))
                {
                    polyType = "Polygon";
                }
                else if (type.Equals("MultiPolygon") && IsValidGeometryPath(path))
                {
                    polyType = "MultiPolygon";
                }
                else if ((type.Equals("FeatureCollection") || type.Equals("Feature")) && (path.Equals("features.[]") || path.IsEmpty()))
                {
                }
                else
                {
                    upto = uptoStart;
                    throw NewParseException("can only handle type FeatureCollection (if it has a single polygon geometry), Feature, Polygon or MultiPolygon, but got " + type);
                }
            }
            else if (key.Equals("coordinates") && IsValidGeometryPath(path))
            {
                if (o is IList<object> == false)
                {
                    upto = uptoStart;
                    throw NewParseException("coordinates should be an array, but got: " + o.GetType());
                }

                if (coordinates != null)
                {
                    upto = uptoStart;
                    throw NewParseException("only one Polygon or MultiPolygon is supported");
                }

                coordinates = (IList<object>)(o);
            }
        }

        Scan('}');
    }

    /// <summary>
    /// Returns true if the object path is a valid location to see a Multi/Polygon geometry
    /// </summary>
    private bool IsValidGeometryPath(string path)
    {
        return path.IsEmpty() || path.Equals("geometry") || path.Equals("features.[].geometry");
    }

    private Polygon ParsePolygon(IList<object> coordinates)
    {
        IList<Polygon> holes = new List<Polygon>();
        object o = coordinates[0];
        if (o is IList<object> == false)
        {
            throw NewParseException("first element of polygon array must be an array [[lat, lon], [lat, lon] ...] but got: " + o);
        }

        double[][] polyPoints = ParsePoints((IList<object>)(o));
        for (int i = 1; i < coordinates.Count; i++)
        {
            o = coordinates[i];
            if (o is IList<object> == false)
            {
                throw NewParseException("elements of coordinates array must be an array [[lat, lon], [lat, lon] ...] but got: " + o);
            }

            double[][] holePoints = ParsePoints((IList<object>)(o));
            holes.Add(new Polygon(holePoints[0], holePoints[1]));
        }

        return new Polygon(polyPoints[0], polyPoints[1], holes.ToArray());
    }

    /// <summary>
    /// Parses [[lat, lon], [lat, lon] ...] into 2d double array
    /// </summary>
    private double[][] ParsePoints(IList<object> o)
    {
        double[] lats = new double[o.Count];
        double[] lons = new double[o.Count];
        for (int i = 0; i < o.Count; i++)
        {
            object point = o[i];
            if (point is IList<object> == false)
            {
                throw NewParseException("elements of coordinates array must [lat, lon] array, but got: " + point);
            }

            IList<object> pointList = (IList<object>)(point);
            if (pointList.Count != 2)
            {
                throw NewParseException("elements of coordinates array must [lat, lon] array, but got wrong element count: " + pointList);
            }

            pointList[0] = ((DummyNumber)pointList[0]).DoubleValue();
            if (pointList[0] is double == false)
            {
                throw NewParseException("elements of coordinates array must [lat, lon] array, but first element is not a Double: " + pointList[0]);
            }

            pointList[1] = ((DummyNumber)pointList[1]).DoubleValue();
            if (pointList[1] is double == false)
            {
                throw NewParseException("elements of coordinates array must [lat, lon] array, but second element is not a Double: " + pointList[1]);
            }

            // lon, lat ordering in GeoJSON!
            lons[i] = ((double)(pointList[0]));
            lats[i] = ((double)(pointList[1]));
        }

        return new double[][]
        {
            lats,
            lons
        };
    }

    private IList<object> ParseArray(string path)
    {
        IList<object> result = new List<object>();
        Scan('[');
        while (upto < input.Length)
        {
            char ch = Peek();
            if (ch == ']')
            {
                Scan(']');
                return result;
            }

            if (result.Count > 0)
            {
                if (ch != ',')
                {
                    throw NewParseException("expected ',' separating list items, but got '" + ch + "'");
                }

                // skip the ,
                upto++;
                if (upto == input.Length)
                {
                    throw NewParseException("hit EOF while parsing array");
                }

                ch = Peek();
            }

            object o;
            if (ch == '[')
            {
                o = ParseArray(path + ".[]");
            }
            else if (ch == '{')
            {
                // This is only used when parsing the "features" in type: FeatureCollection
                ParseObject(path + ".[]");
                o = null;
            }
            else if (ch == '-' || ch == '.' || (ch >= '0' && ch <= '9'))
            {
                o = ParseNumber();
            }
            else if (ch == '"')
            {
                o = ParseString();
            }
            else
            {
                throw NewParseException("expected another array or number while parsing array, not '" + ch + "'");
            }

            result.Add(o);
        }

        throw NewParseException("hit EOF while reading array");
    }

    private Number ParseNumber()
    {
        StringBuilder b = new StringBuilder();
        int uptoStart = upto;
        while (upto < input.Length)
        {
            char ch = input.CharAt(upto);
            if (ch == '-' || ch == '.' || (ch >= '0' && ch <= '9') || ch == 'e' || ch == 'E')
            {
                upto++;
                b.Append(ch);
            }
            else
            {
                break;
            }
        }

        // we only handle doubles
        try
        {
            return double.Parse(b.ToString(), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            upto = uptoStart;
            throw NewParseException("could not parse number as double");
        }
    }

    private string ParseString()
    {
        Scan('"');
        StringBuilder b = new StringBuilder();
        while (upto < input.Length)
        {
            char ch = input.CharAt(upto);
            if (ch == '"')
            {
                upto++;
                return b.ToString();
            }

            if (ch == '\\')
            {
                // an escaped character
                upto++;
                if (upto == input.Length)
                {
                    throw NewParseException("hit EOF inside string literal");
                }

                ch = input.CharAt(upto);
                if (ch == 'u')
                {
                    // 4 hex digit unicode BMP escape
                    upto++;
                    if (upto + 4 > input.Length)
                    {
                        throw NewParseException("hit EOF inside string literal");
                    }

                    b.Append(Convert.ToInt32(input.SubstringFromTo(upto, upto + 4), 16));
                }
                else if (ch == '\\')
                {
                    b.Append('\\');
                    upto++;
                }
                else
                {
                    // TODO: allow \n, \t, etc.???
                    throw NewParseException("unsupported string escape character \\" + ch);
                }
            }
            else
            {
                b.Append(ch);
                upto++;
            }
        }

        throw NewParseException("hit EOF inside string literal");
    }

    private char Peek()
    {
        while (upto < input.Length)
        {
            char ch = input.CharAt(upto);
            if (IsJSONWhitespace(ch))
            {
                upto++;
                continue;
            }

            return ch;
        }

        throw NewParseException("unexpected EOF");
    }

    /// <summary>
    /// Scans across whitespace and consumes the expected character, or throws {@code ParseException}
    /// if the character is wrong
    /// </summary>
    private void Scan(char expected)
    {
        while (upto < input.Length)
        {
            char ch = input.CharAt(upto);
            if (IsJSONWhitespace(ch))
            {
                upto++;
                continue;
            }

            if (ch != expected)
            {
                throw NewParseException("expected '" + expected + "' but got '" + ch + "'");
            }

            upto++;
            return;
        }

        throw NewParseException("expected '" + expected + "' but got EOF");
    }

    private void ReadEnd()
    {
        while (upto < input.Length)
        {
            char ch = input.CharAt(upto);
            if (IsJSONWhitespace(ch) == false)
            {
                throw NewParseException("unexpected character '" + ch + "' after end of GeoJSON object");
            }

            upto++;
        }
    }

    /// <summary>
    /// Scans the expected string, or throws {@code ParseException}
    /// </summary>
    private void Scan(string expected)
    {
        if (upto + expected.Length > input.Length)
        {
            throw NewParseException("expected \"" + expected + "\" but hit EOF");
        }

        string subString = input.SubstringFromTo(upto, upto + expected.Length);
        if (subString.Equals(expected) == false)
        {
            throw NewParseException("expected \"" + expected + "\" but got \"" + subString + "\"");
        }

        upto += expected.Length;
    }

    private static bool IsJSONWhitespace(char ch)
    {
        // JSON doesn't accept allow unicode whitespace?
        return ch == ' ' || ch == '\t' || ch == '\n' || ch == '\r';
    }

    /// <summary>
    /// When calling this, upto should be at the position of the incorrect character!
    /// </summary>
    private ParseException NewParseException(string details)
    {
        string fragment;
        int end = Math.Min(input.Length, upto + 1);
        if (upto < 50)
        {
            fragment = input.SubstringFromTo(0, end);
        }
        else
        {
            fragment = "..." + input.SubstringFromTo(upto - 50, end);
        }

        return new ParseException(details + " at character offset " + upto + "; fragment leading to this:\n" + fragment, upto);
    }
}