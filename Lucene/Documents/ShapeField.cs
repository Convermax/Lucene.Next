using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A base shape utility class used for both LatLon (spherical) and XY (cartesian) shape fields.
/// </para>
/// <para>
/// <see cref="Polygon"/>'s and <see cref="Line"/>'s are decomposed into a triangular mesh using the <see cref="Tessellator"/> utility class. Each <c>Triangle</c> is encoded by this base class and indexed as a
/// seven dimension multi-value field.
/// </para>
/// <para>
/// Finding all shapes that intersect a range (e.g., bounding box), or target shape, at search
/// time is efficient.
/// </para>
/// <para>
/// This class defines the static methods for encoding the three vertices of a tessellated
/// triangles as a seven dimension point. The coordinates are converted from double precision values
/// into 32 bit integers so they are sortable at index time.
/// </para>
/// </summary>
public sealed class ShapeField
{
    /// <summary>
    /// vertex coordinates are encoded as 4 byte integers
    /// </summary>
    internal static readonly int BYTES = sizeof(int);
    /// <summary>
    /// tessellated triangles are seven dimensions; the first four are the bounding box index
    /// dimensions
    /// </summary>
    internal static readonly FieldType TYPE = new FieldType();
    static ShapeField()
    {
        TYPE.SetDimensions(7, 4, BYTES);
        TYPE.Freeze();
    }

    // no instance:
    private ShapeField()
    {
    }

    /// <summary>
    /// polygons are decomposed into tessellated triangles using <c>lucene.geo.Tessellator</c> these triangles are encoded and inserted as separate indexed
    /// POINT fields
    /// </summary>
    public class Triangle : Field
    {
        /// <summary>
        /// constructor for points and lines
        /// </summary>
        internal Triangle(string name, int aXencoded, int aYencoded, int bXencoded, int bYencoded, int cXencoded, int cYencoded) : base(name, TYPE)
        {
            SetTriangleValue(aXencoded, aYencoded, true, bXencoded, bYencoded, true, cXencoded, cYencoded, true);
        }

        /// <summary>
        /// xtor from a given Tessellated Triangle object
        /// </summary>
        internal Triangle(string name, Tessellator.Triangle t) : base(name, TYPE)
        {
            SetTriangleValue(t.GetEncodedX(0), t.GetEncodedY(0), t.IsEdgefromPolygon(0), t.GetEncodedX(1), t.GetEncodedY(1), t.IsEdgefromPolygon(1), t.GetEncodedX(2), t.GetEncodedY(2), t.IsEdgefromPolygon(2));
        }

        /// <summary>
        /// sets the vertices of the triangle as integer encoded values
        /// </summary>
        protected virtual void SetTriangleValue(int aX, int aY, bool abFromShape, int bX, int bY, bool bcFromShape, int cX, int cY, bool caFromShape)
        {
            byte[] bytes;
            if (fieldsData == null)
            {
                bytes = new byte[7 * BYTES];
                fieldsData = new BytesRef(bytes);
            }
            else
            {
                bytes = ((BytesRef)fieldsData).bytes;
            }

            EncodeTriangle(bytes, aY, aX, abFromShape, bY, bX, bcFromShape, cY, cX, caFromShape);
        }
    }

    /// <summary>
    /// Query Relation Types *
    /// </summary>
    public enum QueryRelation
    {
        /// <summary>
        /// used for INTERSECT Queries
        /// </summary>
        INTERSECTS,
        /// <summary>
        /// used for WITHIN Queries
        /// </summary>
        WITHIN,
        /// <summary>
        /// used for DISJOINT Queries
        /// </summary>
        DISJOINT,
        /// <summary>
        /// used for CONTAINS Queries
        /// </summary>
        CONTAINS
    }

