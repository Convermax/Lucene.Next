using System.Globalization;

namespace Lucene.Geo;

/// <summary>
/// <para>
/// Parses shape geometry represented in WKT format
/// </para>
/// <para>
/// complies with OGC® document: 12-063r5 and ISO/IEC 13249-3:2016 standard located at
/// http://docs.opengeospatial.org/is/12-063r5/12-063r5.html
/// </para>
/// </summary>
public class SimpleWKTShapeParser
{
    public static readonly string Empty = "EMPTY";
    public static readonly string Space = " ";
    public static readonly string Lparen = "(";
    public static readonly string Rparen = ")";
    public static readonly string Comma = ",";
    public static readonly string Nan = "NaN";
    private static readonly string NumberName = "<NUMBER>";
    private static readonly string Eof = "END-OF-STREAM";
    private static readonly string Eol = "END-OF-LINE";
    // no instance
    private SimpleWKTShapeParser()
    {
    }

    public static object Parse(string wkt)
    {
        return ParseExpectedType(wkt, null);
    }

    public static object ParseExpectedType(string wkt, ShapeType? shapeType)
    {
        using (StringReader reader = new StringReader(wkt))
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
    private static object ParseGeometry(StreamTokenizer stream, ShapeType? shapeType)
    {
        ShapeType type = ShapeTypeUtils.ForName(NextWord(stream));
        if (shapeType != null && shapeType != ShapeType.Geometrycollection)
        {
            if (type.WktName().Equals(shapeType.WktName()) == false)
            {
                throw new ParseException("Expected geometry type: [" + shapeType?.Name() + "], but found: [" + type.Name() + "]", stream.LineNumber);
            }
        }

        switch (type)
        {
            case ShapeType.Point:
                return ParsePoint(stream);
            case ShapeType.Multipoint:
                return ParseMultiPoint(stream);
            case ShapeType.Linestring:
                return ParseLine(stream);
            case ShapeType.Multilinestring:
                return ParseMultiLine(stream);
            case ShapeType.Polygon:
                return ParsePolygon(stream);
            case ShapeType.Multipolygon:
                return ParseMultiPolygon(stream);
            case ShapeType.Envelope:
                return ParseBBox(stream);
            case ShapeType.Geometrycollection:
                return ParseGeometryCollection(stream);
            default:
                throw new ArgumentException("Unknown geometry type: " + type.Name());
        }
    }

