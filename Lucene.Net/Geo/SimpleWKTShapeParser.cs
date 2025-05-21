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
public class SimpleWKTShapeParser
{
    public static readonly string EMPTY = "EMPTY";
    public static readonly string SPACE = " ";
    public static readonly string LPAREN = "(";
    public static readonly string RPAREN = ")";
    public static readonly string COMMA = ",";
    public static readonly string NAN = "NaN";
    private static readonly string NUMBER = "<NUMBER>";
    private static readonly string EOF = "END-OF-STREAM";
    private static readonly string EOL = "END-OF-LINE";
    // no instance
    private SimpleWKTShapeParser()
    {
    }

    public static object Parse(string wkt)
    {
        return ParseExpectedType(wkt, null);
    }

    public static object ParseExpectedType(string wkt, ShapeType shapeType)
    {
        using (System.IO.StringReader reader = new System.IO.StringReader(wkt))
        {
            // set up the tokenizer; configured to read words w/o numbers
            StreamTokenizer tokenizer = new StreamTokenizer(reader);
            tokenizer.ResetSyntax();
            tokenizer.WordChars('a', 'z');
            tokenizer.WordChars('A', 'Z');
            tokenizer.WordChars(128 + 32, 255);
            tokenizer.WordChars('0', '9');
            tokenizer.WordChars('-', '-');
            tokenizer.WordChars('+', '+');
            tokenizer.WordChars('.', '.');
            tokenizer.WhitespaceChars(0, ' ');
            tokenizer.CommentChar('#');
            object geometry = ParseGeometry(tokenizer, shapeType);
            CheckEOF(tokenizer);
            return geometry;
        }
    }

    /// <summary>
    /// parse geometry from the stream tokenizer
    /// </summary>
    private static object ParseGeometry(StreamTokenizer stream, ShapeType shapeType)
    {
        ShapeType type = ShapeType.ForName(NextWord(stream));
        if (shapeType != null && shapeType != ShapeType.GEOMETRYCOLLECTION)
        {
            if (type.WktName().Equals(shapeType.WktName()) == false)
            {
                throw new ParseException("Expected geometry type: [" + shapeType + "], but found: [" + type + "]", stream.Lineno());
            }
        }

        switch (type)
        {
            case POINT:
                return ParsePoint(stream);
            case MULTIPOINT:
                return ParseMultiPoint(stream);
            case LINESTRING:
                return ParseLine(stream);
            case MULTILINESTRING:
                return ParseMultiLine(stream);
            case POLYGON:
                return ParsePolygon(stream);
            case MULTIPOLYGON:
                return ParseMultiPolygon(stream);
            case ENVELOPE:
                return ParseBBox(stream);
            case GEOMETRYCOLLECTION:
                return ParseGeometryCollection(stream);
            default:
                throw new ArgumentException("Unknown geometry type: " + type);
                break;
        }
    }

    /// <summary>
    /// Parses a point as a double array
    /// </summary>
    private static double[] ParsePoint(StreamTokenizer stream)
    {
        if (NextEmptyOrOpen(stream).Equals(EMPTY))
        {
            return null;
        }

        double[] pt = new double[]
        {
            NextNumber(stream),
            NextNumber(stream)
        };
        if (IsNumberNext(stream))
        {
            NextNumber(stream);
        }

        NextCloser(stream);
        return pt;
    }

    /// <summary>
    /// Parses a list of points into latitude and longitude arraylists
    /// </summary>
    private static void ParseCoordinates(StreamTokenizer stream, List<double> lats, List<double> lons)
    {
        bool isOpenParen = false;
        if (IsNumberNext(stream) || (isOpenParen = NextWord(stream).Equals(LPAREN)))
        {
            ParseCoordinate(stream, lats, lons);
        }

        while (NextCloserOrComma(stream).Equals(COMMA))
        {
            isOpenParen = false;
            if (IsNumberNext(stream) || (isOpenParen = NextWord(stream).Equals(LPAREN)))
            {
                ParseCoordinate(stream, lats, lons);
            }

            if (isOpenParen && NextCloser(stream).Equals(RPAREN) == false)
            {
                throw new ParseException("expected: [" + RPAREN + "] but found: [" + TokenString(stream) + "]", stream.Lineno());
            }
        }

        if (isOpenParen && NextCloser(stream).Equals(RPAREN) == false)
        {
            throw new ParseException("expected: [" + RPAREN + "] but found: [" + TokenString(stream) + "]", stream.Lineno());
        }
    }