    private const int MINY_MINX_MAXY_MAXX_Y_X = 0;
    private const int MINY_MINX_Y_X_MAXY_MAXX = 1;
    private const int MAXY_MINX_Y_X_MINY_MAXX = 2;
    private const int MAXY_MINX_MINY_MAXX_Y_X = 3;
    private const int Y_MINX_MINY_X_MAXY_MAXX = 4;
    private const int Y_MINX_MINY_MAXX_MAXY_X = 5;
    private const int MAXY_MINX_MINY_X_Y_MAXX = 6;
    private const int MINY_MINX_Y_MAXX_MAXY_X = 7;
    /// <summary>
    /// A triangle is encoded using 6 points and an extra point with encoded information in three bits
    /// of how to reconstruct it. Triangles are encoded with CCW orientation and might be rotated to
    /// limit the number of possible reconstructions to 2^3. Reconstruction always happens from west to
    /// east.
    /// </summary>
    public static void EncodeTriangle(byte[] bytes, int aY, int aX, bool ab, int bY, int bX, bool bc, int cY, int cX, bool ca)
    {
        if (Asserts.Enabled && !(bytes.Length == 7 * BYTES))
            throw new InvalidOperationException("bytes.length==7*BYTES");
        // rotate edges and place minX at the beginning
        if (bX < aX || cX < aX)
        {
            int tempX = aX;
            int tempY = aY;
            bool tempBool = ab;
            if (bX < cX)
            {
                aX = bX;
                aY = bY;
                ab = bc;
                bX = cX;
                bY = cY;
                bc = ca;
                cX = tempX;
                cY = tempY;
                ca = tempBool;
            }
            else
            {
                aX = cX;
                aY = cY;
                ab = ca;
                cX = bX;
                cY = bY;
                ca = bc;
                bX = tempX;
                bY = tempY;
                bc = tempBool;
            }
        }
        else if (aX == bX && aX == cX)
        {
            // degenerated case, all points with same longitude
            // we need to prevent that aX is in the middle (not part of the MBS)
            if (bY < aY || cY < aY)
            {
                int tempX = aX;
                int tempY = aY;
                bool tempBool = ab;
                if (bY < cY)
                {
                    aX = bX;
                    aY = bY;
                    ab = bc;
                    bX = cX;
                    bY = cY;
                    bc = ca;
                    cX = tempX;
                    cY = tempY;
                    ca = tempBool;
                }
                else
                {
                    aX = cX;
                    aY = cY;
                    ab = ca;
                    cX = bX;
                    cY = bY;
                    ca = bc;
                    bX = tempX;
                    bY = tempY;
                    bc = tempBool;
                }
            }
        }

        // change orientation if CW
        if (GeoUtils.Orient(aX, aY, bX, bY, cX, cY) == -1)
        {
            // swap b with c
            int tempX = bX;
            int tempY = bY;
            bool tempBool = ab;
            // aX and aY do not change, ab becomes bc
            ab = bc;
            bX = cX;
            bY = cY;
            // bc does not change, ca becomes ab
            cX = tempX;
            cY = tempY;
            ca = tempBool;
        }

        int minX = aX;
        int minY = StrictMath.Min(aY, StrictMath.Min(bY, cY));
        int maxX = StrictMath.Max(aX, StrictMath.Max(bX, cX));
        int maxY = StrictMath.Max(aY, StrictMath.Max(bY, cY));
        int bits, x, y;
        if (minY == aY)
        {
            if (maxY == bY && maxX == bX)
            {
                y = cY;
                x = cX;
                bits = MINY_MINX_MAXY_MAXX_Y_X;
            }
            else if (maxY == cY && maxX == cX)
            {
                y = bY;
                x = bX;
                bits = MINY_MINX_Y_X_MAXY_MAXX;
            }
            else
            {
                y = bY;
                x = cX;
                bits = MINY_MINX_Y_MAXX_MAXY_X;
            }
        }
        else if (maxY == aY)
        {
            if (minY == bY && maxX == bX)
            {
                y = cY;
                x = cX;
                bits = MAXY_MINX_MINY_MAXX_Y_X;
            }
            else if (minY == cY && maxX == cX)
            {
                y = bY;
                x = bX;
                bits = MAXY_MINX_Y_X_MINY_MAXX;
            }
            else
            {
                y = cY;
                x = bX;
                bits = MAXY_MINX_MINY_X_Y_MAXX;
            }
        }
        else if (maxX == bX && minY == bY)
        {
            y = aY;
            x = cX;
            bits = Y_MINX_MINY_MAXX_MAXY_X;
        }
        else if (maxX == cX && maxY == cY)
        {
            y = aY;
            x = bX;
            bits = Y_MINX_MINY_X_MAXY_MAXX;
        }
        else
        {
            throw new ArgumentException("Could not encode the provided triangle");
        }

        bits |= ab ? (1 << 3) : 0;
        bits |= bc ? (1 << 4) : 0;
        bits |= ca ? (1 << 5) : 0;
        NumericUtils.IntToSortableBytes(minY, bytes, 0);
        NumericUtils.IntToSortableBytes(minX, bytes, BYTES);
        NumericUtils.IntToSortableBytes(maxY, bytes, 2 * BYTES);
        NumericUtils.IntToSortableBytes(maxX, bytes, 3 * BYTES);
        NumericUtils.IntToSortableBytes(y, bytes, 4 * BYTES);
        NumericUtils.IntToSortableBytes(x, bytes, 5 * BYTES);
        NumericUtils.IntToSortableBytes(bits, bytes, 6 * BYTES);
    }

