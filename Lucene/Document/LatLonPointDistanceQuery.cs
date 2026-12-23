using static Lucene.Geo.GeoEncodingUtils;
using Lucene.Geo;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Search;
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

namespace Lucene.Document;
internal sealed class LatLonPointDistanceQuery : Query
{
    internal readonly string field;
    internal readonly double latitude;
    internal readonly double longitude;
    internal readonly double radiusMeters;
    public LatLonPointDistanceQuery(string field, double latitude, double longitude, double radiusMeters)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (double.IsFinite(radiusMeters) == false || radiusMeters < 0)
        {
            throw new ArgumentException("radiusMeters: '" + radiusMeters + "' is invalid");
        }

        GeoUtils.CheckLatitude(latitude);
        GeoUtils.CheckLongitude(longitude);
        this.field = field;
        this.latitude = latitude;
        this.longitude = longitude;
        this.radiusMeters = radiusMeters;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Rectangle box = Rectangle.FromPointDistance(latitude, longitude, radiusMeters);
        // create bounding box(es) for the distance range
        // these are pre-encoded with LatLonPoint's encoding
        int minLat = EncodeLatitude(box.minLat);
        int maxLat = EncodeLatitude(box.maxLat);
        int minLon;
        int maxLon;
        // second set of longitude ranges to check (for cross-dateline case)
        int minLon2;
        // crosses dateline: split
        if (box.CrossesDateline())
        {
            // box1
            minLon = int.MinValue;
            maxLon = EncodeLongitude(box.maxLon);
            // box2
            minLon2 = EncodeLongitude(box.minLon);
        }
        else
        {
            minLon = EncodeLongitude(box.minLon);
            maxLon = EncodeLongitude(box.maxLon);
            // disable box2
            minLon2 = int.MaxValue;
        }

        // compute exact sort key: avoid any asin() computations
        double sortKey = GeoUtils.DistanceQuerySortKey(radiusMeters);
        double axisLat = Rectangle.AxisLat(latitude, radiusMeters);
        return new AnonymousConstantScoreWeight(this, boost, this, maxLat, minLat, maxLon, minLon, minLon2, sortKey, axisLat, scoreMode);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        internal long cost = -1;
        public override Scorer Get(long leadCost)
        {
            if (values.GetDocCount() == reader.MaxDoc() && values.GetDocCount() == values.Size() && Cost() > reader.MaxDoc() / 2)
            {
                // If all docs have exactly one value and the cost is greater
                // than half the leaf size then maybe we can make things faster
                // by computing the set of documents that do NOT match the range
                FixedBitSet result = new FixedBitSet(reader.MaxDoc());
                result.Set(0, reader.MaxDoc());
                long[] cost = new long[]
                {
                    reader.MaxDoc()
                };
                values.Intersect(this.pclass.GetInverseIntersectVisitor(result, cost));
                DocIdSetIterator iterator = new BitSetIterator(result, cost[0]);
                return new ConstantScoreScorer(this.pclass.Score(), scoreMode, iterator);
            }

            values.Intersect(visitor);
            return new ConstantScoreScorer(this.pclass.Score(), scoreMode, result.Build().GetEnumerator());
        }

        public override long Cost()
        {
            if (cost == -1)
            {
                cost = values.EstimateDocCount(visitor);
            }

            if (Asserts.Enabled && !(cost >= 0))
                throw new InvalidOperationException("cost>=0");
            return cost;
        }

        private AnonymousConstantScoreWeight pclass;
        private readonly PointValues values;
        private readonly LeafReader reader;
        private readonly Lucene.Index.PointValues.IntersectVisitor visitor;
        private readonly // matching docids
        DocIdSetBuilder result;
        private readonly ScoreMode scoreMode;

