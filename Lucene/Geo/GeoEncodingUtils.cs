using static Lucene.Geo.GeoUtils;
using static Lucene.Index.PointValues;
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

namespace Lucene.Geo;
public sealed class GeoEncodingUtils
{
    /// <summary>
    /// number of bits used for quantizing latitude and longitude values
    /// </summary>
    public static readonly short BITS = 32;
    private static readonly double LAT_SCALE = (0x1L << BITS) / 180d;
    private static readonly double LAT_DECODE = 1D / LAT_SCALE;
    private static readonly double LON_SCALE = (0x1L << BITS) / 360d;
    private static readonly double LON_DECODE = 1d / LON_SCALE;
    public static readonly int MIN_LON_ENCODED = EncodeLongitude(MIN_LON_INCL);
    public static readonly int MAX_LON_ENCODED = EncodeLongitude(MAX_LON_INCL);
    // No instance:
    private GeoEncodingUtils()
    {
    }

    /// <summary>
    /// Quantizes double (64 bit) latitude into 32 bits (rounding down: in the direction of -90)
    /// </summary>
    /// <param name = "latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <returns>encoded value as a 32-bit {@code int}</returns>
    /// <exception cref = "IllegalArgumentException">if latitude is out of bounds</exception>
    public static int EncodeLatitude(double latitude)
    {
        CheckLatitude(latitude);
        // the maximum possible value cannot be encoded without overflow
        if (latitude == 90.0D)
        {
            latitude = MathUtils.NextDown(latitude);
        }

        return (int)(Math.Floor(latitude / LAT_DECODE));
    }

    /// <summary>
    /// Quantizes double (64 bit) latitude into 32 bits (rounding up: in the direction of +90)
    /// </summary>
    /// <param name = "latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <returns>encoded value as a 32-bit {@code int}</returns>
    /// <exception cref = "IllegalArgumentException">if latitude is out of bounds</exception>
    public static int EncodeLatitudeCeil(double latitude)
    {
        GeoUtils.CheckLatitude(latitude);
        // the maximum possible value cannot be encoded without overflow
        if (latitude == 90.0D)
        {
            latitude = MathUtils.NextDown(latitude);
        }

        return (int)(Math.Ceiling(latitude / LAT_DECODE));
    }

    /// <summary>
    /// Quantizes double (64 bit) longitude into 32 bits (rounding down: in the direction of -180)
    /// </summary>
    /// <param name = "longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <returns>encoded value as a 32-bit {@code int}</returns>
    /// <exception cref = "IllegalArgumentException">if longitude is out of bounds</exception>
    public static int EncodeLongitude(double longitude)
    {
        CheckLongitude(longitude);
        // the maximum possible value cannot be encoded without overflow
        if (longitude == 180.0D)
        {
            longitude = MathUtils.NextDown(longitude);
        }

        return (int)(Math.Floor(longitude / LON_DECODE));
    }

    /// <summary>
    /// Quantizes double (64 bit) longitude into 32 bits (rounding up: in the direction of +180)
    /// </summary>
    /// <param name = "longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <returns>encoded value as a 32-bit {@code int}</returns>
    /// <exception cref = "IllegalArgumentException">if longitude is out of bounds</exception>
    public static int EncodeLongitudeCeil(double longitude)
    {
        GeoUtils.CheckLongitude(longitude);
        // the maximum possible value cannot be encoded without overflow
        if (longitude == 180.0D)
        {
            longitude = MathUtils.NextDown(longitude);
        }

        return (int)(Math.Ceiling(longitude / LON_DECODE));
    }

    /// <summary>
    /// Turns quantized value from {@link #encodeLatitude} back into a double.
    /// </summary>
    /// <param name = "encoded">encoded value: 32-bit quantized value.</param>
    /// <returns>decoded latitude value.</returns>
    public static double DecodeLatitude(int encoded)
    {
        double result = encoded * LAT_DECODE;
        if (Asserts.Enabled && !(result >= MIN_LAT_INCL && result < MAX_LAT_INCL))
            throw new InvalidOperationException("result>=MIN_LAT_INCL&&result<MAX_LAT_INCL");
        return result;
    }

