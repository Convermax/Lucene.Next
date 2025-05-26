using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Search.Comparators;
public abstract class NumericComparator<T> : FieldComparator<T>
{
    protected readonly T missingValue;
    private readonly long missingValueAsLong;
    protected readonly string field;
    protected readonly bool reverse;
    // how many bytes are used to encode this number
    private readonly int bytesCount;
    protected bool topValueSet;
    // singleSort is true, if sort is based on a single sort field.
    protected bool singleSort;
    protected bool hitsThresholdReached;
    protected bool queueFull;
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
        private static readonly long MAX_DISJUNCTION_CLAUSE = 128;
        private readonly LeafReaderContext context;
        protected readonly NumericDocValues docValues;
        private readonly PointValues pointValues;
        // if skipping functionality should be enabled on this segment
        private readonly bool enableSkipping;
        private readonly int maxDoc;
        /// <summary>
        /// According to {@link FieldComparator#setTopValue}, topValueSet is final in leafComparator
        /// </summary>
        private readonly bool leafTopSet = this.pclass.topValueSet;
        private long minValueAsLong = long.MinValue;
        private long maxValueAsLong = long.MaxValue;
        private long thresholdAsLong;
        private DocIdSetIterator competitiveIterator;
        private long leadCost = -1;
        private int maxDocVisited = -1;
        public NumericLeafComparator(LeafReaderContext context)
        {
            this.context = context;
            this.docValues = GetNumericDocValues(context, this.pclass.field);
            this.pointValues = this.pclass.pruning != Pruning.NONE ? context.Reader().GetPointValues(this.pclass.field) : null;
            if (pointValues != null)
            {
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

                // skipping is enabled when points are available
                this.enableSkipping = true;
                this.maxDoc = context.Reader().MaxDoc();
                this.competitiveIterator = DocIdSetIterator.All(maxDoc);
                if (leafTopSet)
                {
                    EncodeTop();
                }
            }
            else
            {
                this.enableSkipping = false;
                this.maxDoc = 0;
            }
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
        protected virtual NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
        {
            return DocValues.GetNumeric(context.Reader(), field);
        }

        public virtual void SetBottom(int slot)
        {
            this.pclass.// if we are setting bottom, it means that we have collected enough hits
            queueFull = true;
            // update an iterator if we set a new bottom
            UpdateCompetitiveIterator();
        }

        public virtual void Copy(int slot, int doc)
        {
            maxDocVisited = doc;
        }

        public virtual void SetScorer(Scorable scorer)
        {
            if (leadCost == -1)
            {
                if (scorer is Scorer)
                {
                    leadCost = ((Scorer)(scorer)).GetEnumerator().Cost(); // starting iterator cost is the scorer's cost
                }
                else
                {
                    leadCost = maxDoc;
                }

                // update an iterator when we have a new segment
                UpdateCompetitiveIterator();
            }
        }

        public virtual void SetHitsThresholdReached()
        {
            this.pclass.hitsThresholdReached = true;
            UpdateCompetitiveIterator();
        }

        // update its iterator to include possibly only docs that are "stronger" than the current bottom
        // entry
        private void UpdateCompetitiveIterator()
        {
            if (enableSkipping == false || this.pclass.hitsThresholdReached == false || (leafTopSet == false && this.pclass.queueFull == false))
                return;
            // if some documents have missing points, check that missing values prohibits optimization
            bool dense = pointValues.GetDocCount() == maxDoc;
            if (dense == false && IsMissingValueCompetitive())
            {
                // we can't filter out documents, as documents with missing values are competitive
                return;
            }

            if (competitiveIterator is CompetitiveIterator iter)
            {
                if (this.pclass.queueFull)
                {
                    EncodeBottom();
                }

                // CompetitiveIterator already built, try to reduce clause.
                TryReduceDisjunctionClause(iter);
                return;
            }

            if (thresholdAsLong == null)
            {
                if (dense == false)
                {
                    competitiveIterator = GetNumericDocValues(context, this.pclass.field);
                    leadCost = Math.Min(leadCost, competitiveIterator.Cost());
                }

                long threshold = Math.Min(leadCost >> 3, maxDoc >> 5);
                thresholdAsLong = IntersectThresholdValue(threshold);
            }

            if ((this.pclass.reverse == false && BottomAsComparableLong() <= thresholdAsLong) || (this.pclass.reverse && BottomAsComparableLong() >= thresholdAsLong))
            {
                if (this.pclass.queueFull)
                {
                    EncodeBottom();
                }

                DisjunctionBuildVisitor visitor = new DisjunctionBuildVisitor();
                competitiveIterator = visitor.GenerateCompetitiveIterator();
            }
        }

        private void TryReduceDisjunctionClause(CompetitiveIterator iter)
        {
            int originalSize = iter.disis.Count;
            while (iter.disis.IsEmpty() == false && (iter.disis.GetFirst().mostCompetitiveValue > maxValueAsLong || iter.disis.GetFirst().mostCompetitiveValue < minValueAsLong))
            {
                iter.disis.RemoveFirst();
            }

            if (originalSize != iter.disis.Count)
            {
                iter.disjunction.Clear();
                iter.disjunction.AddAll(iter.disis);
            }
        }

        /// <summary>
        /// Find out the value that threshold docs away from topValue/infinite.
        /// </summary>
        private long IntersectThresholdValue(long threshold)
        {
            long thresholdValuePos;
            if (leafTopSet)
            {
                long topValue = TopAsComparableLong();
                PointValues.IntersectVisitor visitor = new RangeVisitor(long.MinValue, topValue, -1);
                long topValuePos = pointValues.EstimatePointCount(visitor);
                thresholdValuePos = this.pclass.reverse == false ? topValuePos + threshold : topValuePos - threshold;
            }
            else
            {
                thresholdValuePos = this.pclass.reverse == false ? threshold : pointValues.Count() - threshold;
            }

            if (thresholdValuePos <= 0)
            {
                return this.pclass.SortableBytesToLong(pointValues.GetMinPackedValue());
            }
            else if (thresholdValuePos >= pointValues.Count())
            {
                return this.pclass.SortableBytesToLong(pointValues.GetMaxPackedValue());
            }
            else
            {
                return IntersectValueByPos(pointValues.GetPointTree(), thresholdValuePos);
            }
        }

        /// <summary>
        /// Get the point value by a left-to-right position.
        /// </summary>
        private long IntersectValueByPos(PointValues.PointTree pointTree, long pos)
        {
            if (!(pos > 0))
                Debug.Fail(pos);
            while (pointTree.Count() < pos)
            {
                pos -= pointTree.Count();
                pointTree.MoveToSibling();
            }

            if (pointTree.Count() == pos)
            {
                return this.pclass.SortableBytesToLong(pointTree.GetMaxPackedValue());
            }
            else if (pos == 0)
            {
                return this.pclass.SortableBytesToLong(pointTree.GetMinPackedValue());
            }
            else if (pointTree.MoveToChild())
            {
                return IntersectValueByPos(pointTree, pos);
            }
            else
            {
                return this.pclass.reverse == false ? this.pclass.SortableBytesToLong(pointTree.GetMaxPackedValue()) : this.pclass.SortableBytesToLong(pointTree.GetMinPackedValue());
            }
        }

        /// <summary>
        /// If {@link NumericComparator#pruning} equals {@link Pruning#GREATER_THAN_OR_EQUAL_TO}, we
        /// could better tune the {@link NumericLeafComparator#maxValueAsLong}/{@link
        /// NumericLeafComparator#minValueAsLong}. For instance, if the sort is ascending and bottom
        /// value is 5, we will use a range on [MIN_VALUE, 4].
        /// </summary>
        private void EncodeBottom()
        {
            if (this.pclass.reverse == false)
            {
                maxValueAsLong = BottomAsComparableLong();
                if (this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && maxValueAsLong != long.MinValue)
                {
                    maxValueAsLong--;
                }
            }
            else
            {
                minValueAsLong = BottomAsComparableLong();
                if (this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && minValueAsLong != long.MaxValue)
                {
                    minValueAsLong++;
                }
            }
        }

        /// <summary>
        /// If {@link NumericComparator#pruning} equals {@link Pruning#GREATER_THAN_OR_EQUAL_TO}, we
        /// could better tune the {@link NumericLeafComparator#minValueAsLong}/{@link
        /// NumericLeafComparator#minValueAsLong}. For instance, if the sort is ascending and top value
        /// is 3, we will use a range on [4, MAX_VALUE].
        /// </summary>
        private void EncodeTop()
        {
            if (this.pclass.reverse == false)
            {
                minValueAsLong = TopAsComparableLong();
                if (this.pclass.singleSort && this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && this.pclass.queueFull && minValueAsLong != long.MaxValue)
                {
                    minValueAsLong++;
                }
            }
            else
            {
                maxValueAsLong = TopAsComparableLong();
                if (this.pclass.singleSort && this.pclass.pruning == Pruning.GREATER_THAN_OR_EQUAL_TO && this.pclass.queueFull && maxValueAsLong != long.MinValue)
                {
                    maxValueAsLong--;
                }
            }
        }

        private bool IsMissingValueCompetitive()
        {
            // if queue is full, compare with bottom first,
            // if competitive, then check if we can compare with topValue
            if (this.pclass.queueFull)
            {
                int result = Long.Compare(this.pclass.missingValueAsLong, BottomAsComparableLong());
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
                int result = Long.Compare(this.pclass.missingValueAsLong, TopAsComparableLong());
                // in reverse (desc) sort missingValue is competitive when it's smaller or equal to
                // topValue,
                // in asc sort missingValue is competitive when it's greater or equal to topValue
                return this.pclass.reverse ? (result <= 0) : (result >= 0);
            }

            // by default competitive
            return true;
        }

        public virtual DocIdSetIterator CompetitiveIterator()
        {
            if (enableSkipping == false)
                return null;
            return new AnonymousDocIdSetIterator(this);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            private int docID = this.pclass.competitiveIterator.DocID();
            public override int NextDoc()
            {
                return Advance(docID + 1);
            }

            public override int DocID()
            {
                return docID;
            }

            public override long Cost()
            {
                return this.pclass.competitiveIterator.Cost();
            }

            public override int Advance(int target)
            {
                return docID = this.pclass.competitiveIterator.Advance(target);
            }

            private readonly NumericLeafComparator pclass;
            public AnonymousDocIdSetIterator(NumericLeafComparator pclass)
            {
                this.pclass = pclass;
            }
        }

        protected abstract long BottomAsComparableLong();
        protected abstract long TopAsComparableLong();
        internal class DisjunctionBuildVisitor : RangeVisitor
        {
            internal readonly Deque<DisiAndMostCompetitiveValue> disis = new ArrayDeque();
            // most competitive entry stored last.
            internal readonly Action<DisiAndMostCompetitiveValue> adder = this.pclass.pclass.reverse == false ? disis.AddFirst() : disis.AddLast();
            internal readonly int minBlockLength = MinBlockLength();
            internal readonly LSBRadixSorter sorter = new LSBRadixSorter();
            internal int[] docs = IntsRef.EMPTY_INTS;
            internal int index = 0;
            internal int blockMaxDoc = -1;
            internal bool docsInOrder = true;
            internal long blockMinValue = long.MaxValue;
            internal long blockMaxValue = long.MinValue;
            private DisjunctionBuildVisitor() : base(this.pclass.minValueAsLong, this.pclass.maxValueAsLong, this.pclass.maxDocVisited)
            {
            }

            public virtual void Grow(int count)
            {
                docs = ArrayUtil.Grow(docs, index + count + 1);
            }

            protected override void ConsumeDoc(int doc)
            {
                docs[index++] = doc;
                if (doc >= blockMaxDoc)
                {
                    blockMaxDoc = doc;
                }
                else
                {
                    docsInOrder = false;
                }
            }

            internal virtual void IntersectLeaves(PointValues.PointTree pointTree)
            {
                PointValues.Relation r = Compare(pointTree.GetMinPackedValue(), pointTree.GetMaxPackedValue());
                switch (r)
                {
                    case CELL_INSIDE_QUERY:
                    case CELL_CROSSES_QUERY:
                    {
                        if (pointTree.MoveToChild())
                        {
                            do
                            {
                                IntersectLeaves(pointTree);
                            }
                            while (pointTree.MoveToSibling());
                            pointTree.MoveToParent();
                        }
                        else
                        {
                            if (r == PointValues.Relation.CELL_CROSSES_QUERY)
                            {
                                pointTree.VisitDocValues(this);
                            }
                            else
                            {
                                pointTree.VisitDocIDs(this);
                            }

                            UpdateMinMax(this.pclass.pclass.SortableBytesToLong(pointTree.GetMinPackedValue()), this.pclass.pclass.SortableBytesToLong(pointTree.GetMaxPackedValue()));
                        }
                    }

                    case CELL_OUTSIDE_QUERY:
                    {
                    }

                    default:
                        throw new InvalidOperationException("unreachable code");
                        break;
                }
            }

            internal virtual void UpdateMinMax(long leafMinValue, long leafMaxValue)
            {
                this.blockMinValue = Math.Min(blockMinValue, leafMinValue);
                this.blockMaxValue = Math.Max(blockMaxValue, leafMaxValue);
                if (index >= minBlockLength)
                {
                    Update();
                    this.blockMinValue = long.MaxValue;
                    this.blockMaxValue = long.MinValue;
                }
            }

            internal virtual void Update()
            {
                if (blockMinValue > blockMaxValue)
                {
                    return;
                }

                long mostCompetitiveValue = this.pclass.pclass.reverse == false ? Math.Max(blockMinValue, this.pclass.minValueAsLong) : Math.Min(blockMaxValue, this.pclass.maxValueAsLong);
                if (docsInOrder == false)
                {
                    sorter.Sort(PackedInts.BitsRequired(blockMaxDoc), docs, index);
                }

                docs[index] = DocIdSetIterator.NO_MORE_DOCS;
                DocIdSetIterator iter = new IntArrayDocIdSet(docs, index).GetEnumerator();
                adder.Accept(new DisiAndMostCompetitiveValue(iter, mostCompetitiveValue));
                docs = IntsRef.EMPTY_INTS;
                index = 0;
                blockMaxDoc = -1;
                docsInOrder = true;
            }

            internal virtual DocIdSetIterator GenerateCompetitiveIterator()
            {
                IntersectLeaves(this.pclass.pointValues.GetPointTree());
                Update();
                if (disis.IsEmpty())
                {
                    return DocIdSetIterator.Empty();
                }

                if (!(AssertMostCompetitiveValuesSorted(disis)))
                    Debug.Fail("AssertMostCompetitiveValuesSorted(disis)");
                PriorityQueue<DisiAndMostCompetitiveValue> disjunction = new AnonymousPriorityQueue(disis.Count);
                disjunction.AddAll(disis);
                return new CompetitiveIterator(this.pclass.maxDoc, disis, disjunction);
            }

            private sealed class AnonymousPriorityQueue : PriorityQueue
            {
                protected bool LessThan(DisiAndMostCompetitiveValue a, DisiAndMostCompetitiveValue b)
                {
                    return a.disi.DocID() < b.disi.DocID();
                }
            }

            /// <summary>
            /// Used for assert. When reverse is false, smaller values are more competitive, so
            /// mostCompetitiveValues should be in desc order.
            /// </summary>
            private bool AssertMostCompetitiveValuesSorted(Deque<DisiAndMostCompetitiveValue> deque)
            {
                long lastValue = this.pclass.pclass.reverse == false ? long.MaxValue : long.MinValue;
                foreach (DisiAndMostCompetitiveValue value in deque)
                {
                    if (this.pclass.pclass.reverse == false)
                    {
                        if (!(value.mostCompetitiveValue <= lastValue))
                            Debug.Fail(deque.Stream().Map(((d) => d.mostCompetitiveValue)).ToList().ToString());
                    }
                    else
                    {
                        if (!(value.mostCompetitiveValue >= lastValue))
                            Debug.Fail(deque.Stream().Map(((d) => d.mostCompetitiveValue)).ToList().ToString());
                    }

                    lastValue = value.mostCompetitiveValue;
                }

                return true;
            }

            private int MinBlockLength()
            {
                // bottom value can be much more competitive than thresholdAsLong, recompute the cost.
                long cost = this.pclass.pointValues.EstimatePointCount(new RangeVisitor(this.pclass.minValueAsLong, this.pclass.maxValueAsLong, -1));
                long disjunctionClause = Math.Min(MAX_DISJUNCTION_CLAUSE, cost / 512 + 1);
                return Math.ToIntExact(cost / disjunctionClause);
            }

            private readonly NumericLeafComparator pclass;
        }

        public abstract int CompareBottom(int doc);
        public abstract int CompareTop(int doc);
        private readonly NumericComparator pclass;
        private readonly NumericComparator pclass;
    }

