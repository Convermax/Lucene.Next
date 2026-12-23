using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using Nito.Collections;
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

namespace Lucene.Search.Comparators;
public abstract class NumericComparator<T> : FieldComparator<T>
{
    // MIN_SKIP_INTERVAL and MAX_SKIP_INTERVAL both should be powers of 2
    private static readonly int MIN_SKIP_INTERVAL = 32;
    private static readonly int MAX_SKIP_INTERVAL = 8192;
    protected readonly T missingValue;
    private readonly long missingValueAsLong;
    protected readonly string field;
    protected readonly bool reverse;
    // how many bytes are used to encode this number
    private readonly int bytesCount;
    protected bool topValueSet;
    // singleSort is true, if sort is based on a single sort field.
    protected bool singleSort;
    protected internal bool hitsThresholdReached;
    protected internal bool queueFull;
    protected Pruning pruning;
    protected NumericComparator(string field, T missingValue, bool reverse, Pruning pruning, int bytesCount)
    {
        this.field = field;
        this.missingValue = missingValue;
        this.missingValueAsLong = MissingValueAsComparableLong();
        this.reverse = reverse;
        this.pruning = pruning;
        this.bytesCount = bytesCount;
    }

    public override void SetTopValue(T value)
    {
        topValueSet = true;
    }

    public override void SetSingleSort()
    {
        singleSort = true;
    }

    public override void DisableSkipping()
    {
        pruning = Pruning.NONE;
    }

    protected abstract long MissingValueAsComparableLong();
    /// <summary>
    /// Decode sortable bytes to long. It should be consistent with the codec that {@link PointValues}
    /// of this field is using.
    /// </summary>
    protected abstract long SortableBytesToLong(byte[] bytes);
    /// <summary>
    /// Leaf comparator for {@link NumericComparator} that provides skipping functionality
    /// </summary>
    public abstract class NumericLeafComparator : LeafFieldComparator
    {
        private bool leafTopSet;
        internal LeafReaderContext context;
        protected NumericDocValues docValues;
        private CompetitiveDISIBuilder competitiveDISIBuilder;
        public NumericLeafComparator(LeafReaderContext context, NumericComparator<T> pclass, bool delayedInit)
        {
            if (delayedInit)
            {
                this.workaroundInit = () => DelayedInit(context, pclass);
            } else
            {

                DelayedInit(context, pclass);
            }
        }

        private void DelayedInit(LeafReaderContext context, NumericComparator<T> pclass)
        {
            this.pclass = pclass;
            leafTopSet = this.pclass.topValueSet;
            this.context = context;
            this.docValues = GetNumericDocValues(context, this.pclass.field);
            this.competitiveDISIBuilder = BuildCompetitiveDISIBuilder();
        }

        public virtual void DisableSkipping()
        {
            // Drop the competitive iterator so this segment is scanned without skipping; the collector
            // has determined the search sort is a prefix of this segment's index sort and will terminate
            // early on its own.
            this.competitiveDISIBuilder = null;
        }

        protected virtual CompetitiveDISIBuilder BuildCompetitiveDISIBuilder()
        {
            if (this.pclass.pruning == Pruning.NONE)
            {
                return null;
            }

            LeafReader reader = context.Reader();
            PointValues pointValues = reader.GetPointValues(this.pclass.field);
            if (pointValues != null)
            {
                return new PointsCompetitiveDISIBuilder(pointValues, this, this.pclass);
            }

            DocValuesSkipper skipper = reader.GetDocValuesSkipper(this.pclass.field);
            if (skipper != null)
            {
                return new DVSkipperCompetitiveDISIBuilder(skipper, this, this.pclass);
            }

            return null;
        }

        /// <summary>
        /// Retrieves the NumericDocValues for the field in this segment
        /// 
        /// <p>If you override this method, you should probably always disable skipping as the comparator
        /// uses values from the points index to build its competitive iterators, and assumes that the
        /// values in doc values and points are the same.
        /// </summary>
        /// <param name = "context">– reader context</param>
        /// <param name = "field">- field name</param>
        /// <returns>numeric doc values for the field in this segment.</returns>
        /// <exception cref = "IOException">If there is a low-level I/O error</exception>
        public virtual NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return DocValues.GetNumeric(context.Reader(), field);
        }

        public virtual void SetBottom(int slot)
        {
            this.pclass.// if we are setting bottom, it means that we have collected enough hits
            queueFull = true;
            if (competitiveDISIBuilder != null)
            {
                competitiveDISIBuilder.UpdateCompetitiveIterator();
            }
        }

        public virtual void Copy(int slot, int doc)
        {
            if (competitiveDISIBuilder != null)
            {
                competitiveDISIBuilder.SetMaxDocVisited(doc);
            }
        }

