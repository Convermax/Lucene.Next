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
internal sealed class LatLonPointDistanceFeatureQuery : Query
{
    private readonly string field;
    private readonly double originLat;
    private readonly double originLon;
    private readonly double pivotDistance;
    internal LatLonPointDistanceFeatureQuery(string field, double originLat, double originLon, double pivotDistance)
    {
        this.field = Objects.RequireNonNull(field);
        GeoUtils.CheckLatitude(originLat);
        GeoUtils.CheckLongitude(originLon);
        this.originLon = originLon;
        this.originLat = originLat;
        if (pivotDistance <= 0)
        {
            throw new ArgumentException("pivotDistance must be > 0, got " + pivotDistance);
        }

        this.pivotDistance = pivotDistance;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo((LatLonPointDistanceFeatureQuery)(o));
    }

    private bool EqualsTo(LatLonPointDistanceFeatureQuery other)
    {
        return Objects.Equals(field, other.field) && originLon == other.originLon && originLat == other.originLat && pivotDistance == other.pivotDistance;
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + originLat.GetHashCode();
        h = 31 * h + originLon.GetHashCode();
        h = 31 * h + pivotDistance.GetHashCode();
        return h;
    }

    public override string ToString(string field)
    {
        return GetType().GetSimpleName() + "(field=" + field + ",originLat=" + JavaText.Format(originLat) + ",originLon=" + JavaText.Format(originLon) + ",pivotDistance=" + JavaText.Format(pivotDistance) + ")";
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousWeight(this, this, boost);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        internal long value;
        public override long LongValue()
        {
            return value;
        }

        public override bool AdvanceExact(int target)
        {
            if (multiDocValues.AdvanceExact(target))
            {
                value = this.pclass.SelectValue(multiDocValues);
                return true;
            }
            else
            {
                return false;
            }
        }

        public override int DocID()
        {
            return multiDocValues.DocID();
        }

        public override int NextDoc()
        {
            return multiDocValues.NextDoc();
        }

        public override int Advance(int target)
        {
            return multiDocValues.Advance(target);
        }

        public override long Cost()
        {
            return multiDocValues.Cost();
        }

        private readonly AnonymousWeight pclass;
        private readonly SortedNumericDocValues multiDocValues;
        public AnonymousNumericDocValues(AnonymousWeight pclass, SortedNumericDocValues multiDocValues)
        {
            this.pclass = pclass;
            this.multiDocValues = multiDocValues;
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {

        public override Scorer Get(long leadCost)
        {
            return new DistanceScorer(pclass, context.Reader().MaxDoc(), leadCost, boost, pointValues, docValues);
        }

        public override long Cost()
        {
            return docValues.Cost();
        }

        private readonly LeafReaderContext context;
        private readonly PointValues pointValues;
        private readonly NumericDocValues docValues;
        private readonly float boost;
        private LatLonPointDistanceFeatureQuery pclass;

        public AnonymousScorerSupplier(LatLonPointDistanceFeatureQuery pclass, LeafReaderContext context, PointValues pointValues, NumericDocValues docValues, float boost)
        {
            this.context = context;
            this.pointValues = pointValues;
            this.docValues = docValues;
            this.boost = boost;
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousWeight : Weight
    {
        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            SortedNumericDocValues multiDocValues = DocValues.GetSortedNumeric(context.Reader(), this.pclass.field);
            if (multiDocValues.AdvanceExact(doc) == false)
            {
                return Explanation.NoMatch("Document " + doc + " doesn't have a value for field " + this.pclass.field);
            }

            long encoded = SelectValue(multiDocValues);
            int latitudeBits = (int)((encoded >> 32));
            int longitudeBits = (int)((encoded & 0xFFFFFFFF));
            double lat = GeoEncodingUtils.DecodeLatitude(latitudeBits);
            double lon = GeoEncodingUtils.DecodeLongitude(longitudeBits);
            double distance = SloppyMath.HaversinMeters(this.pclass.originLat, this.pclass.originLon, lat, lon);
            float score = (float)((boost * (this.pclass.pivotDistance / (this.pclass.pivotDistance + distance))));
            return Explanation.Match(score, "Distance score, computed as weight * pivotDistance / (pivotDistance + abs(distance)) from:", Explanation.Match(boost, "weight"), Explanation.Match(this.pclass.pivotDistance, "pivotDistance"), Explanation.Match(this.pclass.originLat, "originLat"), Explanation.Match(this.pclass.originLon, "originLon"), Explanation.Match(lat, "current lat"), Explanation.Match(lon, "current lon"), Explanation.Match(distance, "distance"));
        }

        internal long SelectValue(SortedNumericDocValues multiDocValues)
        {
            int count = multiDocValues.DocValueCount();
            long value = multiDocValues.NextValue();
            if (count == 1)
            {
                return value;
            }

            // compute exact sort key: avoid any asin() computations
            double distance = this.pclass.GetDistanceKeyFromEncoded(value);
            for (int i = 1; i < count; ++i)
            {
                long nextValue = multiDocValues.NextValue();
                double nextDistance = this.pclass.GetDistanceKeyFromEncoded(nextValue);
                if (nextDistance < distance)
                {
                    distance = nextDistance;
                    value = nextValue;
                }
            }

            return value;
        }

        private NumericDocValues SelectValues(SortedNumericDocValues multiDocValues)
        {
            NumericDocValues singleton = DocValues.UnwrapSingleton(multiDocValues);
            if (singleton != null)
            {
                return singleton;
            }

            return new AnonymousNumericDocValues(this,multiDocValues);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            PointValues pointValues = context.Reader().GetPointValues(this.pclass.field);
            if (pointValues == null)
            {
                // No data on this segment
                return null;
            }

            SortedNumericDocValues multiDocValues = DocValues.GetSortedNumeric(context.Reader(), this.pclass.field);
            NumericDocValues docValues = SelectValues(multiDocValues);
            return new AnonymousScorerSupplier(this.pclass, context, pointValues, docValues, boost);
        }

        private readonly Lucene.Search.Query query;
        private readonly LatLonPointDistanceFeatureQuery pclass;
        private readonly float boost;
        public AnonymousWeight(Lucene.Search.Query query, LatLonPointDistanceFeatureQuery pclass, float boost) : base(query)
        {
            this.pclass = pclass;
            this.boost = boost;
        }
    }

    private double GetDistanceFromEncoded(long encoded)
    {
        return SloppyMath.HaversinMeters(GetDistanceKeyFromEncoded(encoded));
    }

    private double GetDistanceKeyFromEncoded(long encoded)
    {
        int latitudeBits = (int)((encoded >> 32));
        int longitudeBits = (int)((encoded & 0xFFFFFFFF));
        double lat = GeoEncodingUtils.DecodeLatitude(latitudeBits);
        double lon = GeoEncodingUtils.DecodeLongitude(longitudeBits);
        return SloppyMath.HaversinSortKey(originLat, originLon, lat, lon);
    }

    private class DistanceScorer : Scorer
    {
        private readonly int maxDoc;
        private DocIdSetIterator it;
        private int doc = -1;
        private readonly long leadCost;
        private readonly float boost;
        private readonly PointValues pointValues;
        private readonly NumericDocValues docValues;
        private double maxDistance = GeoUtils.EARTH_MEAN_RADIUS_METERS * Math.PI;
        private LatLonPointDistanceFeatureQuery pclass;
        internal DistanceScorer(LatLonPointDistanceFeatureQuery pclass, int maxDoc, long leadCost, float boost, PointValues pointValues, NumericDocValues docValues)
        {
            this.maxDoc = maxDoc;
            this.leadCost = leadCost;
            this.boost = boost;
            this.pointValues = pointValues;
            this.docValues = docValues;
            // initially use doc values in order to iterate all documents that have
            // a value for this field
            this.it = docValues;
            this.pclass = pclass;
        }

        public override int DocID()
        {
            return doc;
        }

        private float Score(double distance)
        {
            return (float)((boost * (this.pclass.pivotDistance / (this.pclass.pivotDistance + distance))));
        }

        /// <summary>
        /// Inverting the score computation is very hard due to all potential rounding errors, so we
        /// binary search the maximum distance. The limit is set to 1 meter.
        /// </summary>
        private double ComputeMaxDistance(float minScore, double previousMaxDistance)
        {
            if (Asserts.Enabled && !(Score(0) >= minScore))
                throw new InvalidOperationException("Score(0)>=minScore");
            if (Score(previousMaxDistance) >= minScore)
            {
                // minScore did not decrease enough to require an update to the max distance
                return previousMaxDistance;
            }

            if (Asserts.Enabled && !(Score(previousMaxDistance) < minScore))
                throw new InvalidOperationException("Score(previousMaxDistance)<minScore");
            double min = 0, max = previousMaxDistance;
            // invariant: score(min) >= minScore && score(max) < minScore
            while (max - min > 1)
            {
                double mid = (min + max) / 2;
                float score = Score(mid);
                if (score >= minScore)
                {
                    min = mid;
                }
                else
                {
                    max = mid;
                }
            }

            if (Asserts.Enabled && !(Score(min) >= minScore))
                throw new InvalidOperationException("Score(min)>=minScore");
            if (Asserts.Enabled && !(min == double.MaxValue || Score(min + 1) < minScore))
                throw new InvalidOperationException("min==double.MaxValue||Score(min+1)<minScore");
            return min;
        }

        public override float Score()
        {
            if (docValues.AdvanceExact(DocID()) == false)
            {
                return 0;
            }

            return Score(this.pclass.GetDistanceFromEncoded(docValues.LongValue()));
        }

        public override DocIdSetIterator GetEnumerator()
        {
            // add indirection so that if 'it' is updated then it will
            // be taken into account
            return new AnonymousDocIdSetIterator(this);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            public override int NextDoc()
            {
                return this.pclass.doc = this.pclass.it.NextDoc();
            }

            public override int DocID()
            {
                return this.pclass.doc;
            }

            public override long Cost()
            {
                return this.pclass.it.Cost();
            }

            public override int Advance(int target)
            {
                return this.pclass.doc = this.pclass.it.Advance(target);
            }

            private readonly DistanceScorer pclass;
            public AnonymousDocIdSetIterator(DistanceScorer pclass)
            {
                this.pclass = pclass;
            }
        }

        public override float GetMaxScore(int upTo)
        {
            return boost;
        }

        private int setMinCompetitiveScoreCounter = 0;
        public override void SetMinCompetitiveScore(float minScore)
        {
            if (minScore > boost)
            {
                it = DocIdSetIterator.Empty();
                return;
            }

            setMinCompetitiveScoreCounter++;
            // We sample the calls to this method as it is expensive to recalculate the iterator.
            if (setMinCompetitiveScoreCounter > 256 && (setMinCompetitiveScoreCounter & 0x1f) != 0x1f)
            {
                return;
            }

            double previousMaxDistance = maxDistance;
            maxDistance = ComputeMaxDistance(minScore, maxDistance);
            if (maxDistance == previousMaxDistance)
            {
                // nothing to update
                return;
            }

            // Ideally we would be doing a distance query but that is too expensive so we approximate
            // with a box query which performs better.
            Rectangle box = Rectangle.FromPointDistance(this.pclass.originLat, this.pclass.originLon, maxDistance);
            int minLat = GeoEncodingUtils.EncodeLatitude(box.minLat);
            int maxLat = GeoEncodingUtils.EncodeLatitude(box.maxLat);
            int minLon = GeoEncodingUtils.EncodeLongitude(box.minLon);
            int maxLon = GeoEncodingUtils.EncodeLongitude(box.maxLon);
            bool crossDateLine = box.CrossesDateline();
            DocIdSetBuilder result = new DocIdSetBuilder(maxDoc);
            int doc = DocID();
            Lucene.Index.PointValues.IntersectVisitor visitor = new AnonymousLuceneIndexPointValuesIntersectVisitor(this, result, maxLat, minLat, crossDateLine, minLon, maxLon);
            long currentQueryCost = Math.Min(leadCost, it.Cost());
            // TODO: what is the right factor compared to the current disi? Is 8 optimal?
            long threshold = currentQueryCost >>> 3;
            if (PointValues.IsEstimatedPointCountGreaterThanOrEqualTo(visitor, pointValues.GetPointTree(), threshold))
            {
                // the new range is not selective enough to be worth materializing
                return;
            }

            pointValues.Intersect(visitor);
            it = result.Build().GetEnumerator();
        }

        private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
        {
            internal DocIdSetBuilder.BulkAdder adder;
            public override void Grow(int count)
            {
                adder = result.Grow(count);
            }

            public override void Visit(int docID)
            {
                if (docID <= this.pclass.doc)
                {
                    // Already visited or skipped
                    return;
                }

                adder.Add(docID);
            }

            public override void Visit(int docID, byte[] packedValue)
            {
                if (docID <= this.pclass.doc)
                {
                    // Already visited or skipped
                    return;
                }

                int lat = NumericUtils.SortableBytesToInt(packedValue, 0);
                if (lat > maxLat || lat < minLat)
                {
                    // Latitude out of range
                    return;
                }

                int lon = NumericUtils.SortableBytesToInt(packedValue, LatLonPoint.BYTES);
                if (crossDateLine)
                {
                    if (lon < minLon && lon > maxLon)
                    {
                        // Longitude out of range
                        return;
                    }
                }
                else
                {
                    if (lon > maxLon || lon < minLon)
                    {
                        // Longitude out of range
                        return;
                    }
                }

                adder.Add(docID);
            }

            public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
            {
                int latLowerBound = NumericUtils.SortableBytesToInt(minPackedValue, 0);
                int latUpperBound = NumericUtils.SortableBytesToInt(maxPackedValue, 0);
                if (latLowerBound > maxLat || latUpperBound < minLat)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }

                bool crosses = latLowerBound < minLat || latUpperBound > maxLat;
                int lonLowerBound = NumericUtils.SortableBytesToInt(minPackedValue, LatLonPoint.BYTES);
                int lonUpperBound = NumericUtils.SortableBytesToInt(maxPackedValue, LatLonPoint.BYTES);
                if (crossDateLine)
                {
                    if (lonLowerBound > maxLon && lonUpperBound < minLon)
                    {
                        return Relation.CELL_OUTSIDE_QUERY;
                    }

                    crosses |= lonLowerBound < maxLon || lonUpperBound > minLon;
                }
                else
                {
                    if (lonLowerBound > maxLon || lonUpperBound < minLon)
                    {
                        return Relation.CELL_OUTSIDE_QUERY;
                    }

                    crosses |= lonLowerBound < minLon || lonUpperBound > maxLon;
                }

                if (crosses)
                {
                    return Relation.CELL_CROSSES_QUERY;
                }
                else
                {
                    return Relation.CELL_INSIDE_QUERY;
                }
            }

            private readonly DistanceScorer pclass;
            private readonly DocIdSetBuilder result;
            private readonly int maxLat;
            private readonly int minLat;
            private readonly bool crossDateLine;
            private readonly int minLon;
            private readonly int maxLon;
            public AnonymousLuceneIndexPointValuesIntersectVisitor(DistanceScorer pclass, DocIdSetBuilder result, int maxLat, int minLat, bool crossDateLine, int minLon, int maxLon)
            {
                this.pclass = pclass;
                this.result = result;
                this.maxLat = maxLat;
                this.minLat = minLat;
                this.crossDateLine = crossDateLine;
                this.minLon = minLon;
                this.maxLon = maxLon;
            }
        }
    }
}