    private class RangeVisitor : PointValues.IntersectVisitor
    {
        private readonly long minInclusive;
        private readonly long maxInclusive;
        private readonly int docLowerBound;
        private RangeVisitor(long minInclusive, long maxInclusive, int docLowerBound)
        {
            this.minInclusive = minInclusive;
            this.maxInclusive = maxInclusive;
            this.docLowerBound = docLowerBound;
        }

        public virtual void Visit(int docID)
        {
            if (docID <= docLowerBound)
            {
                // Already visited or skipped
                return;
            }

            ConsumeDoc(docID);
        }

        public virtual void Visit(int docID, byte[] packedValue)
        {
            if (docID <= docLowerBound)
            {
                // already visited or skipped
                return;
            }

            long l = this.pclass.SortableBytesToLong(packedValue);
            if (l >= minInclusive && l <= maxInclusive)
            {
                ConsumeDoc(docID);
            }
        }

        public virtual void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            long l = this.pclass.SortableBytesToLong(packedValue);
            if (l >= minInclusive && l <= maxInclusive)
            {
                int doc = docLowerBound >= 0 ? iterator.Advance(docLowerBound) : iterator.NextDoc();
                while (doc != DocIdSetIterator.NO_MORE_DOCS)
                {
                    ConsumeDoc(doc);
                    doc = iterator.NextDoc();
                }
            }
        }

