using static Lucene.Geo.GeoEncodingUtils;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using static Lucene.Search.BooleanClause;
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
using System.Globalization;

namespace Lucene.Document;
public class LatLonPoint : Lucene.Document.Field
{
    /// <summary>
    /// LatLonPoint is encoded as integer values so number of bytes is 4
    /// </summary>
    public static readonly int BYTES = sizeof(int);
    /// <summary>
    /// Type for an indexed LatLonPoint
    /// 
    /// <p>Each point stores two dimensions with 4 bytes per dimension.
    /// </summary>
    public static readonly FieldType TYPE = new FieldType();
    static LatLonPoint()
    {
        TYPE.SetDimensions(2, sizeof(int));
        TYPE.Freeze();
    }

    /// <summary>
    /// Change the values of this field
    /// </summary>
    /// <param name = "latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref = "IllegalArgumentException">if latitude or longitude are out of bounds</exception>
    public virtual void SetLocationValue(double latitude, double longitude)
    {
        byte[] bytes;
        if (fieldsData == null)
        {
            bytes = new byte[8];
            fieldsData = new BytesRef(bytes);
        }
        else
        {
            bytes = ((BytesRef)(fieldsData)).bytes;
        }

        int latitudeEncoded = EncodeLatitude(latitude);
        int longitudeEncoded = EncodeLongitude(longitude);
        NumericUtils.IntToSortableBytes(latitudeEncoded, bytes, 0);
        NumericUtils.IntToSortableBytes(longitudeEncoded, bytes, sizeof(int));
    }