    /// <summary>
    /// Turns quantized value from byte array back into a double.
    /// </summary>
    /// <param name = "src">byte array containing 4 bytes to decode at {@code offset}</param>
    /// <param name = "offset">offset into {@code src} to decode from.</param>
    /// <returns>decoded latitude value.</returns>
    public static double DecodeLatitude(byte[] src, int offset)
    {
        return DecodeLatitude(NumericUtils.SortableBytesToInt(src, offset));
    }

    /// <summary>
    /// Turns quantized value from {@link #encodeLongitude} back into a double.
    /// </summary>
    /// <param name = "encoded">encoded value: 32-bit quantized value.</param>
    /// <returns>decoded longitude value.</returns>
    public static double DecodeLongitude(int encoded)
    {
        double result = encoded * LON_DECODE;
        if (Asserts.Enabled && !(result >= MIN_LON_INCL && result < MAX_LON_INCL))
            throw new InvalidOperationException("result>=MIN_LON_INCL&&result<MAX_LON_INCL");
        return result;
    }

    /// <summary>
    /// Turns quantized value from byte array back into a double.
    /// </summary>
    /// <param name = "src">byte array containing 4 bytes to decode at {@code offset}</param>
    /// <param name = "offset">offset into {@code src} to decode from.</param>
    /// <returns>decoded longitude value.</returns>
    public static double DecodeLongitude(byte[] src, int offset)
    {
        return DecodeLongitude(NumericUtils.SortableBytesToInt(src, offset));
    }

    /// <summary>
    /// Create a predicate that checks whether points are within a distance of a given point. It works
    /// by computing the bounding box around the circle that is defined by the given points/distance
    /// and splitting it into between 1024 and 4096 smaller boxes (4096*0.75^2=2304 on average). Then
    /// for each sub box, it computes the relation between this box and the distance query. Finally at
    /// search time, it first computes the sub box that the point belongs to, most of the time, no
    /// distance computation will need to be performed since all points from the sub box will either be
    /// in or out of the circle.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static DistancePredicate CreateDistancePredicate(double lat, double lon, double radiusMeters)
    {
        Rectangle boundingBox = Rectangle.FromPointDistance(lat, lon, radiusMeters);
        double axisLat = Rectangle.AxisLat(lat, radiusMeters);
        double distanceSortKey = GeoUtils.DistanceQuerySortKey(radiusMeters);
        Func<Rectangle, Lucene.Index.PointValues.Relation> boxToRelation = ((box) => GeoUtils.Relate(box.minLat, box.maxLat, box.minLon, box.maxLon, lat, lon, distanceSortKey, axisLat));
        Grid subBoxes = CreateSubBoxes(boundingBox.minLat, boundingBox.maxLat, boundingBox.minLon, boundingBox.maxLon, boxToRelation);
        return new DistancePredicate(subBoxes.latShift, subBoxes.lonShift, subBoxes.latBase, subBoxes.lonBase, subBoxes.maxLatDelta, subBoxes.maxLonDelta, subBoxes.relations, lat, lon, distanceSortKey);
    }

    /// <summary>
    /// Create a predicate that checks whether points are within a geometry. It works the same way as
    /// {@link #createDistancePredicate}.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Component2DPredicate CreateComponentPredicate(Component2D tree)
    {
        Func<Rectangle, Lucene.Index.PointValues.Relation> boxToRelation = ((box) => tree.Relate(box.minLon, box.maxLon, box.minLat, box.maxLat));
        Grid subBoxes = CreateSubBoxes(tree.GetMinY(), tree.GetMaxY(), tree.GetMinX(), tree.GetMaxX(), boxToRelation);
        return new Component2DPredicate(subBoxes.latShift, subBoxes.lonShift, subBoxes.latBase, subBoxes.lonBase, subBoxes.maxLatDelta, subBoxes.maxLonDelta, subBoxes.relations, tree);
    }