    /// <summary>
    /// Decode a triangle encoded by <see cref="ShapeField.EncodeTriangle(byte[], int, int, bool, int, int, bool, int, int, bool)"/>.
    /// </summary>
    public static void DecodeTriangle(byte[] t, DecodedTriangle triangle)
    {
        int aX, aY, bX, bY, cX, cY;
        bool ab, bc, ca;
        int bits = NumericUtils.SortableBytesToInt(t, 6 * BYTES);
        // extract the first three bits
        int tCode = (((1 << 3) - 1) & (bits >> 0));
        switch (tCode)
        {
            case MINY_MINX_MAXY_MAXX_Y_X:
                aY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                break;
            case MINY_MINX_Y_X_MAXY_MAXX:
                aY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                break;
            case MAXY_MINX_Y_X_MINY_MAXX:
                aY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                break;
            case MAXY_MINX_MINY_MAXX_Y_X:
                aY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                break;
            case Y_MINX_MINY_X_MAXY_MAXX:
                aY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                break;
            case Y_MINX_MINY_MAXX_MAXY_X:
                aY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                break;
            case MAXY_MINX_MINY_X_Y_MAXX:
                aY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                break;
            case MINY_MINX_Y_MAXX_MAXY_X:
                aY = NumericUtils.SortableBytesToInt(t, 0 * BYTES);
                aX = NumericUtils.SortableBytesToInt(t, 1 * BYTES);
                bY = NumericUtils.SortableBytesToInt(t, 4 * BYTES);
                bX = NumericUtils.SortableBytesToInt(t, 3 * BYTES);
                cY = NumericUtils.SortableBytesToInt(t, 2 * BYTES);
                cX = NumericUtils.SortableBytesToInt(t, 5 * BYTES);
                break;
            default:
                throw new ArgumentException("Could not decode the provided triangle");
        }

        // Points of the decoded triangle must be co-planar or CCW oriented
        if (Asserts.Enabled && !(GeoUtils.Orient(aX, aY, bX, bY, cX, cY) >= 0))
            throw new InvalidOperationException("GeoUtils.Orient(aX,aY,bX,bY,cX,cY)>=0");
        ab = (bits & 1 << 3) == 1 << 3;
        bc = (bits & 1 << 4) == 1 << 4;
        ca = (bits & 1 << 5) == 1 << 5;
        triangle.SetValues(aX, aY, ab, bX, bY, bc, cX, cY, ca);
        ResolveTriangleType(triangle);
    }

