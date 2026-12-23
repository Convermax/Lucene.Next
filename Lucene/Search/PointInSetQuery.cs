using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.PointValues;
using static Lucene.Index.PrefixCodedTerms;
using Lucene.Util;
using static Lucene.Util.ArrayUtil;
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
using System.Collections;

namespace Lucene.Search;
public abstract class PointInSetQuery : Query, Accountable
{
    protected static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(PointInSetQuery));
    // A little bit overkill for us, since all of our "terms" are always in the same field:
    internal readonly PrefixCodedTerms sortedPackedPoints;
    internal readonly int sortedPackedPointsHashCode;
    internal readonly string field;
    internal readonly int numDims;
    internal readonly int bytesPerDim;
    // cache
    internal readonly long ramBytesUsed;
    internal byte[] lowerPoint = null;
    internal byte[] upperPoint = null;
    /// <summary>
    /// Iterator of encoded point values.
    /// </summary>
     // TODO: if we want to stream, maybe we should use jdk stream class?
    public abstract class Stream : BytesRefIterator
    {
        public abstract BytesRef Next();
    }

    /// <summary>
    /// The {@code packedPoints} iterator must be in sorted order.
    /// </summary>
    protected PointInSetQuery(string field, int numDims, int bytesPerDim, Stream packedPoints)
    {
        this.field = field;
        if (bytesPerDim < 1 || bytesPerDim > PointValues.MAX_NUM_BYTES)
        {
            throw new ArgumentException("bytesPerDim must be > 0 and <= " + PointValues.MAX_NUM_BYTES + "; got " + bytesPerDim);
        }

        this.bytesPerDim = bytesPerDim;
        if (numDims < 1 || numDims > PointValues.MAX_INDEX_DIMENSIONS)
        {
            throw new ArgumentException("numDims must be > 0 and <= " + PointValues.MAX_INDEX_DIMENSIONS + "; got " + numDims);
        }

        this.numDims = numDims;
        // In the 1D case this works well (the more points, the more common prefixes they share,
        // typically), but in
        // the > 1 D case, where we are only looking at the first dimension's prefix bytes, it can at
        // worst not hurt:
        PrefixCodedTerms.Builder builder = new PrefixCodedTerms.Builder();
        BytesRefBuilder previous = null;
        BytesRef current;
        while ((current = packedPoints.Next()) != null)
        {
            if (current.length != numDims * bytesPerDim)
            {
                throw new ArgumentException("packed point length should be " + (numDims * bytesPerDim) + " but got " + current.length + "; field=\"" + field + "\" numDims=" + numDims + " bytesPerDim=" + bytesPerDim);
            }

            if (previous == null)
            {
                previous = new BytesRefBuilder();
                lowerPoint = new byte[bytesPerDim * numDims];
                if (!(lowerPoint.Length == current.length))
                    throw new InvalidOperationException("lowerPoint.length==current.length");
                Array.Copy(current.bytes, current.offset, lowerPoint, 0, current.length);
            }
            else
            {
                int cmp = previous.Get().CompareTo(current);
                if (cmp == 0)
                {
                    // deduplicate
                    continue;
                }
                else if (cmp > 0)
                {
                    throw new ArgumentException("values are out of order: saw " + previous + " before " + current);
                }
            }

            builder.Add(field, current);
            previous.CopyBytes(current);
        }

        sortedPackedPoints = builder.Finish();
        sortedPackedPointsHashCode = sortedPackedPoints.GetHashCode();
        if (previous != null)
        {
            BytesRef max = previous.Get();
            upperPoint = new byte[bytesPerDim * numDims];
            if (!(upperPoint.Length == max.length))
                throw new InvalidOperationException("upperPoint.length==max.length");
            Array.Copy(max.bytes, max.offset, upperPoint, 0, max.length);
        }

        ramBytesUsed = BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(field) + RamUsageEstimator.SizeOfObject(sortedPackedPoints) + RamUsageEstimator.SizeOfObject(lowerPoint) + RamUsageEstimator.SizeOfObject(upperPoint);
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
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        // calculate lazily, only once
        internal long cost = -1;
        public override Scorer Get(long leadCost)
        {
            DocIdSetBuilder result = new DocIdSetBuilder(reader.MaxDoc(), values);
            values.Intersect(new MergePointVisitor(this.pclass.sortedPackedPoints.GetEnumerator(), result, this.pclass));
            DocIdSetIterator iterator = result.Build().GetEnumerator();
            return new ConstantScoreScorer(aclass.Score(),  scoreMode, iterator);
        }

        public override long Cost()
        {
            try
            {
                if (cost == -1)
                {
                    // Computing the cost may be expensive, so only do it if necessary
                    DocIdSetBuilder result = new DocIdSetBuilder(reader.MaxDoc(), values);
                    cost = values.EstimateDocCount(new MergePointVisitor(this.pclass.sortedPackedPoints.GetEnumerator(), result, this.pclass));
                    if (!(cost >= 0))
                        throw new InvalidOperationException("cost>=0");
                }

                return cost;
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(nameof(IOException), e);
            }
        }

        private readonly PointInSetQuery pclass;
        private readonly AnonymousConstantScoreWeight aclass;
        private readonly LeafReader reader;
        private readonly PointValues values;
        private readonly ScoreMode scoreMode;

        public AnonymousScorerSupplier(PointInSetQuery pclass, AnonymousConstantScoreWeight aclass, LeafReader reader, PointValues values, ScoreMode scoreMode)
        {
            this.pclass = pclass;
            this.aclass = aclass;
            this.reader = reader;
            this.values = values;
            this.scoreMode = scoreMode;
        }
    }

    private sealed class AnonymousScorerSupplier1 : ScorerSupplier
    {
        // calculate lazily, only once
        internal long cost = -1;
        public override Scorer Get(long leadCost)
        {
            DocIdSetBuilder result = new DocIdSetBuilder(reader.MaxDoc(), values);
            SinglePointVisitor visitor = new SinglePointVisitor(this.pclass, result);
            Lucene.Index.PrefixCodedTerms.TermIterator iterator = this.pclass.sortedPackedPoints.GetEnumerator();
            for (BytesRef point = iterator.Next(); point != null; point = iterator.Next())
            {
                visitor.SetPoint(point);
                values.Intersect(visitor);
            }

            return new ConstantScoreScorer(aclass.Score(), scoreMode, result.Build().GetEnumerator());
        }

        public override long Cost()
        {
            try
            {
                if (cost == -1)
                {
                    DocIdSetBuilder result = new DocIdSetBuilder(reader.MaxDoc(), values);
                    SinglePointVisitor visitor = new SinglePointVisitor(this.pclass, result);
                    Lucene.Index.PrefixCodedTerms.TermIterator iterator = this.pclass.sortedPackedPoints.GetEnumerator();
                    cost = 0;
                    for (BytesRef point = iterator.Next(); point != null; point = iterator.Next())
                    {
                        visitor.SetPoint(point);
                        cost += values.EstimateDocCount(visitor);
                    }

                    if (!(cost >= 0))
                        throw new InvalidOperationException("cost>=0");
                }

                return cost;
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(nameof(IOException), e);
            }
        }

        private readonly PointInSetQuery pclass;
        private readonly AnonymousConstantScoreWeight aclass;
        private readonly LeafReader reader;
        private readonly PointValues values;
        private readonly ScoreMode scoreMode;

        public AnonymousScorerSupplier1(PointInSetQuery pclass, AnonymousConstantScoreWeight aclass, LeafReader reader, PointValues values, ScoreMode scoreMode)
        {
            this.pclass = pclass;
            this.aclass = aclass;
            this.reader = reader;
            this.values = values;
            this.scoreMode = scoreMode;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (values == null)
            {
                // No docs in this segment/field indexed any points
                return null;
            }

            if (values.GetNumIndexDimensions() != this.pclass.numDims)
            {
                throw new ArgumentException("field=\"" + this.pclass.field + "\" was indexed with numIndexDims=" + values.GetNumIndexDimensions() + " but this query has numIndexDims=" + this.pclass.numDims);
            }

            if (values.GetBytesPerDimension() != this.pclass.bytesPerDim)
            {
                throw new ArgumentException("field=\"" + this.pclass.field + "\" was indexed with bytesPerDim=" + values.GetBytesPerDimension() + " but this query has bytesPerDim=" + this.pclass.bytesPerDim);
            }

            if (values.GetDocCount() == 0)
            {
                return null;
            }
            else if (this.pclass.lowerPoint != null)
            {
                if (!(this.pclass.upperPoint != null))
                    throw new InvalidOperationException("upperPoint!=null");
                Lucene.Util.ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(this.pclass.bytesPerDim);
                byte[] fieldPackedLower = values.GetMinPackedValue();
                byte[] fieldPackedUpper = values.GetMaxPackedValue();
                for (int i = 0; i < this.pclass.numDims; ++i)
                {
                    int offset = i * this.pclass.bytesPerDim;
                    if (comparator(this.pclass.lowerPoint, offset, fieldPackedUpper, offset) > 0 || comparator(this.pclass.upperPoint, offset, fieldPackedLower, offset) < 0)
                    {
                        return null;
                    }
                }
            }

            if (this.pclass.numDims == 1)
            {
                // We optimize this common case, effectively doing a merge sort of the indexed values vs
                // the queried set:
                return new AnonymousScorerSupplier(pclass,this, reader, values, scoreMode);
            }
            else
            {
                return new AnonymousScorerSupplier1(pclass, this, reader, values, scoreMode);
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly PointInSetQuery pclass;
        private readonly ScoreMode scoreMode;

        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, PointInSetQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }

    /// <summary>
    /// Essentially does a merge sort, only collecting hits when the indexed point and query point are
    /// the same. This is an optimization, used in the 1D case.
    /// </summary>
    private class MergePointVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private readonly DocIdSetBuilder result;
        private readonly Lucene.Index.PrefixCodedTerms.TermIterator iterator;
        private BytesRef nextQueryPoint;
        private readonly Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
        private DocIdSetBuilder.BulkAdder adder;
        public MergePointVisitor(Lucene.Index.PrefixCodedTerms.TermIterator iterator, DocIdSetBuilder result, PointInSetQuery pclass)
        {
            this.pclass = pclass;
            this.result = result;
            this.comparator = ArrayUtil.GetUnsignedComparator(this.pclass.bytesPerDim);
            this.iterator = iterator;
            nextQueryPoint = iterator.Next();
        }

        public override void Grow(int count)
        {
            adder = result.Grow(count);
        }

        public override void Visit(int docID)
        {
            adder.Add(docID);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            adder.Add(iterator);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (Matches(packedValue))
            {
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (Matches(packedValue))
            {
                adder.Add(iterator);
            }
        }

        private bool Matches(byte[] packedValue)
        {
            while (nextQueryPoint != null)
            {
                int cmp = comparator(nextQueryPoint.bytes, nextQueryPoint.offset, packedValue, 0);
                if (cmp == 0)
                {
                    return true;
                }
                else if (cmp < 0)
                {
                    // Query point is before index point, so we move to next query point
                    nextQueryPoint = iterator.Next();
                }
                else
                {
                    // Query point is after index point, so we don't collect and we return:
                    break;
                }
            }

            return false;
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            while (nextQueryPoint != null)
            {
                int cmpMin = comparator(nextQueryPoint.bytes, nextQueryPoint.offset, minPackedValue, 0);
                if (cmpMin < 0)
                {
                    // query point is before the start of this cell
                    nextQueryPoint = iterator.Next();
                    continue;
                }

                int cmpMax = comparator(nextQueryPoint.bytes, nextQueryPoint.offset, maxPackedValue, 0);
                if (cmpMax > 0)
                {
                    // query point is after the end of this cell
                    return Relation.CELL_OUTSIDE_QUERY;
                }

                if (cmpMin == 0 && cmpMax == 0)
                {
                    // NOTE: we only hit this if we are on a cell whose min and max values are exactly equal
                    // to our point,
                    // which can easily happen if many (> 512) docs share this one value
                    return Relation.CELL_INSIDE_QUERY;
                }
                else
                {
                    return Relation.CELL_CROSSES_QUERY;
                }
            }

            // We exhausted all points in the query:
            return Relation.CELL_OUTSIDE_QUERY;
        }

        private readonly PointInSetQuery pclass;
    }

    /// <summary>
    /// IntersectVisitor that queries against a highly degenerate shape: a single point. This is used
    /// in the > 1D case.
    /// </summary>
    private class SinglePointVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        private readonly Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
        private readonly DocIdSetBuilder result;
        private readonly byte[] pointBytes;
        private DocIdSetBuilder.BulkAdder adder;
        public SinglePointVisitor(PointInSetQuery pclass, DocIdSetBuilder result)
        {
            this.pclass = pclass;
            this.comparator = ArrayUtil.GetUnsignedComparator(this.pclass.bytesPerDim);
            this.result = result;
            this.pointBytes = new byte[this.pclass.bytesPerDim * this.pclass.numDims];
        }

        public virtual void SetPoint(BytesRef point)
        {
            // we verified this up front in query's ctor:
            if (!(point.length == pointBytes.Length))
                throw new InvalidOperationException("point.length==pointBytes.length");
            Array.Copy(point.bytes, point.offset, pointBytes, 0, pointBytes.Length);
        }

        public override void Grow(int count)
        {
            adder = result.Grow(count);
        }

        public override void Visit(int docID)
        {
            adder.Add(docID);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            adder.Add(iterator);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (!(packedValue.Length == pointBytes.Length))
                throw new InvalidOperationException("packedValue.length==pointBytes.length");
            if (DummyArrays.Equals(packedValue, pointBytes))
            {
                // The point for this doc matches the point we are querying on
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (!(packedValue.Length == pointBytes.Length))
                throw new InvalidOperationException("packedValue.length==pointBytes.length");
            if (DummyArrays.Equals(packedValue, pointBytes))
            {
                // The point for this set of docs matches the point we are querying on
                adder.Add(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            bool crosses = false;
            for (int dim = 0; dim < this.pclass.numDims; dim++)
            {
                int offset = dim * this.pclass.bytesPerDim;
                int cmpMin = comparator(minPackedValue, offset, pointBytes, offset);
                if (cmpMin > 0)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }

                int cmpMax = comparator(maxPackedValue, offset, pointBytes, offset);
                if (cmpMax < 0)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }

                if (cmpMin != 0 || cmpMax != 0)
                {
                    crosses = true;
                }
            }

            if (crosses)
            {
                return Relation.CELL_CROSSES_QUERY;
            }
            else
            {
                // NOTE: we only hit this if we are on a cell whose min and max values are exactly equal to
                // our point,
                // which can easily happen if many docs share this one value
                return Relation.CELL_INSIDE_QUERY;
            }
        }

        private readonly PointInSetQuery pclass;
    }

    public virtual ICollection<byte[]> GetPackedPoints()
    {
        return new AnonymousAbstractCollection(this);
    }

    private sealed class AnonymousIEnumerator : Java2CSAdapterIterator<byte[]>
    {
        internal int upto = 0;
        public override bool HasNext()
        {
            return upto < size;
        }

        public override byte[] Next()
        {
            if (upto == size)
            {
                throw new NoSuchElementException();
            }

            upto++;
            BytesRef next = iterator.Next();
            return BytesRef.DeepCopyOf(next).bytes;
        }

        private readonly int size;
        private readonly PrefixCodedTerms.TermIterator iterator;
        public AnonymousIEnumerator(int size, PrefixCodedTerms.TermIterator iterator)
        {
            this.size = size;
            this.iterator = iterator;
        }
    }

    private sealed class AnonymousAbstractCollection : AbstractCollection<byte[]>
    {
        public override IEnumerator<byte[]> GetEnumerator()
        {
            int size = (int)(this.pclass.sortedPackedPoints.Size());
            PrefixCodedTerms.TermIterator iterator = this.pclass.sortedPackedPoints.GetEnumerator();
            return new AnonymousIEnumerator(size, iterator);
        }

        public override int Size()
        {
            return (int)(this.pclass.sortedPackedPoints.Size());
        }

        public override void Clear()
        {
            throw new NotImplementedException();
        }

        public override bool Add(byte[] e)
        {
            throw new NotImplementedException();
        }

        public override bool Remove(object o)
        {
            throw new NotImplementedException();
        }

        public override bool Contains(object o)
        {
            throw new NotImplementedException();
        }

        private readonly PointInSetQuery pclass;
        public AnonymousAbstractCollection(PointInSetQuery pclass)
        {
            this.pclass = pclass;
        }
    }

    public virtual string GetField()
    {
        return field;
    }

    public virtual int GetNumDims()
    {
        return numDims;
    }

    public virtual int GetBytesPerDim()
    {
        return bytesPerDim;
    }

    public override int GetHashCode()
    {
        int hash = ClassHash();
        hash = 31 * hash + field.GetHashCode();
        hash = 31 * hash + sortedPackedPointsHashCode;
        hash = 31 * hash + numDims;
        hash = 31 * hash + bytesPerDim;
        return hash;
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((PointInSetQuery)(other));
    }

    private bool EqualsTo(PointInSetQuery other)
    {
        return other.field.Equals(field) && other.numDims == numDims && other.bytesPerDim == bytesPerDim && other.sortedPackedPointsHashCode == sortedPackedPointsHashCode && other.sortedPackedPoints.Equals(sortedPackedPoints);
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append("{");
        Lucene.Index.PrefixCodedTerms.TermIterator iterator = sortedPackedPoints.GetEnumerator();
        byte[] pointBytes = new byte[numDims * bytesPerDim];
        bool first = true;
        for (BytesRef point = iterator.Next(); point != null; point = iterator.Next())
        {
            if (first == false)
            {
                sb.Append(" ");
            }

            first = false;
            Array.Copy(point.bytes, point.offset, pointBytes, 0, pointBytes.Length);
            sb.Append(ToString(pointBytes));
        }

        sb.Append("}");
        return sb.ToString();
    }

    /// <summary>
    /// Returns a string of a single value in a human-readable format for debugging. This is used by
    /// {@link #toString()}.
    /// 
    /// <p>The default implementation encodes the individual byte values.
    /// </summary>
    /// <param name = "value">single value, never null</param>
    /// <returns>human readable value for debugging</returns>
    protected abstract string ToString(byte[] value);
    public virtual long RamBytesUsed()
    {
        return ramBytesUsed;
    }
}