    /// <summary>
    /// parses a single coordinate, w/ optional 3rd dimension
    /// </summary>
    private static void ParseCoordinate(StreamTokenizer stream, List<double> lats, List<double> lons)
    {
        lons.Add(NextNumber(stream));
        lats.Add(NextNumber(stream));
        if (IsNumberNext(stream))
        {
            NextNumber(stream);
        }
    }

    /// <summary>
    /// parses a MULTIPOINT type
    /// </summary>
    private static double[][] ParseMultiPoint(StreamTokenizer stream)
    {
        string token = NextEmptyOrOpen(stream);
        if (token.Equals(EMPTY))
        {
            return null;
        }

        List<double> lats = new List();
        List<double> lons = new List();
        ParseCoordinates(stream, lats, lons);
        double[][] result = new double[lats.Count][2];
        for (int i = 0; i < lats.Count; ++i)
        {
            result[i] = new double[]
            {
                lons[i],
                lats[i]
            };
        }

        return result;
    }

    /// <summary>
    /// parses a LINESTRING
    /// </summary>
    private static Line ParseLine(StreamTokenizer stream)
    {
        string token = NextEmptyOrOpen(stream);
        if (token.Equals(EMPTY))
        {
            return null;
        }

        List<double> lats = new List();
        List<double> lons = new List();
        ParseCoordinates(stream, lats, lons);
        return new Line(lats.Stream().MapToDouble(((i) => i)).ToArray(), lons.Stream().MapToDouble(((i) => i)).ToArray());
    }

    /// <summary>
    /// parses a MULTILINESTRING
    /// </summary>
    private static Line[] ParseMultiLine(StreamTokenizer stream)
    {
        string token = NextEmptyOrOpen(stream);
        if (token.Equals(EMPTY))
        {
            return null;
        }

        List<Line> lines = new List();
        lines.Add(ParseLine(stream));
        while (NextCloserOrComma(stream).Equals(COMMA))
        {
            lines.Add(ParseLine(stream));
        }

        return lines.ToArray(new Line[0]);
    }

    /// <summary>
    /// parses the hole of a polygon
    /// </summary>
    private static Polygon ParsePolygonHole(StreamTokenizer stream)
    {
        List<double> lats = new List();
        List<double> lons = new List();
        ParseCoordinates(stream, lats, lons);
        return new Polygon(lats.Stream().MapToDouble(((i) => i)).ToArray(), lons.Stream().MapToDouble(((i) => i)).ToArray());
    }

    /// <summary>
    /// parses a POLYGON
    /// </summary>
    private static Polygon ParsePolygon(StreamTokenizer stream)
    {
        if (NextEmptyOrOpen(stream).Equals(EMPTY))
        {
            return null;
        }

        NextOpener(stream);
        List<double> lats = new List();
        List<double> lons = new List();
        ParseCoordinates(stream, lats, lons);
        List<Polygon> holes = new List();
        while (NextCloserOrComma(stream).Equals(COMMA))
        {
            holes.Add(ParsePolygonHole(stream));
        }

        if (holes.IsEmpty() == false)
        {
            return new Polygon(lats.Stream().MapToDouble(((i) => i)).ToArray(), lons.Stream().MapToDouble(((i) => i)).ToArray(), holes.ToArray(new Polygon[0]));
        }

        return new Polygon(lats.Stream().MapToDouble(((i) => i)).ToArray(), lons.Stream().MapToDouble(((i) => i)).ToArray());
    }