        public AnonymousScorerSupplier(AnonymousConstantScoreWeight pclass, PointValues values, LeafReader reader, Lucene.Index.PointValues.IntersectVisitor visitor, // matching docids
        DocIdSetBuilder result, ScoreMode scoreMode)
        {
            this.values = values;
            this.reader = reader;
            this.visitor = visitor;
            this.result = result;
            this.scoreMode = scoreMode;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        internal DocIdSetBuilder.BulkAdder adder;
        private AnonymousConstantScoreWeight pclass;
        public override void Grow(int count)
        {
            adder = result.Grow(count);
        }

        public override void Visit(int docID)
        {
            adder.Add(docID);
        }

        public override void Visit(IntsRef @ref)
        {
            adder.Add(@ref);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            adder.Add(iterator);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (this.pclass.Matches(packedValue))
            {
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (this.pclass.Matches(packedValue))
            {
                adder.Add(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return this.pclass.Relate(minPackedValue, maxPackedValue);
        }

        private readonly DocIdSetBuilder result;
        public AnonymousLuceneIndexPointValuesIntersectVisitor(AnonymousConstantScoreWeight pclass, DocIdSetBuilder result)
        {
            this.result = result;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor1 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            result.Clear(docID);
            cost[0]--;
        }

        public override void Visit(IntsRef @ref)
        {
            for (int i = 0; i < @ref.length; i++)
            {
                result.Clear(@ref.ints[@ref.offset + i]);
            }

            cost[0] = Math.Max(0, cost[0] - @ref.length);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            result.AndNot(iterator);
            cost[0] = Math.Max(0, cost[0] - iterator.Cost());
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (this.pclass.Matches(packedValue) == false)
            {
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (this.pclass.Matches(packedValue) == false)
            {
                Visit(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            Lucene.Index.PointValues.Relation relation = this.pclass.Relate(minPackedValue, maxPackedValue);
            switch (relation)
            {
                case Relation.CELL_INSIDE_QUERY:
                    // all points match, skip this subtree
                    return Relation.CELL_OUTSIDE_QUERY;
                case Relation.CELL_OUTSIDE_QUERY:
                    // none of the points match, clear all documents
                    return Relation.CELL_INSIDE_QUERY;
                case Relation.CELL_CROSSES_QUERY:
                default:
                    return relation;
                    break;
            }
        }

        private readonly FixedBitSet result;
        private readonly long[] cost;
        private AnonymousConstantScoreWeight pclass;
        public AnonymousLuceneIndexPointValuesIntersectVisitor1(AnonymousConstantScoreWeight pclass, FixedBitSet result, long[] cost)
        {
            this.result = result;
            this.cost = cost;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        internal readonly GeoEncodingUtils.DistancePredicate distancePredicate ;
        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (values == null)
            {
                // No docs in this segment had any points fields
                return null;
            }

            FieldInfo fieldInfo = reader.GetFieldInfos().FieldInfo(this.pclass.field);
            if (fieldInfo == null)
            {
                // No docs in this segment indexed this field at all
                return null;
            }

            LatLonPoint.CheckCompatible(fieldInfo);
            // matching docids
            DocIdSetBuilder result = new DocIdSetBuilder(reader.MaxDoc(), values);
            Lucene.Index.PointValues.IntersectVisitor visitor = GetIntersectVisitor(result);
            return new AnonymousScorerSupplier(this, values, reader, visitor, result, scoreMode);
        }

        internal bool Matches(byte[] packedValue)
        {
            int lat = NumericUtils.SortableBytesToInt(packedValue, 0);
            // bounding box check
            if (lat > maxLat || lat < minLat)
            {
                // latitude out of bounding box range
                return false;
            }

            int lon = NumericUtils.SortableBytesToInt(packedValue, sizeof(int));
            if ((lon > maxLon || lon < minLon) && lon < minLon2)
            {
                // longitude out of bounding box range
                return false;
            }

            return distancePredicate.Test(lat, lon);
        }

        // algorithm: we create a bounding box (two bounding boxes if we cross the dateline).
        // 1. check our bounding box(es) first. if the subtree is entirely outside of those, bail.
        // 2. check if the subtree is disjoint. it may cross the bounding box but not intersect with
        // circle
        // 3. see if the subtree is fully contained. if the subtree is enormous along the x axis,
        // wrapping half way around the world, etc: then this can't work, just go to step 4.
        // 4. recurse naively (subtrees crossing over circle edge)
        internal Lucene.Index.PointValues.Relation Relate(byte[] minPackedValue, byte[] maxPackedValue)
        {
            int latLowerBound = NumericUtils.SortableBytesToInt(minPackedValue, 0);
            int latUpperBound = NumericUtils.SortableBytesToInt(maxPackedValue, 0);
            if (latLowerBound > maxLat || latUpperBound < minLat)
            {
                // latitude out of bounding box range
                return Relation.CELL_OUTSIDE_QUERY;
            }

            int lonLowerBound = NumericUtils.SortableBytesToInt(minPackedValue, LatLonPoint.BYTES);
            int lonUpperBound = NumericUtils.SortableBytesToInt(maxPackedValue, LatLonPoint.BYTES);
            if ((lonLowerBound > maxLon || lonUpperBound < minLon) && lonUpperBound < minLon2)
            {
                // longitude out of bounding box range
                return Relation.CELL_OUTSIDE_QUERY;
            }

            double latMin = DecodeLatitude(latLowerBound);
            double lonMin = DecodeLongitude(lonLowerBound);
            double latMax = DecodeLatitude(latUpperBound);
            double lonMax = DecodeLongitude(lonUpperBound);
            return GeoUtils.Relate(latMin, latMax, lonMin, lonMax, this.pclass.latitude, this.pclass.longitude, sortKey, axisLat);
        }

        /// <summary>
        /// Create a visitor that collects documents matching the range.
        /// </summary>
        private Lucene.Index.PointValues.IntersectVisitor GetIntersectVisitor(DocIdSetBuilder result)
        {
            return new AnonymousLuceneIndexPointValuesIntersectVisitor(this, result);
        }

        /// <summary>
        /// Create a visitor that clears documents that do NOT match the range.
        /// </summary>
        internal Lucene.Index.PointValues.IntersectVisitor GetInverseIntersectVisitor(FixedBitSet result, long[] cost)
        {
            return new AnonymousLuceneIndexPointValuesIntersectVisitor1(this, result, cost);
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly LatLonPointDistanceQuery pclass;
        private readonly int maxLat;
        private readonly // create bounding box(es) for the distance range
        // these are pre-encoded with LatLonPoint's encoding
        int minLat;
        private readonly int maxLon;
        private readonly int minLon;
        private readonly // second set of longitude ranges to check (for cross-dateline case)
        int minLon2;
        private readonly // compute exact sort key: avoid any asin() computations
        double sortKey;
        private readonly double axisLat;
        private readonly ScoreMode scoreMode;

        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, LatLonPointDistanceQuery pclass, int maxLat, // create bounding box(es) for the distance range
        // these are pre-encoded with LatLonPoint's encoding
        int minLat, int maxLon, int minLon, // second set of longitude ranges to check (for cross-dateline case)
        int minLon2, // compute exact sort key: avoid any asin() computations
        double sortKey, double axisLat, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.maxLat = maxLat;
            this.minLat = minLat;
            this.maxLon = maxLon;
            this.minLon = minLon;
            this.minLon2 = minLon2;
            this.sortKey = sortKey;
            this.axisLat = axisLat;
            this.scoreMode = scoreMode;
            distancePredicate = GeoEncodingUtils.CreateDistancePredicate(this.pclass.latitude, this.pclass.longitude, this.pclass.radiusMeters);
        }
    }

    public string GetField()
    {
        return field;
    }

    public double GetLatitude()
    {
        return latitude;
    }

    public double GetLongitude()
    {
        return longitude;
    }

    public double GetRadiusMeters()
    {
        return radiusMeters;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = ClassHash();
        result = prime * result + field.GetHashCode();
        long temp;
        temp = DoubleUtils.DoubleToInt64Bits(latitude);
        result = prime * result + (int)((temp ^ (temp >>> 32)));
        temp = DoubleUtils.DoubleToInt64Bits(longitude);
        result = prime * result + (int)((temp ^ (temp >>> 32)));
        temp = DoubleUtils.DoubleToInt64Bits(radiusMeters);
        result = prime * result + (int)((temp ^ (temp >>> 32)));
        return result;
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((LatLonPointDistanceQuery)(other));
    }

    private bool EqualsTo(LatLonPointDistanceQuery other)
    {
        return field.Equals(other.field) && DoubleUtils.DoubleToInt64Bits(latitude) == DoubleUtils.DoubleToInt64Bits(other.latitude) && DoubleUtils.DoubleToInt64Bits(longitude) == DoubleUtils.DoubleToInt64Bits(other.longitude) && DoubleUtils.DoubleToInt64Bits(radiusMeters) == DoubleUtils.DoubleToInt64Bits(other.radiusMeters);
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (!this.field.Equals(field))
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append(JavaText.Format(latitude));
        sb.Append(",");
        sb.Append(JavaText.Format(longitude));
        sb.Append(" +/- ");
        sb.Append(JavaText.Format(radiusMeters));
        sb.Append(" meters");
        return sb.ToString();
    }
}
