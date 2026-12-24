using System.Text;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Geo.GeoEncodingUtils;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// An indexed location field.
/// </para>
/// <para>
/// Finding all documents within a range at search time is efficient. Multiple values for the same
/// field in one document is allowed.
/// </para>
/// <para>
/// This field defines static factory methods for common operations:
/// </para>
/// <list type="bullet">
/// <item><description>newBoxQuery() for matching points within a bounding box.</description></item>
/// <item><description>newDistanceQuery() for matching points within a specified
///       distance.</description></item>
/// <item><description>newPolygonQuery() for matching points within an arbitrary polygon.</description></item>
/// <item><description>newGeometryQuery() for matching points within an arbitrary
///       geometry collection.</description></item>
/// </list>
/// <para>
/// If you also need per-document operations such as sort by distance, add a separate <see cref="LatLonDocValuesField"/> instance. If you also need to store the value, you should add a separate
/// <see cref="StoredField"/> instance.
/// </para>
/// <para>
/// <b>WARNING</b>: Values are indexed with some loss of precision from the original <c>double</c> values (4.190951585769653E-8 for the latitude component and 8.381903171539307E-8 for
/// longitude).
/// </para>
/// </summary>
/// <seealso cref="PointValues"/>
/// <seealso cref="LatLonDocValuesField"/>
public class LatLonPoint : Field
{
    /// <summary>
    /// LatLonPoint is encoded as integer values so number of bytes is 4
    /// </summary>
    public static readonly int BYTES = sizeof(int);
    /// <summary>
    /// <para>
    /// Type for an indexed LatLonPoint
    /// </para>
    /// <para>
    /// Each point stores two dimensions with 4 bytes per dimension.
    /// </para>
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
    /// <param name="latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref="ArgumentException">if latitude or longitude are out of bounds</exception>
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
            bytes = ((BytesRef)fieldsData).bytes;
        }

        int latitudeEncoded = EncodeLatitude(latitude);
        int longitudeEncoded = EncodeLongitude(longitude);
        NumericUtils.IntToSortableBytes(latitudeEncoded, bytes, 0);
        NumericUtils.IntToSortableBytes(longitudeEncoded, bytes, sizeof(int));
    }

    /// <summary>
    /// Creates a new LatLonPoint with the specified latitude and longitude
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="latitude">latitude value: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude value: must be within standard +/-180 coordinate bounds.</param>
    /// <exception cref="ArgumentException">if the field name is null or latitude or longitude are out of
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
        byte[] bytes = ((BytesRef)fieldsData).bytes;
        result.Append(JavaText.Format(DecodeLatitude(bytes, 0)));
        result.Append(',');
        result.Append(JavaText.Format(DecodeLongitude(bytes, sizeof(int))));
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
    /// <para>
    /// Create a query for matching a bounding box.
    /// </para>
    /// <para>
    /// The box may cross over the dateline.
    /// </para>
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="minLatitude">latitude lower bound: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="maxLatitude">latitude upper bound: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="minLongitude">longitude lower bound: must be within standard +/-180 coordinate bounds.</param>
    /// <param name="maxLongitude">longitude upper bound: must be within standard +/-180 coordinate bounds.</param>
    /// <returns>query matching points within this box</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, or the box has invalid coordinates.</exception>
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
                return JavaText.Format(DecodeLatitude(value, 0));
            }
            else if (dimension == 1)
            {
                return JavaText.Format(DecodeLongitude(value, 0));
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
    /// <param name="field">field name. must not be null.</param>
    /// <param name="latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name="radiusMeters">maximum distance from the center in meters: must be non-negative and
    ///     finite.</param>
    /// <returns>query matching points within this distance</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, location has invalid coordinates, or
    ///     radius is invalid.</exception>
    public static Query NewDistanceQuery(string field, double latitude, double longitude, double radiusMeters)
    {
        return new LatLonPointDistanceQuery(field, latitude, longitude, radiusMeters);
    }

    /// <summary>
    /// Create a query for matching one or more polygons.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="polygons">array of polygons. must not be null or empty</param>
    /// <returns>query matching points within this polygon</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>polygons</c> is null or empty</exception>
    /// <seealso cref="Polygon"/>
    public static Query NewPolygonQuery(string field, params Polygon[] polygons)
    {
        return NewGeometryQuery(field, ShapeField.QueryRelation.INTERSECTS, polygons);
    }

    /// <summary>
    /// Create a query for matching one or more geometries against the provided <see cref="Lucene.Documents.ShapeField.QueryRelation"/>. Line geometries are not supported for WITHIN relationship.
    /// </summary>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="queryRelation">The relation the points needs to satisfy with the provided geometries,
    ///     must not be null.</param>
    /// <param name="latLonGeometries">array of LatLonGeometries. must not be null or empty.</param>
    /// <returns>query matching points within at least one geometry.</returns>
    /// <exception cref="ArgumentException">if <c>field</c> is null, <c>queryRelation</c> is null,
    ///     <c>latLonGeometries</c> is null, empty or contain a null.</exception>
    /// <seealso cref="LatLonGeometry"/>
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
    /// Given a field that indexes point values into a <see cref="Lucene.Documents.LatLonPoint"/> and doc values into <see cref="LatLonDocValuesField"/>, this returns a query that scores documents based on their haversine
    /// distance in meters to <c>(originLat, originLon)</c>: <c>score = weight * pivotDistanceMeters / (pivotDistanceMeters + distance)</c>, ie. score is in the <c>[0, weight]</c> range, is equal to <c>weight</c> when the document's value is equal to <c>(originLat, originLon)</c> and is equal to <c>weight/2</c> when the document's value is distant
    /// of <c>pivotDistanceMeters</c> from <c>(originLat, originLon)</c>. In case of multi-valued
    /// fields, only the closest point to <c>(originLat, originLon)</c> will be considered. This query
    /// is typically useful to boost results based on distance by adding this query to a <see cref="Lucene.Search.BooleanClause.Occur.SHOULD"/> clause of a <see cref="BooleanQuery"/>.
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

    // TODO: what about multi-valued documents? what happens?
    /// <summary>
    /// <para>
    /// Finds the <c>n</c> nearest indexed points to the provided point, according to Haversine
    /// distance.
    /// </para>
    /// <para>
    /// This is functionally equivalent to running <see cref="MatchAllDocsQuery"/> with a <see cref="LatLonDocValuesField.NewDistanceSort"/>, but is far more efficient since it takes advantage of
    /// properties the indexed BKD tree. Multi-valued fields are currently not de-duplicated, so if a
    /// document had multiple instances of the specified field that make it into the top n, that
    /// document will appear more than once.
    /// </para>
    /// <para>
    /// Documents are ordered by ascending distance from the location. The value returned in <see cref="FieldDoc"/> for the hits contains a Double instance with the distance in meters.
    /// </para>
    /// </summary>
    /// <param name="searcher">IndexSearcher to find nearest points from.</param>
    /// <param name="field">field name. must not be null.</param>
    /// <param name="latitude">latitude at the center: must be within standard +/-90 coordinate bounds.</param>
    /// <param name="longitude">longitude at the center: must be within standard +/-180 coordinate bounds.</param>
    /// <param name="n">the number of nearest neighbors to retrieve.</param>
    /// <returns>TopFieldDocs containing documents ordered by distance, where the field value for each
    ///     <see cref="FieldDoc"/> is the distance in meters</returns>
    /// <exception cref="ArgumentException">if <c>field</c> or <c>searcher</c> is null, or if <c>latitude</c>, <c>longitude</c> or <c>n</c> are out-of-bounds</exception>
    /// <exception cref="IOException">if an IOException occurs while finding the points.</exception>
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