    /// <summary>
    /// Creates a new LatLonPoint with the specified latitude and longitude
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null or latitude or longitude are out of
    ///     bounds</exception>
    public LatLonPoint(string name, double latitude, double longitude) : base(name, TYPE)
    {
        SetLocationValue(latitude, longitude);
    }

    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(GetType().GetSimpleName());
        result.Append(" <");
        result.Append(name);
        result.Append(':');
        byte[] bytes = ((BytesRef)(fieldsData)).bytes;
        result.Append(DecodeLatitude(bytes, 0));
        result.Append(',');
        result.Append(DecodeLongitude(bytes, sizeof(int)));
        result.Append('>');
        return result.ToString();
    }

    /// <summary>
    /// sugar encodes a single point as a byte array
    /// </summary>
    private static byte[] Encode(double latitude, double longitude)
    {
        byte[] bytes = new byte[2 * sizeof(int)];
        NumericUtils.IntToSortableBytes(EncodeLatitude(latitude), bytes, 0);
        NumericUtils.IntToSortableBytes(EncodeLongitude(longitude), bytes, sizeof(int));
        return bytes;
    }

    /// <summary>
    /// sugar encodes a single point as a byte array, rounding values up
    /// </summary>
    private static byte[] EncodeCeil(double latitude, double longitude)
    {
        byte[] bytes = new byte[2 * sizeof(int)];
        NumericUtils.IntToSortableBytes(EncodeLatitudeCeil(latitude), bytes, 0);
        NumericUtils.IntToSortableBytes(EncodeLongitudeCeil(longitude), bytes, sizeof(int));
        return bytes;
    }

    /// <summary>
    /// helper: checks a fieldinfo and throws exception if its definitely not a LatLonPoint
    /// </summary>
    internal static void CheckCompatible(FieldInfo fieldInfo)
    {
        // point/dv properties could be "unset", if you e.g. used only StoredField with this same name
        // in the segment.
        if (fieldInfo.GetPointDimensionCount() != 0 && fieldInfo.GetPointDimensionCount() != TYPE.PointDimensionCount())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with numDims=" + fieldInfo.GetPointDimensionCount() + " but this point type has numDims=" + TYPE.PointDimensionCount() + ", is the field really a LatLonPoint?");
        }

        if (fieldInfo.GetPointNumBytes() != 0 && fieldInfo.GetPointNumBytes() != TYPE.PointNumBytes())
        {
            throw new ArgumentException("field=\"" + fieldInfo.name + "\" was indexed with bytesPerDim=" + fieldInfo.GetPointNumBytes() + " but this point type has bytesPerDim=" + TYPE.PointNumBytes() + ", is the field really a LatLonPoint?");
        }
    }

    // static methods for generating queries
    /// <summary>
    /// Create a query for matching a bounding box.
    /// 
    /// <p>The box may cross over the dateline.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "minLatitude">latitude lower bound: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "maxLatitude">latitude upper bound: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "minLongitude">longitude lower bound: must be within standard +/-180 coordinate bounds.</param>
    /// <param name = "maxLongitude">longitude upper bound: must be within standard +/-180 coordinate bounds.</param>
    /// <returns>query matching points within this box</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, or the box has invalid coordinates.</exception>
    public static Query NewBoxQuery(string field, double minLatitude, double maxLatitude, double minLongitude, double maxLongitude)
    {
        // exact double values of lat=90.0D and lon=180.0D must be treated special as they are not
        // represented in the encoding
        // and should not drag in extra bogus junk! TODO: should encodeCeil just throw
        // ArithmeticException to be less trappy here?
        if (minLatitude == 90.0)
        {
            // range cannot match as 90.0 can never exist
            return new MatchNoDocsQuery("LatLonPoint.newBoxQuery with minLatitude=90.0");
        }

        if (minLongitude == 180.0)
        {
            if (maxLongitude == 180.0)
            {
                // range cannot match as 180.0 can never exist
                return new MatchNoDocsQuery("LatLonPoint.newBoxQuery with minLongitude=maxLongitude=180.0");
            }
            else if (maxLongitude < minLongitude)
            {
                // encodeCeil() with dateline wrapping!
                minLongitude = -180.0;
            }
        }

        byte[] lower = EncodeCeil(minLatitude, minLongitude);
        byte[] upper = Encode(maxLatitude, maxLongitude);
        // Crosses date line: we just rewrite into OR of two bboxes, with longitude as an open range:
        if (maxLongitude < minLongitude)
        {
            // Disable coord here because a multi-valued doc could match both rects and get unfairly
            // boosted:
            BooleanQuery.Builder q = new BooleanQuery.Builder();
            // E.g.: maxLon = -179, minLon = 179
            byte[] leftOpen = (byte[])lower.Clone();
            // leave longitude open
            NumericUtils.IntToSortableBytes(int.MinValue, leftOpen, sizeof(int));
            Query left = NewBoxInternal(field, leftOpen, upper);
            q.Add(new BooleanClause(left, BooleanClause.Occur.SHOULD));
            byte[] rightOpen = (byte[])upper.Clone();
            // leave longitude open
            NumericUtils.IntToSortableBytes(int.MaxValue, rightOpen, sizeof(int));
            Query right = NewBoxInternal(field, lower, rightOpen);
            q.Add(new BooleanClause(right, BooleanClause.Occur.SHOULD));
            return new ConstantScoreQuery(q.Build());
        }
        else
        {
            return NewBoxInternal(field, lower, upper);
        }
    }

    private static Query NewBoxInternal(string field, byte[] min, byte[] max)
    {
        return new AnonymousPointRangeQuery(field, min, max, 2);
    }

    private sealed class AnonymousPointRangeQuery : PointRangeQuery
    {
        public AnonymousPointRangeQuery(string field, byte[] lowerPoint, byte[] upperPoint, int numDims) : base(field, lowerPoint, upperPoint, numDims)
        {
        }

        protected override string ToString(int dimension, byte[] value)
        {
            if (dimension == 0)
            {
                return Convert.ToString(DecodeLatitude(value, 0), CultureInfo.InvariantCulture);
            }
            else if (dimension == 1)
            {
                return Convert.ToString(DecodeLongitude(value, 0), CultureInfo.InvariantCulture);
            }
            else
            {
                throw new InvalidOperationException();
            }
        }
    }

    /// <summary>
    /// Create a query for matching points within the specified distance of the supplied location.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name = "radiusMeters">maximum distance from the center in meters: must be non-negative and
    ///     finite.</param>
    /// <returns>query matching points within this distance</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, location has invalid coordinates, or
    ///     radius is invalid.</exception>
    public static Query NewDistanceQuery(string field, double latitude, double longitude, double radiusMeters)
    {
        return new LatLonPointDistanceQuery(field, latitude, longitude, radiusMeters);
    }

    /// <summary>
    /// Create a query for matching one or more polygons.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "polygons">array of polygons. must not be null or empty</param>
    /// <returns>query matching points within this polygon</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code polygons} is null or empty</exception>
    /// <remarks>@seePolygon</remarks>
    public static Query NewPolygonQuery(string field, params Polygon[] polygons)
    {
        return NewGeometryQuery(field, ShapeField.QueryRelation.INTERSECTS, polygons);
    }

    /// <summary>
    /// Create a query for matching one or more geometries against the provided {@link
    /// ShapeField.QueryRelation}. Line geometries are not supported for WITHIN relationship.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "queryRelation">The relation the points needs to satisfy with the provided geometries,
    ///     must not be null.</param>
    /// <param name = "latLonGeometries">array of LatLonGeometries. must not be null or empty.</param>
    /// <returns>query matching points within at least one geometry.</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, {@code queryRelation} is null,
    ///     {@code latLonGeometries} is null, empty or contain a null.</exception>
    /// <remarks>@seeLatLonGeometry</remarks>
    public static Query NewGeometryQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] latLonGeometries)
    {
        if (queryRelation == ShapeField.QueryRelation.INTERSECTS && latLonGeometries.Length == 1)
        {
            if (latLonGeometries[0] is Rectangle rect)
            {
                return NewBoxQuery(field, rect.minLat, rect.maxLat, rect.minLon, rect.maxLon);
            }

            if (latLonGeometries[0] is Circle circle)
            {
                return NewDistanceQuery(field, circle.GetLat(), circle.GetLon(), circle.GetRadius());
            }
        }

        if (queryRelation == ShapeField.QueryRelation.CONTAINS)
        {
            return MakeContainsGeometryQuery(field, latLonGeometries);
        }

        return new LatLonPointQuery(field, queryRelation, latLonGeometries);
    }

    private static Query MakeContainsGeometryQuery(string field, params LatLonGeometry[] latLonGeometries)
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        foreach (LatLonGeometry geometry in latLonGeometries)
        {
            if ((geometry is Point) == false)
            {
                return new MatchNoDocsQuery("Contains LatLonPoint.newGeometryQuery with non-point geometries");
            }

            builder.Add(new LatLonPointQuery(field, ShapeField.QueryRelation.CONTAINS, geometry), BooleanClause.Occur.MUST);
        }

        return new ConstantScoreQuery(builder.Build());
    }

    /// <summary>
    /// Given a field that indexes point values into a {@link LatLonPoint} and doc values into {@link
    /// LatLonDocValuesField}, this returns a query that scores documents based on their haversine
    /// distance in meters to {@code (originLat, originLon)}: {@code score = weight *
    /// pivotDistanceMeters / (pivotDistanceMeters + distance)}, ie. score is in the {@code [0,
    /// weight]} range, is equal to {@code weight} when the document's value is equal to {@code
    /// (originLat, originLon)} and is equal to {@code weight/2} when the document's value is distant
    /// of {@code pivotDistanceMeters} from {@code (originLat, originLon)}. In case of multi-valued
    /// fields, only the closest point to {@code (originLat, originLon)} will be considered. This query
    /// is typically useful to boost results based on distance by adding this query to a {@link
    /// Occur#SHOULD} clause of a {@link BooleanQuery}.
    /// </summary>
    public static Query NewDistanceFeatureQuery(string field, float weight, double originLat, double originLon, double pivotDistanceMeters)
    {
        Query query = new LatLonPointDistanceFeatureQuery(field, originLat, originLon, pivotDistanceMeters);
        if (weight != 1F)
        {
            query = new BoostQuery(query, weight);
        }

        return query;
    }

    /// <summary>
    /// Finds the {@code n} nearest indexed points to the provided point, according to Haversine
    /// distance.
    /// 
    /// <p>This is functionally equivalent to running {@link MatchAllDocsQuery} with a {@link
    /// LatLonDocValuesField#newDistanceSort}, but is far more efficient since it takes advantage of
    /// properties the indexed BKD tree. Multi-valued fields are currently not de-duplicated, so if a
    /// document had multiple instances of the specified field that make it into the top n, that
    /// document will appear more than once.
    /// 
    /// <p>Documents are ordered by ascending distance from the location. The value returned in {@link
    /// FieldDoc} for the hits contains a Double instance with the distance in meters.
    /// </summary>
    /// <param name = "searcher">IndexSearcher to find nearest points from.</param>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name = "longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name = "n">the number of nearest neighbors to retrieve.</param>
    /// <returns>TopFieldDocs containing documents ordered by distance, where the field value for each
    ///     {@link FieldDoc} is the distance in meters</returns>
    /// <exception cref = "IllegalArgumentException">if {@code field} or {@code searcher} is null, or if {@code
    ///     latitude}, {@code longitude} or {@code n} are out-of-bounds</exception>
    /// <exception cref = "IOException">if an IOException occurs while finding the points.</exception>
     // TODO: what about multi-valued documents? what happens?
    public static TopFieldDocs Nearest(IndexSearcher searcher, string field, double latitude, double longitude, int n)
    {
        GeoUtils.CheckLatitude(latitude);
        GeoUtils.CheckLongitude(longitude);
        if (n < 1)
        {
            throw new ArgumentException("n must be at least 1; got " + n);
        }

        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (searcher == null)
        {
            throw new ArgumentException("searcher must not be null");
        }

        IList<PointValues> readers = new List<PointValues>();
        IntArrayList docBases = new IntArrayList();
        IList<Bits> liveDocs = new List<Bits>();
        int totalHits = 0;
        foreach (LeafReaderContext leaf in searcher.GetIndexReader().Leaves())
        {
            PointValues points = leaf.Reader().GetPointValues(field);
            if (points != null)
            {
                totalHits += points.GetDocCount();
                readers.Add(points);
                docBases.Add(leaf.docBase);
                liveDocs.Add(leaf.Reader().GetLiveDocs());
            }
        }

        NearestNeighbor.NearestHit[] hits = NearestNeighbor.Nearest(latitude, longitude, readers, liveDocs, docBases, n);
        // Convert to TopFieldDocs:
        ScoreDoc[] scoreDocs = new ScoreDoc[hits.Length];
        for (int i = 0; i < hits.Length; i++)
        {
            NearestNeighbor.NearestHit hit = hits[i];
            double hitDistance = SloppyMath.HaversinMeters(hit.distanceSortKey);
            scoreDocs[i] = new FieldDoc(hit.docID, 0.0F, new object[] { hitDistance });
        }

        return new TopFieldDocs(new TotalHits(totalHits, TotalHits.Relation.EQUAL_TO), scoreDocs, null);
    }
}