    /// <summary>
    /// parses a MULTIPOLYGON
    /// </summary>
    private static Polygon[] ParseMultiPolygon(StreamTokenizer stream)
    {
        string token = NextEmptyOrOpen(stream);
        if (token.Equals(EMPTY))
        {
            return null;
        }

        List<Polygon> polygons = new List();
        polygons.Add(ParsePolygon(stream));
        while (NextCloserOrComma(stream).Equals(COMMA))
        {
            polygons.Add(ParsePolygon(stream));
        }

        return polygons.ToArray(new Polygon[0]);
    }

    /// <summary>
    /// parses an ENVELOPE
    /// </summary>
    private static Rectangle ParseBBox(StreamTokenizer stream)
    {
        if (NextEmptyOrOpen(stream).Equals(EMPTY))
        {
            return null;
        }

        double minLon = NextNumber(stream);
        NextComma(stream);
        double maxLon = NextNumber(stream);
        NextComma(stream);
        double maxLat = NextNumber(stream);
        NextComma(stream);
        double minLat = NextNumber(stream);
        NextCloser(stream);
        return new Rectangle(minLat, maxLat, minLon, maxLon);
    }

    /// <summary>
    /// parses a GEOMETRYCOLLECTION
    /// </summary>
    private static object[] ParseGeometryCollection(StreamTokenizer stream)
    {
        if (NextEmptyOrOpen(stream).Equals(EMPTY))
        {
            return null;
        }

        List<object> geometries = new List();
        geometries.Add(ParseGeometry(stream, ShapeType.GEOMETRYCOLLECTION));
        while (NextCloserOrComma(stream).Equals(COMMA))
        {
            geometries.Add(ParseGeometry(stream, null));
        }

        return geometries.ToArray(new object[0]);
    }

    /// <summary>
    /// next word in the stream
    /// </summary>
    private static string NextWord(StreamTokenizer stream)
    {
        switch (stream.NextToken())
        {
            case StreamTokenizer.TT_WORD:
                string word = stream.sval;
                return word.EqualsIgnoreCase(EMPTY) ? EMPTY : word;
            case '(':
                return LPAREN;
            case ')':
                return RPAREN;
            case ',':
                return COMMA;
        }

        throw new ParseException("expected word but found: " + TokenString(stream), stream.Lineno());
    }

    /// <summary>
    /// next number in the stream
    /// </summary>
    private static double NextNumber(StreamTokenizer stream)
    {
        if (stream.NextToken() == StreamTokenizer.TT_WORD)
        {
            if (stream.sval.EqualsIgnoreCase(NAN))
            {
                return Double.NaN;
            }
            else
            {
                try
                {
                    return Double.ParseDouble(stream.sval);
                }
                catch (NumberFormatException e)
                {
                    throw new ParseException("invalid number found: " + stream.sval, stream.Lineno());
                }
            }
        }

        throw new ParseException("expected number but found: " + TokenString(stream), stream.Lineno());
    }

    /// <summary>
    /// next token in the stream
    /// </summary>
    private static string TokenString(StreamTokenizer stream)
    {
        switch (stream.ttype)
        {
            case StreamTokenizer.TT_WORD:
                return stream.sval;
            case StreamTokenizer.TT_EOF:
                return EOF;
            case StreamTokenizer.TT_EOL:
                return EOL;
            case StreamTokenizer.TT_NUMBER:
                return NUMBER;
        }

        return "'" + (char)(stream.ttype) + "'";
    }

    /// <summary>
    /// checks if the next token is a number
    /// </summary>
    private static bool IsNumberNext(StreamTokenizer stream)
    {
        int type = stream.NextToken();
        stream.PushBack();
        return type == StreamTokenizer.TT_WORD;
    }

    /// <summary>
    /// checks if next token is an EMPTY or open paren
    /// </summary>
    private static string NextEmptyOrOpen(StreamTokenizer stream)
    {
        string next = NextWord(stream);
        if (next.Equals(EMPTY) || next.Equals(LPAREN))
        {
            return next;
        }

        throw new ParseException("expected " + EMPTY + " or " + LPAREN + " but found: " + TokenString(stream), stream.Lineno());
    }