        public virtual void Visit(DocIdSetIterator iterator)
        {
            int doc = docLowerBound >= 0 ? iterator.Advance(docLowerBound) : iterator.NextDoc();
            while (doc != DocIdSetIterator.NO_MORE_DOCS)
            {
                ConsumeDoc(doc);
                doc = iterator.NextDoc();
            }
        }

        public virtual PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            long min = this.pclass.SortableBytesToLong(minPackedValue);
            long max = this.pclass.SortableBytesToLong(maxPackedValue);
            if (min > maxInclusive || max < minInclusive)
            {
                // 1. cmp ==0 and pruning==Pruning.GREATER_THAN_OR_EQUAL_TO : if the sort is
                // ascending then maxValueAsLong is bottom's next less value, so it is competitive
                // 2. cmp ==0 and pruning==Pruning.GREATER_THAN: maxValueAsLong equals to
                // bottom, but there are multiple comparators, so it could be competitive
                return PointValues.Relation.CELL_OUTSIDE_QUERY;
            }

            if (min < minInclusive || max > maxInclusive)
            {
                return PointValues.Relation.CELL_CROSSES_QUERY;
            }

            return PointValues.Relation.CELL_INSIDE_QUERY;
        }

        internal virtual void ConsumeDoc(int doc)
        {
            throw new NotSupportedException();
        }

        private readonly NumericComparator pclass;
    }

    private record DisiAndMostCompetitiveValue(DocIdSetIterator disi, long mostCompetitiveValue)
    {
    }

    private class CompetitiveIterator : DocIdSetIterator
    {
        private readonly int maxDoc;
        private int doc = -1;
        private readonly Deque<DisiAndMostCompetitiveValue> disis;
        private readonly PriorityQueue<DisiAndMostCompetitiveValue> disjunction;
        internal CompetitiveIterator(int maxDoc, Deque<DisiAndMostCompetitiveValue> disis, PriorityQueue<DisiAndMostCompetitiveValue> disjunction)
        {
            this.maxDoc = maxDoc;
            this.disis = disis;
            this.disjunction = disjunction;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(DocID() + 1);
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }
            else
            {
                DisiAndMostCompetitiveValue top = disjunction.Top();
                if (top == null)
                {
                    // priority queue is empty, none of the remaining documents are competitive
                    return doc = NO_MORE_DOCS;
                }

                while (top.disi.DocID() < target)
                {
                    top.disi.Advance(target);
                    top = disjunction.UpdateTop();
                }

                return doc = top.disi.DocID();
            }
        }

        public override long Cost()
        {
            return maxDoc;
        }
    }
}