    private static Grid CreateSubBoxes(double shapeMinLat, double shapeMaxLat, double shapeMinLon, double shapeMaxLon, Func<Rectangle, Lucene.Index.PointValues.Relation> boxToRelation)
    {
        int minLat = EncodeLatitudeCeil(shapeMinLat);
        int maxLat = EncodeLatitude(shapeMaxLat);
        int minLon = EncodeLongitudeCeil(shapeMinLon);
        int maxLon = EncodeLongitude(shapeMaxLon);
        if (maxLat < minLat || (shapeMaxLon >= shapeMinLon && maxLon < minLon))
        {
            // the box cannot match any quantized point
            return new Grid(1, 1, 0, 0, 0, 0, new byte[0]);
        }

        int latShift, lonShift;
        int latBase, lonBase;
        int maxLatDelta, maxLonDelta;
        {
            long minLat2 = (long)(minLat) - int.MinValue;
            long maxLat2 = (long)(maxLat) - int.MinValue;
            latShift = ComputeShift(minLat2, maxLat2);
            latBase = (int)((minLat2 >>> latShift));
            maxLatDelta = (int)((maxLat2 >>> latShift)) - latBase + 1;
            if (Asserts.Enabled && !(maxLatDelta > 0))
                throw new InvalidOperationException("maxLatDelta>0");
        }

        {
            long minLon2 = (long)(minLon) - int.MinValue;
            long maxLon2 = (long)(maxLon) - int.MinValue;
            if (shapeMaxLon < shapeMinLon)
            {
                // crosses dateline
                // wrap
                maxLon2 += 1L << 32;
            }

            lonShift = ComputeShift(minLon2, maxLon2);
            lonBase = (int)((minLon2 >>> lonShift));
            maxLonDelta = (int)((maxLon2 >>> lonShift)) - lonBase + 1;
            if (Asserts.Enabled && !(maxLonDelta > 0))
                throw new InvalidOperationException("maxLonDelta>0");
        }

        byte[] relations = new byte[maxLatDelta * maxLonDelta];
        for (int i = 0; i < maxLatDelta; ++i)
        {
            for (int j = 0; j < maxLonDelta; ++j)
            {
                int boxMinLat = ((latBase + i) << latShift) + int.MinValue;
                int boxMinLon = ((lonBase + j) << lonShift) + int.MinValue;
                int boxMaxLat = boxMinLat + (1 << latShift) - 1;
                int boxMaxLon = boxMinLon + (1 << lonShift) - 1;
                relations[i * maxLonDelta + j] = (byte)(boxToRelation.Apply(new Rectangle(DecodeLatitude(boxMinLat), DecodeLatitude(boxMaxLat), DecodeLongitude(boxMinLon), DecodeLongitude(boxMaxLon))).Ordinal());
            }
        }

        return new Grid(latShift, lonShift, latBase, lonBase, maxLatDelta, maxLonDelta, relations);
    }

    /// <summary>
    /// Compute the minimum shift value so that {@code (b>>>shift)-(a>>>shift)} is less that {@code
    /// ARITY}.
    /// </summary>
    private static int ComputeShift(long a, long b)
    {
        if (Asserts.Enabled && !(a <= b))
            throw new InvalidOperationException("a<=b");
        // We enforce a shift of at least 1 so that when we work with unsigned ints
        // by doing (lat - MIN_VALUE), the result of the shift (lat - MIN_VALUE) >>> shift
        // can be used for comparisons without particular care: the sign bit has
        // been cleared so comparisons work the same for signed and unsigned ints
        for (int shift = 1;; ++shift)
        {
            long delta = (b >>> shift) - (a >>> shift);
            if (delta >= 0 && delta < Grid.ARITY)
            {
                return shift;
            }
        }
    }

    public class Grid
    {
        internal static readonly int ARITY = 64;
        internal readonly int latShift, lonShift;
        internal readonly int latBase, lonBase;
        internal readonly int maxLatDelta, maxLonDelta;
        internal readonly byte[] relations;
        internal Grid(int latShift, int lonShift, int latBase, int lonBase, int maxLatDelta, int maxLonDelta, byte[] relations)
        {
            if (latShift < 1 || latShift > 31)
            {
                throw new ArgumentException();
            }

            if (lonShift < 1 || lonShift > 31)
            {
                throw new ArgumentException();
            }

            this.latShift = latShift;
            this.lonShift = lonShift;
            this.latBase = latBase;
            this.lonBase = lonBase;
            this.maxLatDelta = maxLatDelta;
            this.maxLonDelta = maxLonDelta;
            this.relations = relations;
        }
    }