        public virtual void SetScorer(Scorable scorer)
        {
            if (competitiveDISIBuilder != null)
            {
                competitiveDISIBuilder.SetScorer(scorer);
            }
        }

        public virtual void SetHitsThresholdReached()
        {
            this.pclass.hitsThresholdReached = true;
            if (competitiveDISIBuilder != null)
            {
                competitiveDISIBuilder.UpdateCompetitiveIterator();
            }
        }

        public virtual DocIdSetIterator CompetitiveIterator()
        {
            return competitiveDISIBuilder == null ? null : competitiveDISIBuilder.competitiveIterator;
        }

        public abstract long BottomAsComparableLong();
        public abstract long TopAsComparableLong();
        public abstract int CompareBottom(int doc);
        public abstract int CompareTop(int doc);
        private NumericComparator<T> pclass;
        protected Action workaroundInit;
    }

    /// <summary>
    /// Constructs a competitive iterator which can be updated during collection
    /// </summary>
    public abstract class CompetitiveDISIBuilder
    {
        /// <summary>
        /// maxDoc of the current segment
        /// </summary>
        protected readonly int maxDoc;
        /// <summary>
        /// The LeafComparator for the current segment
        /// </summary>
        protected readonly NumericLeafComparator leafComparator;
        /// <summary>
        /// According to {@link FieldComparator#setTopValue}, topValueSet is final in leafComparator
        /// </summary>
        internal readonly bool leafTopSet;
        internal readonly UpdateableDocIdSetIterator competitiveIterator = new UpdateableDocIdSetIterator();
        /// <summary>
        /// The current minimum value encoded as a long
        /// </summary>
        protected long minValueAsLong = long.MinValue;
        /// <summary>
        /// The current maximum value encoded as a long
        /// </summary>
        protected long maxValueAsLong = long.MaxValue;
        internal int maxDocVisited = -1;
        internal int updateCounter = 0;
        internal int currentSkipInterval = MIN_SKIP_INTERVAL;
        /// <summary>
        /// Are there documents in this segment with no value for the comparator to use
        /// </summary>
        protected abstract bool HasMissingDocs();
        /// <summary>
        /// Build a new DocIdSetIterator to use as a competitive iterator, if the new iterator will
        /// filter out enough documents. Implementations should pass their newly built iterators to
        /// {@link #updateCompetitiveIterator(DocIdSetIterator)}
        /// </summary>
        protected abstract void DoUpdateCompetitiveIterator();
        /// <summary>
        /// Use a new iterator as the competitive iterator for collection
        /// </summary>
        protected void UpdateCompetitiveIterator(DocIdSetIterator iterator)
        {
            this.competitiveIterator.Update(iterator);
        }

        /// <summary>
        /// Create a new CompetitiveDISIBuilder
        /// </summary>
        protected CompetitiveDISIBuilder(NumericLeafComparator leafComparator, NumericComparator<T> pclass)
        {
            this.pclass = pclass;
            leafTopSet = this.pclass.topValueSet;
            this.leafComparator = leafComparator;
            this.maxDoc = leafComparator.context.Reader().MaxDoc();
            this.competitiveIterator.Update(DocIdSetIterator.All(maxDoc));
            if (leafTopSet)
            {
                EncodeTop();
            }
        }

        internal virtual void SetScorer(Scorable scorer)
        {
        }

        internal void UpdateCompetitiveIterator()
        {
            if (this.pclass.hitsThresholdReached == false)
            {
                return;
            }

            if (leafTopSet == false && this.pclass.queueFull == false)
            {
                return;
            }

            // if some documents have missing points, check that missing values prohibits optimization
            if (HasMissingDocs() && IsMissingValueCompetitive())
            {
                return;
            }

            updateCounter++;
            // Start sampling if we get called too much
            if (updateCounter > 256 && (updateCounter & (currentSkipInterval - 1)) != currentSkipInterval - 1)
            {
                return;
            }

            if (this.pclass.queueFull)
            {
                EncodeBottom();
            }

            DoUpdateCompetitiveIterator();
        }

        internal void SetMaxDocVisited(int maxDocVisited)
        {
            this.maxDocVisited = maxDocVisited;
        }

        /// <summary>
        /// If {@link NumericComparator#pruning} equals {@link Pruning#GREATER_THAN_OR_EQUAL_TO}, we
        /// could better tune the {@link #maxValueAsLong}/{@link #minValueAsLong}. For instance, if the
        /// sort is ascending and bottom value is 5, we will use a range on [MIN_VALUE, 4].
        /// </summary>
        private void EncodeBottom()
        {
            if (this.pclass.reverse == false)
            {
                maxValueAsLong = leafComparator.BottomAsComparableLong();
                if (this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && maxValueAsLong != long.MinValue)
                {
                    maxValueAsLong--;
                }
            }
            else
            {
                minValueAsLong = leafComparator.BottomAsComparableLong();
                if (this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && minValueAsLong != long.MaxValue)
                {
                    minValueAsLong++;
                }
            }
        }

        /// <summary>
        /// If {@link NumericComparator#pruning} equals {@link Pruning#GREATER_THAN_OR_EQUAL_TO}, we
        /// could better tune the {@link #minValueAsLong}/{@link #minValueAsLong}. For instance, if the
        /// sort is ascending and top value is 3, we will use a range on [4, MAX_VALUE].
        /// </summary>
        private void EncodeTop()
        {
            if (this.pclass.reverse == false)
            {
                minValueAsLong = leafComparator.TopAsComparableLong();
                if (this.pclass.singleSort && this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && this.pclass.queueFull && minValueAsLong != long.MaxValue)
                {
                    minValueAsLong++;
                }
            }
            else
            {
                maxValueAsLong = leafComparator.TopAsComparableLong();
                if (this.pclass.singleSort && this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && this.pclass.queueFull && maxValueAsLong != long.MinValue)
                {
                    maxValueAsLong--;
                }
            }
        }

        internal virtual bool IsMissingValueCompetitive()
        {
            // if queue is full, compare with bottom first,
            // if competitive, then check if we can compare with topValue
            if (this.pclass.queueFull)
            {
                int result = this.pclass.missingValueAsLong.CompareTo(leafComparator.BottomAsComparableLong());
                // in reverse (desc) sort missingValue is competitive when it's greater or equal to bottom,
                // in asc sort missingValue is competitive when it's smaller or equal to bottom
                bool competitive = this.pclass.reverse ? (this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO ? result > 0 : result >= 0) : (this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO ? result < 0 : result <= 0);
                if (competitive == false)
                {
                    return false;
                }
            }

            if (leafTopSet)
            {
                int result = this.pclass.missingValueAsLong.CompareTo(leafComparator.TopAsComparableLong());
                // in reverse (desc) sort missingValue is competitive when it's smaller or equal to
                // topValue,
                // in asc sort missingValue is competitive when it's greater or equal to topValue
                return this.pclass.reverse ? (result <= 0) : (result >= 0);
            }

            // by default competitive
            return true;
        }

        private readonly NumericComparator<T> pclass;
    }

    private class PointsCompetitiveDISIBuilder : CompetitiveDISIBuilder
    {
        private readonly PointValues pointValues;
        // lazily constructed to avoid performance overhead when this is not used
        private PointValues.PointTree pointTree;
        private long iteratorCost = -1;
        // helps to be conservative about increasing the sampling interval
        private int tryUpdateFailCount = 0;
        internal PointsCompetitiveDISIBuilder(PointValues pointValues, NumericLeafComparator comparator, NumericComparator<T> pclass) : base(comparator, pclass)
        {
            this.pclass = pclass;
            LeafReaderContext context = comparator.context;
            FieldInfo info = context.Reader().GetFieldInfos().FieldInfo(this.pclass.field);
            if (info == null || info.GetPointDimensionCount() == 0)
            {
                throw new InvalidOperationException("Field " + this.pclass.field + " doesn't index points according to FieldInfos yet returns non-null PointValues");
            }
            else if (info.GetPointDimensionCount() > 1)
            {
                throw new ArgumentException("Field " + this.pclass.field + " is indexed with multiple dimensions, sorting is not supported");
            }
            else if (info.GetPointNumBytes() != this.pclass.bytesCount)
            {
                throw new ArgumentException("Field " + this.pclass.field + " is indexed with " + info.GetPointNumBytes() + " bytes per dimension, but " + this + " expected " + this.pclass.bytesCount);
            }

            this.pointValues = pointValues;
        }

        internal override void SetScorer(Scorable scorer)
        {
            if (iteratorCost == -1)
            {
                if (scorer is Scorer s)
                {
                    // starting iterator cost is the scorer's cost
                    iteratorCost = s.GetEnumerator().Cost();
                }
                else
                {
                    iteratorCost = maxDoc;
                }

                // update an iterator when we have a new segment
                UpdateCompetitiveIterator();
            }
        }

        protected override bool HasMissingDocs()
        {
            return pointValues.GetDocCount() != maxDoc;
        }

        protected override void DoUpdateCompetitiveIterator()
        {
            DocIdSetBuilder result = new DocIdSetBuilder(maxDoc);
            PointValues.IntersectVisitor visitor = new AnonymousLuceneIndexPointValuesIntersectVisitor(this, result);
            long threshold = iteratorCost >>> 3;
            if (PointValues.IsEstimatedPointCountGreaterThanOrEqualTo(visitor, GetPointTree(), threshold))
            {
                // the new range is not selective enough to be worth materializing, it doesn't reduce number
                // of docs at least 8x
                UpdateSkipInterval(false);
                if (pointValues.GetDocCount() < iteratorCost)
                {
                    // Use the set of doc with values to help drive iteration
                    UpdateCompetitiveIterator(leafComparator.GetNumericDocValues(leafComparator.context, this.pclass.field));
                    iteratorCost = pointValues.GetDocCount();
                }

                return;
            }

            pointValues.Intersect(visitor);
            DocIdSetIterator newIterator = result.Build().GetEnumerator();
            UpdateCompetitiveIterator(newIterator);
            iteratorCost = newIterator.Cost();
            UpdateSkipInterval(true);
        }

        private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : PointValues.IntersectVisitor
        {
            internal DocIdSetBuilder.BulkAdder adder;
            public override void Grow(int count)
            {
                adder = result.Grow(count);
            }

            public override void Visit(int docID)
            {
                if (docID <= this.pclass.maxDocVisited)
                {
                    // Already visited or skipped
                    return;
                }

                adder.Add(docID);
            }

            public override void Visit(int docID, byte[] packedValue)
            {
                if (docID <= this.pclass.maxDocVisited)
                {
                    // already visited or skipped
                    return;
                }

                long l = this.pclass.pclass.SortableBytesToLong(packedValue);
                if (l >= this.pclass.minValueAsLong && l <= this.pclass.maxValueAsLong)
                {
                    // doc is competitive
                    adder.Add(docID);
                }
            }

            public override void Visit(DocIdSetIterator iterator)
            {
                if (iterator.Advance(this.pclass.maxDocVisited + 1) != DocIdSetIterator.NO_MORE_DOCS)
                {
                    adder.Add(iterator.DocID());
                    adder.Add(iterator);
                }
            }

            public override void Visit(IntsRef @ref)
            {
                adder.Add(@ref, this.pclass.maxDocVisited + 1);
            }

            public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
            {
                long min = this.pclass.pclass.SortableBytesToLong(minPackedValue);
                long max = this.pclass.pclass.SortableBytesToLong(maxPackedValue);
                if (min > this.pclass.maxValueAsLong || max < this.pclass.minValueAsLong)
                {
                    // 1. cmp ==0 and pruning==Pruning.GREATER_THAN_OR_EQUAL_TO : if the sort is
                    // ascending then maxValueAsLong is bottom's next less value, so it is competitive
                    // 2. cmp ==0 and pruning==Pruning.GREATER_THAN: maxValueAsLong equals to
                    // bottom, but there are multiple comparators, so it could be competitive
                    return PointValues.Relation.CELL_OUTSIDE_QUERY;
                }

                if (min < this.pclass.minValueAsLong || max > this.pclass.maxValueAsLong)
                {
                    return PointValues.Relation.CELL_CROSSES_QUERY;
                }

                return PointValues.Relation.CELL_INSIDE_QUERY;
            }

            private readonly PointsCompetitiveDISIBuilder pclass;
            private readonly DocIdSetBuilder result;

            public AnonymousLuceneIndexPointValuesIntersectVisitor(PointsCompetitiveDISIBuilder pclass, DocIdSetBuilder result)
            {
                this.result = result;
                this.pclass = pclass;
            }
        }

        private PointValues.PointTree GetPointTree()
        {
            if (pointTree == null)
            {
                pointTree = pointValues.GetPointTree();
            }

            return pointTree;
        }

        private void UpdateSkipInterval(bool success)
        {
            if (updateCounter > 256)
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

        private readonly NumericComparator<T> pclass;
    }

    private class DVSkipperCompetitiveDISIBuilder : CompetitiveDISIBuilder
    {
        private readonly DocValuesSkipper skipper;
        internal DVSkipperCompetitiveDISIBuilder(DocValuesSkipper skipper, NumericLeafComparator leafComparator, NumericComparator<T> pclass) : base(leafComparator, pclass)
        {
            this.skipper = skipper;
        }

        internal override void SetScorer(Scorable scorer)
        {
            UpdateCompetitiveIterator();
        }

        protected override bool HasMissingDocs()
        {
            return skipper.DocCount() != maxDoc;
        }

        protected override void DoUpdateCompetitiveIterator()
        {
            UpdateCompetitiveIterator(new SkipBlockRangeIterator(skipper, minValueAsLong, maxValueAsLong));
        }
    }
}