    /// <summary>
    /// checks if next token is a closing paren
    /// </summary>
    private static string NextCloser(StreamTokenizer stream)
    {
        if (NextWord(stream).Equals(RPAREN))
        {
            return RPAREN;
        }

        throw new ParseException("expected " + RPAREN + " but found: " + TokenString(stream), stream.Lineno());
    }

    /// <summary>
    /// expects a comma as next token
    /// </summary>
    private static string NextComma(StreamTokenizer stream)
    {
        if (NextWord(stream).Equals(COMMA))
        {
            return COMMA;
        }

        throw new ParseException("expected " + COMMA + " but found: " + TokenString(stream), stream.Lineno());
    }

    /// <summary>
    /// expects an open RPAREN as the next toke
    /// </summary>
    private static string NextOpener(StreamTokenizer stream)
    {
        if (NextWord(stream).Equals(LPAREN))
        {
            return LPAREN;
        }

        throw new ParseException("expected " + LPAREN + " but found: " + TokenString(stream), stream.Lineno());
    }

    /// <summary>
    /// expects either a closing LPAREN or comma as the next token
    /// </summary>
    private static string NextCloserOrComma(StreamTokenizer stream)
    {
        string token = NextWord(stream);
        if (token.Equals(COMMA) || token.Equals(RPAREN))
        {
            return token;
        }

        throw new ParseException("expected " + COMMA + " or " + RPAREN + " but found: " + TokenString(stream), stream.Lineno());
    }

    /// <summary>
    /// next word in the stream
    /// </summary>
    private static void CheckEOF(StreamTokenizer stream)
    {
        if (stream.NextToken() != StreamTokenizer.TT_EOF)
        {
            throw new ParseException("expected end of WKT string but found additional text: " + TokenString(stream), stream.Lineno());
        }
    }

    /// <summary>
    /// Enumerated type for Shapes
    /// </summary>
    public enum ShapeType
    {
        // POINT("point")
        POINT,
        // MULTIPOINT("multipoint")
        MULTIPOINT,
        // LINESTRING("linestring")
        LINESTRING,
        // MULTILINESTRING("multilinestring")
        MULTILINESTRING,
        // POLYGON("polygon")
        POLYGON,
        // MULTIPOLYGON("multipolygon")
        MULTIPOLYGON,
        // GEOMETRYCOLLECTION("geometrycollection")
        GEOMETRYCOLLECTION,
        // not part of the actual WKB spec
        // // not part of the actual WKB spec
        // ENVELOPE("envelope")
        ENVELOPE
    // --------------------
    // TODO enum body members
    // private final String shapeName;
    // private static final Map<String, ShapeType> shapeTypeMap;
    // private static final String BBOX = "BBOX";
    // static {
    //     Map<String, ShapeType> shapeTypes = new HashMap<>();
    //     for (ShapeType type : values()) {
    //         shapeTypes.put(type.shapeName, type);
    //     }
    //     shapeTypes.put(ENVELOPE.wktName().toLowerCase(Locale.ROOT), ENVELOPE);
    //     shapeTypeMap = Collections.unmodifiableMap(shapeTypes);
    // }
    // ShapeType(String shapeName) {
    //     this.shapeName = shapeName;
    // }
    // String typename() {
    //     return shapeName;
    // }
    // /**
    //  * wkt shape name
    //  */
    // public String wktName() {
    //     return this == ENVELOPE ? BBOX : this.shapeName;
    // }
    // public static ShapeType forName(String shapename) {
    //     String typename = shapename.toLowerCase(Locale.ROOT);
    //     ShapeType type = shapeTypeMap.get(typename);
    //     if (type != null) {
    //         return type;
    //     }
    //     throw new IllegalArgumentException("unknown geo_shape [" + shapename + "]");
    // }
    // --------------------
    }
}