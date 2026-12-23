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
internal sealed class LongDistanceFeatureQuery : Query
{
    // MIN_SKIP_INTERVAL and MAX_SKIP_INTERVAL both should be powers of 2
    private static readonly int MIN_SKIP_INTERVAL = 32;
    private static readonly int MAX_SKIP_INTERVAL = 8192;
    private readonly string field;
    private readonly long origin;
    private readonly long pivotDistance;
    internal LongDistanceFeatureQuery(string field, long origin, long pivotDistance)
    {
        this.field = Objects.RequireNonNull(field);
        this.origin = origin;
        if (pivotDistance <= 0)
        {
            throw new ArgumentException("pivotDistance must be > 0, got " + pivotDistance);
        }

        this.pivotDistance = pivotDistance;
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo((LongDistanceFeatureQuery)(o));
    }

    private bool EqualsTo(LongDistanceFeatureQuery other)
    {
        return Objects.Equals(field, other.field) && origin == other.origin && pivotDistance == other.pivotDistance;
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + origin.GetHashCode();
        h = 31 * h + pivotDistance.GetHashCode();
        return h;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override string ToString(string field)
    {
        return GetType().GetSimpleName() + "(field=" + field + ",origin=" + origin + ",pivotDistance=" + pivotDistance + ")";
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

        public AnonymousScorerSupplier(LongDistanceFeatureQuery pclass, LeafReaderContext context, PointValues pointValues, NumericDocValues docValues, float boost)
        {
            this.pclass = pclass;
            this.context = context;
            this.pointValues = pointValues;
            this.docValues = docValues;
            this.boost = boost;
        }
        private readonly LongDistanceFeatureQuery pclass;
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

            long value = SelectValue(multiDocValues);
            long distance = Math.Max(value, this.pclass.origin) - Math.Min(value, this.pclass.origin);
            if (distance < 0)
            {
                // underflow, treat as MAX_VALUE
                distance = long.MaxValue;
            }

            float score = (float)((boost * (this.pclass.pivotDistance / (this.pclass.pivotDistance + (double)(distance)))));
            return Explanation.Match(score, "Distance score, computed as weight * pivotDistance / (pivotDistance + abs(value - origin)) from:", Explanation.Match(boost, "weight"), Explanation.Match(this.pclass.pivotDistance, "pivotDistance"), Explanation.Match(this.pclass.origin, "origin"), Explanation.Match(value, "current value"));
        }

        internal long SelectValue(SortedNumericDocValues multiDocValues)
        {
            int count = multiDocValues.DocValueCount();
            long next = multiDocValues.NextValue();
            if (count == 1 || next >= this.pclass.origin)
            {
                return next;
            }

            long previous = next;
            for (int i = 1; i < count; ++i)
            {
                next = multiDocValues.NextValue();
                if (next >= this.pclass.origin)
                {
                    // Unsigned comparison because of underflows
                    if (LongUtils.CompareUnsigned(this.pclass.origin - previous, next - this.pclass.origin) < 0)
                    {
                        return previous;
                    }
                    else
                    {
                        return next;
                    }
                }

                previous = next;
            }

            if (Asserts.Enabled && !(next < this.pclass.origin))
                throw new InvalidOperationException("next<origin");
            return next;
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
            return new AnonymousScorerSupplier(pclass, context, pointValues, docValues, boost);
        }

        private readonly Lucene.Search.Query query;
        private readonly LongDistanceFeatureQuery pclass;
        private readonly float boost;
        public AnonymousWeight(Lucene.Search.Query query, LongDistanceFeatureQuery pclass, float boost) : base(query)
        {
            this.pclass = pclass;
            this.boost = boost;
        }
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
        private long maxDistance = long.MaxValue;
        private int currentSkipInterval = MIN_SKIP_INTERVAL;
        // helps to be conservative about increasing the sampling interval
        private int tryUpdateFailCount = 0;
        internal DistanceScorer(LongDistanceFeatureQuery pclass,int maxDoc, long leadCost, float boost, PointValues pointValues, NumericDocValues docValues)
        {
            this.pclass = pclass;
            this.maxDoc = maxDoc;
            this.leadCost = leadCost;
            this.boost = boost;
            this.pointValues = pointValues;
            this.docValues = docValues;
            // initially use doc values in order to iterate all documents that have
            // a value for this field
            this.it = docValues;
        }

        public override int DocID()
        {
            return doc;
        }

        private float Score(long distance)
        {
            return (float)((boost * (this.pclass.pivotDistance / (this.pclass.pivotDistance + (double)(distance)))));
        }

        /// <summary>
        /// Inverting the score computation is very hard due to all potential rounding errors, so we
        /// binary search the maximum distance.
        /// </summary>
        private long ComputeMaxDistance(float minScore, long previousMaxDistance)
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
            long min = 0, max = previousMaxDistance;
            // invariant: score(min) >= minScore && score(max) < minScore
            while (max - min > 1)
            {
                long mid = (min + max) >>> 1;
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
            if (Asserts.Enabled && !(min == long.MaxValue || Score(min + 1) < minScore))
                throw new InvalidOperationException("min==long.MaxValue||Score(min+1)<minScore");
            return min;
        }

        public override float Score()
        {
            if (docValues.AdvanceExact(DocID()) == false)
            {
                return 0;
            }

            long v = docValues.LongValue();
            // note: distance is unsigned
            long distance = Math.Max(v, this.pclass.origin) - Math.Min(v, this.pclass.origin);
            if (distance < 0)
            {
                // underflow
                // treat distances that are greater than MAX_VALUE as MAX_VALUE
                distance = long.MaxValue;
            }

            return Score(distance);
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

            // Start sampling if we get called too much
            setMinCompetitiveScoreCounter++;
            if (setMinCompetitiveScoreCounter > 256 && (setMinCompetitiveScoreCounter & (currentSkipInterval - 1)) != currentSkipInterval - 1)
            {
                return;
            }

            long previousMaxDistance = maxDistance;
            maxDistance = ComputeMaxDistance(minScore, maxDistance);
            if (maxDistance == previousMaxDistance)
            {
                // nothing to update
                return;
            }

            long minValue = this.pclass.origin - maxDistance;
            if (minValue > this.pclass.origin)
            {
                // underflow
                minValue = long.MinValue;
            }

            long maxValue = this.pclass.origin + maxDistance;
            if (maxValue < this.pclass.origin)
            {
                // overflow
                maxValue = long.MaxValue;
            }

            long min = minValue;
            long max = maxValue;
            DocIdSetBuilder result = new DocIdSetBuilder(maxDoc);
            int doc = DocID();
            Lucene.Index.PointValues.IntersectVisitor visitor = new AnonymousLuceneIndexPointValuesIntersectVisitor(this, result, min, max);
            long currentQueryCost = Math.Min(leadCost, it.Cost());
            // TODO: what is the right factor compared to the current disi? Is 8 optimal?
            long threshold = currentQueryCost >>> 3;
            if (PointValues.IsEstimatedPointCountGreaterThanOrEqualTo(visitor, pointValues.GetPointTree(), threshold))
            {
                // the new range is not selective enough to be worth materializing
                UpdateSkipInterval(false);
                return;
            }

            pointValues.Intersect(visitor);
            it = result.Build().GetEnumerator();
            UpdateSkipInterval(true);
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

                long docValue = NumericUtils.SortableBytesToLong(packedValue, 0);
                if (docValue < min || docValue > max)
                {
                    // Doc's value is too low, in this dimension
                    return;
                }

                // Doc is in-bounds
                adder.Add(docID);
            }

            public override void Visit(DocIdSetIterator iterator)
            {
                int docID;
                while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                {
                    Visit(docID);
                }
            }

            public override void Visit(IntsRef @ref)
            {
                for (int i = 0; i < @ref.length; ++i)
                {
                    Visit(@ref.ints[@ref.offset + i]);
                }
            }

            public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
            {
                long minDocValue = NumericUtils.SortableBytesToLong(minPackedValue, 0);
                long maxDocValue = NumericUtils.SortableBytesToLong(maxPackedValue, 0);
                if (minDocValue > max || maxDocValue < min)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }

                if (minDocValue < min || maxDocValue > max)
                {
                    return Relation.CELL_CROSSES_QUERY;
                }

                return Relation.CELL_INSIDE_QUERY;
            }

            private readonly DistanceScorer pclass;
            private readonly DocIdSetBuilder result;
            private readonly long min;
            private readonly long max;
            public AnonymousLuceneIndexPointValuesIntersectVisitor(DistanceScorer pclass, DocIdSetBuilder result, long min, long max)
            {
                this.pclass = pclass;
                this.result = result;
                this.min = min;
                this.max = max;
            }
        }

        private void UpdateSkipInterval(bool success)
        {
            if (setMinCompetitiveScoreCounter > 256)
            {
                if (success)
                {
                    currentSkipInterval = Math.Max(currentSkipInterval / 2, MIN_SKIP_INTERVAL);
                    tryUpdateFailCount = 0;
                }
                else
                {
                    if (tryUpdateFailCount >= 3)
                    {
                        currentSkipInterval = Math.Min(currentSkipInterval * 2, MAX_SKIP_INTERVAL);
                        tryUpdateFailCount = 0;
                    }
                    else
                    {
                        tryUpdateFailCount++;
                    }
                }
            }
        }

        private readonly LongDistanceFeatureQuery pclass;
    }
}