    /// <summary>
    /// A predicate that checks whether a given point is within a distance of another point.
    /// </summary>
    public class DistancePredicate : Grid
    {
        private readonly double lat, lon;
        private readonly double distanceKey;
        internal DistancePredicate(int latShift, int lonShift, int latBase, int lonBase, int maxLatDelta, int maxLonDelta, byte[] relations, double lat, double lon, double distanceKey) : base(latShift, lonShift, latBase, lonBase, maxLatDelta, maxLonDelta, relations)
        {
            this.lat = lat;
            this.lon = lon;
            this.distanceKey = distanceKey;
        }

        /// <summary>
        /// Check whether the given point is within a distance of another point. NOTE: this operates
        /// directly on the encoded representation of points.
        /// </summary>
        public virtual bool Test(int lat, int lon)
        {
            int lat2 = ((lat - int.MinValue) >>> latShift);
            if (lat2 < latBase || lat2 - latBase >= maxLatDelta)
            {
                return false;
            }

            int lon2 = ((lon - int.MinValue) >>> lonShift);
            if (lon2 < lonBase)
            {
                // wrap
                lon2 += 1 << (32 - lonShift);
            }

            if (Asserts.Enabled && !((uint)lon2 >= lonBase))
                throw new InvalidOperationException("Integer.ToUnsignedLong(lon2)>=lonBase");
            if (Asserts.Enabled && !(lon2 - lonBase >= 0))
                throw new InvalidOperationException("lon2-lonBase>=0");
            if (lon2 - lonBase >= maxLonDelta)
            {
                return false;
            }

            int relation = relations[(lat2 - latBase) * maxLonDelta + (lon2 - lonBase)];
            if (relation == Relation.CELL_CROSSES_QUERY.Ordinal())
            {
                return SloppyMath.HaversinSortKey(DecodeLatitude(lat), DecodeLongitude(lon), this.lat, this.lon) <= distanceKey;
            }
            else
            {
                return relation == Relation.CELL_INSIDE_QUERY.Ordinal();
            }
        }
    }

    /// <summary>
    /// A predicate that checks whether a given point is within a component2D geometry.
    /// </summary>
    public class Component2DPredicate : Grid
    {
        private readonly Component2D tree;
        internal Component2DPredicate(int latShift, int lonShift, int latBase, int lonBase, int maxLatDelta, int maxLonDelta, byte[] relations, Component2D tree) : base(latShift, lonShift, latBase, lonBase, maxLatDelta, maxLonDelta, relations)
        {
            this.tree = tree;
        }

        /// <summary>
        /// Check whether the given point is within the considered polygon. NOTE: this operates directly
        /// on the encoded representation of points.
        /// </summary>
        public virtual bool Test(int lat, int lon)
        {
            int lat2 = ((lat - int.MinValue) >>> latShift);
            if (lat2 < latBase || lat2 - latBase >= maxLatDelta)
            {
                return false;
            }

            int lon2 = ((lon - int.MinValue) >>> lonShift);
            if (lon2 < lonBase)
            {
                // wrap
                lon2 += 1 << (32 - lonShift);
            }

            if (Asserts.Enabled && !((uint)lon2 >= lonBase))
                throw new InvalidOperationException("Integer.ToUnsignedLong(lon2)>=lonBase");
            if (Asserts.Enabled && !(lon2 - lonBase >= 0))
                throw new InvalidOperationException("lon2-lonBase>=0");
            if (lon2 - lonBase >= maxLonDelta)
            {
                return false;
            }

            int relation = relations[(lat2 - latBase) * maxLonDelta + (lon2 - lonBase)];
            if (relation == Relation.CELL_CROSSES_QUERY.Ordinal())
            {
                return tree.Contains(DecodeLongitude(lon), DecodeLatitude(lat));
            }
            else
            {
                return relation == Relation.CELL_INSIDE_QUERY.Ordinal();
            }
        }
    }
}