    internal static void ResolveTriangleType(DecodedTriangle triangle)
    {
        if (triangle.aX == triangle.bX && triangle.aY == triangle.bY)
        {
            if (triangle.aX == triangle.cX && triangle.aY == triangle.cY)
            {
                triangle.type = DecodedTriangle.TYPE.POINT;
            }
            else
            {
                // a and b are identical, remove ab, and merge bc and ca
                triangle.ab = triangle.bc | triangle.ca;
                triangle.bX = triangle.cX;
                triangle.bY = triangle.cY;
                triangle.cX = triangle.aX;
                triangle.cY = triangle.aY;
                triangle.type = DecodedTriangle.TYPE.LINE;
            }
        }
        else if (triangle.aX == triangle.cX && triangle.aY == triangle.cY)
        {
            // a and c are identical, remove ac, and merge ab and bc
            triangle.ab = triangle.ab | triangle.bc;
            triangle.type = DecodedTriangle.TYPE.LINE;
        }
        else if (triangle.bX == triangle.cX && triangle.bY == triangle.cY)
        {
            // b and c are identical, remove bc, and merge ab and ca
            triangle.ab = triangle.ab | triangle.ca;
            triangle.cX = triangle.aX;
            triangle.cY = triangle.aY;
            triangle.type = DecodedTriangle.TYPE.LINE;
        }
        else
        {
            triangle.type = DecodedTriangle.TYPE.TRIANGLE;
        }
    }

    /// <summary>
    /// Represents a encoded triangle using <see cref="ShapeField.DecodeTriangle(byte[], DecodedTriangle)"/>.
    /// </summary>
    public class DecodedTriangle
    {
        /// <summary>
        /// type of triangle
        /// </summary>
        public enum TYPE
        {
            /// <summary>
            /// all coordinates are equal
            /// </summary>
            POINT,
            /// <summary>
            /// first and third coordinates are equal
            /// </summary>
            LINE,
            /// <summary>
            /// all coordinates are different
            /// </summary>
            TRIANGLE
        }

        /// <summary>
        /// x coordinate, vertex one
        /// </summary>
        public int aX;
        /// <summary>
        /// y coordinate, vertex one
        /// </summary>
        public int aY;
        /// <summary>
        /// x coordinate, vertex two
        /// </summary>
        public int bX;
        /// <summary>
        /// y coordinate, vertex two
        /// </summary>
        public int bY;
        /// <summary>
        /// x coordinate, vertex three
        /// </summary>
        public int cX;
        /// <summary>
        /// y coordinate, vertex three
        /// </summary>
        public int cY;
        /// <summary>
        /// represent if edge ab belongs to original shape
        /// </summary>
        public bool ab;
        /// <summary>
        /// represent if edge bc belongs to original shape
        /// </summary>
        public bool bc;
        /// <summary>
        /// represent if edge ca belongs to original shape
        /// </summary>
        public bool ca;
        /// <summary>
        /// triangle type
        /// </summary>
        public ShapeField.DecodedTriangle.TYPE type;
        /// <summary>
        /// default xtor
        /// </summary>
        public DecodedTriangle()
        {
        }

        /// <summary>
        /// Sets the values of the DecodedTriangle
        /// </summary>
        internal virtual void SetValues(int aX, int aY, bool ab, int bX, int bY, bool bc, int cX, int cY, bool ca)
        {
            this.aX = aX;
            this.aY = aY;
            this.ab = ab;
            this.bX = bX;
            this.bY = bY;
            this.bc = bc;
            this.cX = cX;
            this.cY = cY;
            this.ca = ca;
        }

        public override int GetHashCode()
        {
            return Objects.Hash(aX, aY, bX, bY, cX, cY, ab.GetHashCode(), bc.GetHashCode(), ca.GetHashCode());
        }

        public override bool Equals(object o)
        {
            DecodedTriangle other = (DecodedTriangle)o;
            return (aX == other.aX && bX == other.bX && cX == other.cX) && (aY == other.aY && bY == other.bY && cY == other.cY) && (ab == other.ab && bc == other.bc && ca == other.ca);
        }

        /// <summary>
        /// pretty print the triangle vertices
        /// </summary>
        public override string ToString()
        {
            string result = (aX + ", " + aY) + " " + (bX + ", " + bY) + " " + (cX + ", " + cY) + " " + ("[" + JavaText.Format(ab) + "," + JavaText.Format(bc) + "," + JavaText.Format(ca) + "]");
            return result;
        }
    }
}