    /// <summary>
    /// Parses a point as a double array
    /// </summary>
    private static double[] ParsePoint(StreamTokenizer stream)
    {
        if (NextEmptyOrOpen(stream).Equals(Empty))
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
        if (IsNumberNext(stream) || (isOpenParen = NextWord(stream).Equals(Lparen)))
        {
            ParseCoordinate(stream, lats, lons);
        }

        while (NextCloserOrComma(stream).Equals(Comma))
        {
            isOpenParen = false;
            if (IsNumberNext(stream) || (isOpenParen = NextWord(stream).Equals(Lparen)))
            {
                ParseCoordinate(stream, lats, lons);
            }

            if (isOpenParen && NextCloser(stream).Equals(Rparen) == false)
            {
                throw new ParseException("expected: [" + Rparen + "] but found: [" + TokenString(stream) + "]", stream.LineNumber);
            }
        }

        if (isOpenParen && NextCloser(stream).Equals(Rparen) == false)
        {
            throw new ParseException("expected: [" + Rparen + "] but found: [" + TokenString(stream) + "]", stream.LineNumber);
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
        if (token.Equals(Empty))
        {
            return null;
        }

        List<double> lats = new List<double>();
        List<double> lons = new List<double>();
        ParseCoordinates(stream, lats, lons);
        double[][] result = new double[lats.Count][];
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
        if (token.Equals(Empty))
        {
            return null;
        }

        List<double> lats = new List<double>();
        List<double> lons = new List<double>();
        ParseCoordinates(stream, lats, lons);
        return new Line(lats.Stream().MapToDouble((i) => i).ToArray(), lons.Stream().MapToDouble((i) => i).ToArray());
    }

    /// <summary>
    /// parses a MULTILINESTRING
    /// </summary>
    private static Line[] ParseMultiLine(StreamTokenizer stream)
    {
        string token = NextEmptyOrOpen(stream);
        if (token.Equals(Empty))
        {
            return null;
        }

        List<Line> lines = new List<Line>();
        lines.Add(ParseLine(stream));
        while (NextCloserOrComma(stream).Equals(Comma))
        {
            lines.Add(ParseLine(stream));
        }

        return lines.ToArray();
    }

    /// <summary>
    /// parses the hole of a polygon
    /// </summary>
    private static Polygon ParsePolygonHole(StreamTokenizer stream)
    {
        List<double> lats = new List<double>();
        List<double> lons = new List<double>();
        ParseCoordinates(stream, lats, lons);
        return new Polygon(lats.Stream().MapToDouble((i) => i).ToArray(), lons.Stream().MapToDouble((i) => i).ToArray());
    }

    /// <summary>
    /// parses a POLYGON
    /// </summary>
    private static Polygon ParsePolygon(StreamTokenizer stream)
    {
        if (NextEmptyOrOpen(stream).Equals(Empty))
        {
            return null;
        }

        NextOpener(stream);
        List<double> lats = new List<double>();
        List<double> lons = new List<double>();
        ParseCoordinates(stream, lats, lons);
        List<Polygon> holes = new List<Polygon>();
        while (NextCloserOrComma(stream).Equals(Comma))
        {
            holes.Add(ParsePolygonHole(stream));
        }

        if (holes.IsEmpty() == false)
        {
            return new Polygon(lats.Stream().MapToDouble((i) => i).ToArray(), lons.Stream().MapToDouble((i) => i).ToArray(), holes.ToArray());
        }

        return new Polygon(lats.Stream().MapToDouble((i) => i).ToArray(), lons.Stream().MapToDouble((i) => i).ToArray());
    }

    /// <summary>
    /// parses a MULTIPOLYGON
    /// </summary>
    private static Polygon[] ParseMultiPolygon(StreamTokenizer stream)
    {
        string token = NextEmptyOrOpen(stream);
        if (token.Equals(Empty))
        {
            return null;
        }

        List<Polygon> polygons = new List<Polygon>();
        polygons.Add(ParsePolygon(stream));
        while (NextCloserOrComma(stream).Equals(Comma))
        {
            polygons.Add(ParsePolygon(stream));
        }

        return polygons.ToArray();
    }

    /// <summary>
    /// parses an ENVELOPE
    /// </summary>
    private static Rectangle ParseBBox(StreamTokenizer stream)
    {
        if (NextEmptyOrOpen(stream).Equals(Empty))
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
        if (NextEmptyOrOpen(stream).Equals(Empty))
        {
            return null;
        }

        List<object> geometries = new List<object>();
        geometries.Add(ParseGeometry(stream, ShapeType.Geometrycollection));
        while (NextCloserOrComma(stream).Equals(Comma))
        {
            geometries.Add(ParseGeometry(stream, null));
        }

        return geometries.ToArray();
    }

    /// <summary>
    /// next word in the stream
    /// </summary>
    private static string NextWord(StreamTokenizer stream)
    {
        switch (stream.NextToken())
        {
            case StreamTokenizer.TokenType_Word:
                string word = stream.StringValue;
                return word.EqualsIgnoreCase(Empty) ? Empty : word;
            case '(':
                return Lparen;
            case ')':
                return Rparen;
            case ',':
                return Comma;
        }

        throw new ParseException("expected word but found: " + TokenString(stream), stream.LineNumber);
    }

    /// <summary>
    /// next number in the stream
    /// </summary>
    private static double NextNumber(StreamTokenizer stream)
    {
        if (stream.NextToken() == StreamTokenizer.TokenType_Word)
        {
            if (stream.StringValue.EqualsIgnoreCase(Nan))
            {
                return double.NaN;
            }
            else
            {
                try
                {
                    return double.Parse(stream.StringValue, CultureInfo.InvariantCulture);
                }
                catch (Exception e) when (e is FormatException or OverflowException)
                {
                    throw new ParseException("invalid number found: " + stream.StringValue, stream.LineNumber);
                }
            }
        }

        throw new ParseException("expected number but found: " + TokenString(stream), stream.LineNumber);
    }

    /// <summary>
    /// next token in the stream
    /// </summary>
    private static string TokenString(StreamTokenizer stream)
    {
        switch (stream.TokenType)
        {
            case StreamTokenizer.TokenType_Word:
                return stream.StringValue;
            case StreamTokenizer.TokenType_EndOfStream:
                return Eof;
            case StreamTokenizer.TokenType_EndOfLine:
                return Eol;
            case StreamTokenizer.TokenType_Number:
                return NumberName;
        }

        return "'" + (char)stream.TokenType + "'";
    }

    /// <summary>
    /// checks if the next token is a number
    /// </summary>
    private static bool IsNumberNext(StreamTokenizer stream)
    {
        int type = stream.NextToken();
        stream.PushBack();
        return type == StreamTokenizer.TokenType_Word;
    }

    /// <summary>
    /// checks if next token is an EMPTY or open paren
    /// </summary>
    private static string NextEmptyOrOpen(StreamTokenizer stream)
    {
        string next = NextWord(stream);
        if (next.Equals(Empty) || next.Equals(Lparen))
        {
            return next;
        }

        throw new ParseException("expected " + Empty + " or " + Lparen + " but found: " + TokenString(stream), stream.LineNumber);
    }

    /// <summary>
    /// checks if next token is a closing paren
    /// </summary>
    private static string NextCloser(StreamTokenizer stream)
    {
        if (NextWord(stream).Equals(Rparen))
        {
            return Rparen;
        }

        throw new ParseException("expected " + Rparen + " but found: " + TokenString(stream), stream.LineNumber);
    }

    /// <summary>
    /// expects a comma as next token
    /// </summary>
    private static string NextComma(StreamTokenizer stream)
    {
        if (NextWord(stream).Equals(Comma))
        {
            return Comma;
        }

        throw new ParseException("expected " + Comma + " but found: " + TokenString(stream), stream.LineNumber);
    }

    /// <summary>
    /// expects an open RPAREN as the next toke
    /// </summary>
    private static string NextOpener(StreamTokenizer stream)
    {
        if (NextWord(stream).Equals(Lparen))
        {
            return Lparen;
        }

        throw new ParseException("expected " + Lparen + " but found: " + TokenString(stream), stream.LineNumber);
    }

    /// <summary>
    /// expects either a closing LPAREN or comma as the next token
    /// </summary>
    private static string NextCloserOrComma(StreamTokenizer stream)
    {
        string token = NextWord(stream);
        if (token.Equals(Comma) || token.Equals(Rparen))
        {
            return token;
        }

        throw new ParseException("expected " + Comma + " or " + Rparen + " but found: " + TokenString(stream), stream.LineNumber);
    }

    /// <summary>
    /// next word in the stream
    /// </summary>
    private static void CheckEOF(StreamTokenizer stream)
    {
        if (stream.NextToken() != StreamTokenizer.TokenType_EndOfStream)
        {
            throw new ParseException("expected end of WKT string but found additional text: " + TokenString(stream), stream.LineNumber);
        }
    }

    /// <summary>
    /// Enumerated type for Shapes
    /// </summary>
    public enum ShapeType
    {
        // POINT("point")
        Point,
        // MULTIPOINT("multipoint")
        Multipoint,
        // LINESTRING("linestring")
        Linestring,
        // MULTILINESTRING("multilinestring")
        Multilinestring,
        // POLYGON("polygon")
        Polygon,
        // MULTIPOLYGON("multipolygon")
        Multipolygon,
        // GEOMETRYCOLLECTION("geometrycollection")
        Geometrycollection,
        // not part of the actual WKB spec
        // // not part of the actual WKB spec
        // ENVELOPE("envelope")
        Envelope
    }
}

public static class ShapeTypeUtils
{
    private static Dictionary<SimpleWKTShapeParser.ShapeType, string> shapeNameMap = new Dictionary<SimpleWKTShapeParser.ShapeType, string>
    {
        { SimpleWKTShapeParser.ShapeType.Point, "point" },
        { SimpleWKTShapeParser.ShapeType.Multipoint, "multipoint" },
        { SimpleWKTShapeParser.ShapeType.Linestring, "linestring" },
        { SimpleWKTShapeParser.ShapeType.Multilinestring, "multilinestring" },
        { SimpleWKTShapeParser.ShapeType.Polygon, "polygon" },
        { SimpleWKTShapeParser.ShapeType.Multipolygon, "multipolygon" },
        { SimpleWKTShapeParser.ShapeType.Geometrycollection, "geometrycollection" },
        { SimpleWKTShapeParser.ShapeType.Envelope, "envelope" }
    };
    private static Dictionary<string, SimpleWKTShapeParser.ShapeType> shapeTypeMap = shapeNameMap.ToDictionary(kv => kv.Value, kv => kv.Key);
    private const string Bbox = "BBOX";

    public static string Typename(this SimpleWKTShapeParser.ShapeType type)
    {
        return shapeNameMap[type];
    }
    // /**
    //  * wkt shape name
    //  */
    public static string WktName(this SimpleWKTShapeParser.ShapeType? type)
    {
        return type == SimpleWKTShapeParser.ShapeType.Envelope ? Bbox : Typename(type.Value);
    }

    public static string WktName(this SimpleWKTShapeParser.ShapeType type)
    {
        return WktName((SimpleWKTShapeParser.ShapeType?)type);
    }

    public static SimpleWKTShapeParser.ShapeType ForName(string shapename)
    {
        string typename = shapename.ToLowerCase(Locale.Root);
        if (shapeTypeMap.TryGetValue(typename, out var value))
        {
            return value;
        }
        throw new ArgumentException("unknown geo_shape [" + shapename + "]");
    }
}
