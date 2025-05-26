using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Util;
using static Org.Apache.Lucene.Util.ArrayUtil;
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

namespace Org.Apache.Lucene.Search;
public abstract class PointRangeQuery : Query
{
    internal readonly string field;
    internal readonly int numDims;
    internal readonly int bytesPerDim;
    internal readonly byte[] lowerPoint;
    internal readonly byte[] upperPoint;
    /// <summary>
    /// Expert: create a multidimensional range query for point values.
    /// </summary>
    /// <param name = "field">field name. must not be {@code null}.</param>
    /// <param name = "lowerPoint">lower portion of the range (inclusive).</param>
    /// <param name = "upperPoint">upper portion of the range (inclusive).</param>
    /// <param name = "numDims">number of dimensions.</param>
    /// <exception cref = "IllegalArgumentException">if {@code field} is null, or if {@code lowerValue.length !=
    ///     upperValue.length}</exception>
    protected PointRangeQuery(string field, byte[] lowerPoint, byte[] upperPoint, int numDims)
    {
        CheckArgs(field, lowerPoint, upperPoint);
        this.field = field;
        if (numDims <= 0)
        {
            throw new ArgumentException("numDims must be positive, got " + numDims);
        }

        if (lowerPoint.Length == 0)
        {
            throw new ArgumentException("lowerPoint has length of zero");
        }

        if (lowerPoint.Length % numDims != 0)
        {
            throw new ArgumentException("lowerPoint is not a fixed multiple of numDims");
        }

        if (lowerPoint.Length != upperPoint.Length)
        {
            throw new ArgumentException("lowerPoint has length=" + lowerPoint.Length + " but upperPoint has different length=" + upperPoint.Length);
        }

        this.numDims = numDims;
        this.bytesPerDim = lowerPoint.Length / numDims;
        this.lowerPoint = lowerPoint;
        this.upperPoint = upperPoint;
    }

    /// <summary>
    /// Check preconditions for all factory methods
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if {@code field}, {@code lowerPoint} or {@code upperPoint} are
    ///     null.</exception>
    public static void CheckArgs(string field, object lowerPoint, object upperPoint)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (lowerPoint == null)
        {
            throw new ArgumentException("lowerPoint must not be null");
        }

        if (upperPoint == null)
        {
            throw new ArgumentException("upperPoint must not be null");
        }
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
        return new AnonymousConstantScoreWeight(this, boost, this);
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        internal DocIdSetBuilder.BulkAdder adder;
        public void Grow(int count)
        {
            adder = result.Grow(count);
        }

        public void Visit(int docID)
        {
            adder.Add(docID);
        }

        public void Visit(DocIdSetIterator iterator)
        {
            adder.Add(iterator);
        }

        public void Visit(IntsRef @ref)
        {
            for (int i = @ref.offset; i < @ref.offset + @ref.length; i++)
            {
                adder.Add(@ref.ints[i]);
            }
        }

        public void Visit(int docID, byte[] packedValue)
        {
            if (Matches(packedValue))
            {
                Visit(docID);
            }
        }

        public void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (Matches(packedValue))
            {
                adder.Add(iterator);
            }
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relate(minPackedValue, maxPackedValue);
        }

        private readonly DocIdSetBuilder result;
        public AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor(DocIdSetBuilder result)
        {
            this.result = result;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor1 : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID)
        {
            result.Clear(docID);
            cost[0]--;
        }

        public void Visit(DocIdSetIterator iterator)
        {
            result.AndNot(iterator);
            cost[0] = Math.Max(0, cost[0] - iterator.Cost());
        }

        public void Visit(IntsRef @ref)
        {
            for (int i = @ref.offset; i < @ref.offset + @ref.length; i++)
            {
                result.Clear(@ref.ints[i]);
            }

            cost[0] -= @ref.length;
        }

        public void Visit(int docID, byte[] packedValue)
        {
            if (Matches(packedValue) == false)
            {
                Visit(docID);
            }
        }

        public void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (Matches(packedValue) == false)
            {
                Visit(iterator);
            }
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            Org.Apache.Lucene.Index.PointValues.Relation relation = Relate(minPackedValue, maxPackedValue);
            switch (relation)
            {
                case CELL_INSIDE_QUERY:
                    // all points match, skip this subtree
                    return Relation.CELL_OUTSIDE_QUERY;
                case CELL_OUTSIDE_QUERY:
                    // none of the points match, clear all documents
                    return Relation.CELL_INSIDE_QUERY;
                case CELL_CROSSES_QUERY:
                default:
                    return relation;
                    break;
            }
        }

        private readonly FixedBitSet result;
        private readonly long[] cost;
        public AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor1(FixedBitSet result, long[] cost)
        {
            this.result = result;
            this.cost = cost;
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.All(reader.MaxDoc()));
        }

        public override long Cost()
        {
            return reader.MaxDoc();
        }

        private readonly LeafReader reader;
        public AnonymousScorerSupplier(LeafReader reader)
        {
            this.reader = reader;
        }
    }

    private sealed class AnonymousScorerSupplier1 : ScorerSupplier
    {
        internal readonly DocIdSetBuilder result = new DocIdSetBuilder(reader.MaxDoc(), values, this.pclass.field);
        internal readonly Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor = GetIntersectVisitor(result);
        internal long cost = -1;
        public override Scorer Get(long leadCost)
        {
            if (values.GetDocCount() == reader.MaxDoc() && values.GetDocCount() == values.Count() && Cost() > reader.MaxDoc() / 2)
            {
                // If all docs have exactly one value and the cost is greater
                // than half the leaf size then maybe we can make things faster
                // by computing the set of documents that do NOT match the range
                FixedBitSet result = new FixedBitSet(reader.MaxDoc());
                result[0] = reader.MaxDoc();
                long[] cost = new long[]
                {
                    reader.MaxDoc()
                };
                values.Intersect(GetInverseIntersectVisitor(result, cost));
                DocIdSetIterator iterator = new BitSetIterator(result, cost[0]);
                return new ConstantScoreScorer(Score(), scoreMode, iterator);
            }

            values.Intersect(visitor);
            DocIdSetIterator iterator = result.Build().GetEnumerator();
            return new ConstantScoreScorer(Score(), scoreMode, iterator);
        }

        public override long Cost()
        {
            if (cost == -1)
            {
                // Computing the cost may be expensive, so only do it if necessary
                cost = values.EstimateDocCount(visitor);
                if (!(cost >= 0))
                    Debug.Fail("cost>=0");
            }

            return cost;
        }

        private readonly AnonymousConstantScoreWeight pclass;
        private readonly LeafReader reader;
        private readonly PointValues values;
        public AnonymousScorerSupplier1(AnonymousConstantScoreWeight pclass, LeafReader reader, PointValues values)
        {
            this.pclass = pclass;
            this.reader = reader;
            this.values = values;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor2 : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID)
        {
            // this branch should be unreachable
            throw new NotSupportedException("This IntersectVisitor does not perform any actions on a " + "docID=" + docID + " node being visited");
        }

        public void Visit(int docID, byte[] packedValue)
        {
            if (leafComparator.Test(packedValue))
            {
                matchingNodeCount[0]++;
            }
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return nodeComparator.Apply(minPackedValue, maxPackedValue);
        }

        private readonly Predicate<byte[]> leafComparator;
        private readonly long[] matchingNodeCount;
        private readonly Func<byte[], byte[], Org.Apache.Lucene.Index.PointValues.Relation> nodeComparator;
        public AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor2(Predicate<byte[]> leafComparator, long[] matchingNodeCount, Func<byte[], byte[], Org.Apache.Lucene.Index.PointValues.Relation> nodeComparator)
        {
            this.leafComparator = leafComparator;
            this.matchingNodeCount = matchingNodeCount;
            this.nodeComparator = nodeComparator;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        private readonly Org.Apache.Lucene.Util.ArrayUtil.ByteArrayComparator comparator = ArrayUtil.GetUnsignedComparator(this.pclass.bytesPerDim);
        private bool Matches(byte[] packedValue)
        {
            int offset = 0;
            for (int dim = 0; dim < this.pclass.numDims; dim++, offset += this.pclass.bytesPerDim)
            {
                if (comparator.Compare(packedValue, offset, this.pclass.lowerPoint, offset) < 0)
                {
                    // Doc's value is too low, in this dimension
                    return false;
                }

                if (comparator.Compare(packedValue, offset, this.pclass.upperPoint, offset) > 0)
                {
                    // Doc's value is too high, in this dimension
                    return false;
                }
            }

            return true;
        }

        private Org.Apache.Lucene.Index.PointValues.Relation Relate(byte[] minPackedValue, byte[] maxPackedValue)
        {
            bool crosses = false;
            int offset = 0;
            for (int dim = 0; dim < this.pclass.numDims; dim++, offset += this.pclass.bytesPerDim)
            {
                if (comparator.Compare(minPackedValue, offset, this.pclass.upperPoint, offset) > 0 || comparator.Compare(maxPackedValue, offset, this.pclass.lowerPoint, offset) < 0)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }

                crosses |= comparator.Compare(minPackedValue, offset, this.pclass.lowerPoint, offset) < 0 || comparator.Compare(maxPackedValue, offset, this.pclass.upperPoint, offset) > 0;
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

        private Org.Apache.Lucene.Index.PointValues.IntersectVisitor GetIntersectVisitor(DocIdSetBuilder result)
        {
            return new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor(result);
        }

        /// <summary>
        /// Create a visitor that clears documents that do NOT match the range.
        /// </summary>
        private Org.Apache.Lucene.Index.PointValues.IntersectVisitor GetInverseIntersectVisitor(FixedBitSet result, long[] cost)
        {
            return new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor1(result, cost);
        }

        private bool CheckValidPointValues(PointValues values)
        {
            if (values == null)
            {
                // No docs in this segment/field indexed any points
                return false;
            }

            if (values.GetNumIndexDimensions() != this.pclass.numDims)
            {
                throw new ArgumentException("field=\"" + this.pclass.field + "\" was indexed with numIndexDimensions=" + values.GetNumIndexDimensions() + " but this query has numDims=" + this.pclass.numDims);
            }

            if (this.pclass.bytesPerDim != values.GetBytesPerDimension())
            {
                throw new ArgumentException("field=\"" + this.pclass.field + "\" was indexed with bytesPerDim=" + values.GetBytesPerDimension() + " but this query has bytesPerDim=" + this.pclass.bytesPerDim);
            }

            return true;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (CheckValidPointValues(values) == false)
            {
                return null;
            }

            if (values.GetDocCount() == 0)
            {
                return null;
            }
            else
            {
                byte[] fieldPackedLower = values.GetMinPackedValue();
                byte[] fieldPackedUpper = values.GetMaxPackedValue();
                for (int i = 0; i < this.pclass.numDims; ++i)
                {
                    int offset = i * this.pclass.bytesPerDim;
                    if (comparator.Compare(this.pclass.lowerPoint, offset, fieldPackedUpper, offset) > 0 || comparator.Compare(this.pclass.upperPoint, offset, fieldPackedLower, offset) < 0)
                    {
                        // If this query is a required clause of a boolean query, then returning null here
                        // will help make sure that we don't call ScorerSupplier#get on other required clauses
                        // of the same boolean query, which is an expensive operation for some queries (e.g.
                        // multi-term queries).
                        return null;
                    }
                }
            }

            bool allDocsMatch;
            if (values.GetDocCount() == reader.MaxDoc())
            {
                byte[] fieldPackedLower = values.GetMinPackedValue();
                byte[] fieldPackedUpper = values.GetMaxPackedValue();
                allDocsMatch = true;
                for (int i = 0; i < this.pclass.numDims; ++i)
                {
                    int offset = i * this.pclass.bytesPerDim;
                    if (comparator.Compare(this.pclass.lowerPoint, offset, fieldPackedLower, offset) > 0 || comparator.Compare(this.pclass.upperPoint, offset, fieldPackedUpper, offset) < 0)
                    {
                        allDocsMatch = false;
                        break;
                    }
                }
            }
            else
            {
                allDocsMatch = false;
            }

            if (allDocsMatch)
            {
                // all docs have a value and all points are within bounds, so everything matches
                return new AnonymousScorerSupplier(reader);
            }
            else
            {
                return new AnonymousScorerSupplier1(this, reader, values);
            }
        }

        public override int Count(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (CheckValidPointValues(values) == false)
            {
                return 0;
            }

            if (reader.HasDeletions() == false)
            {
                if (Relate(values.GetMinPackedValue(), values.GetMaxPackedValue()) == Relation.CELL_INSIDE_QUERY)
                {
                    return values.GetDocCount();
                }

                // only 1D: we have the guarantee that it will actually run fast since there are at most 2
                // crossing leaves.
                // docCount == size : counting according number of points in leaf node, so must be
                // single-valued.
                if (this.pclass.numDims == 1 && values.GetDocCount() == values.Count())
                {
                    return (int)(PointCount(values.GetPointTree(), this.Relate(), this.Matches()));
                }
            }

            return base.Count(context);
        }

        /// <summary>
        /// Finds the number of points matching the provided range conditions. Using this method is
        /// faster than calling {@link PointValues#intersect(IntersectVisitor)} to get the count of
        /// intersecting points. This method does not enforce live documents, therefore it should only
        /// be used when there are no deleted documents.
        /// </summary>
        /// <param name = "pointTree">start node of the count operation</param>
        /// <param name = "nodeComparator">comparator to be used for checking whether the internal node is
        ///     inside the range</param>
        /// <param name = "leafComparator">comparator to be used for checking whether the leaf node is inside
        ///     the range</param>
        /// <returns>count of points that match the range</returns>
        private long PointCount(PointValues.PointTree pointTree, Func<byte[], byte[], Org.Apache.Lucene.Index.PointValues.Relation> nodeComparator, Predicate<byte[]> leafComparator)
        {
            long[] matchingNodeCount = new[]
            {
                0
            };
            // create a custom IntersectVisitor that records the number of leafNodes that matched
            Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor = new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor2(leafComparator, matchingNodeCount, nodeComparator);
            PointCount(visitor, pointTree, matchingNodeCount);
            return matchingNodeCount[0];
        }

        private void PointCount(Org.Apache.Lucene.Index.PointValues.IntersectVisitor visitor, PointValues.PointTree pointTree, long[] matchingNodeCount)
        {
            Org.Apache.Lucene.Index.PointValues.Relation r = visitor.Compare(pointTree.GetMinPackedValue(), pointTree.GetMaxPackedValue());
            switch (r)
            {
                case CELL_OUTSIDE_QUERY:
                    // This cell is fully outside the query shape: return 0 as the count of its nodes
                    return;
                case CELL_INSIDE_QUERY:
                    // This cell is fully inside the query shape: return the size of the entire node as the
                    // count
                    matchingNodeCount[0] += pointTree.Count();
                    return;
                case CELL_CROSSES_QUERY:
                    /*
                     The cell crosses the shape boundary, or the cell fully contains the query, so we fall
                     through and do full counting.
                     */
                    if (pointTree.MoveToChild())
                    {
                        do
                        {
                            PointCount(visitor, pointTree, matchingNodeCount);
                        }
                        while (pointTree.MoveToSibling());
                        pointTree.MoveToParent();
                    }
                    else
                    {
                        // we have reached a leaf node here.
                        pointTree.VisitDocValues(visitor); // leaf node count is saved in the matchingNodeCount array by the visitor
                    }

                    return;
                default:
                    throw new ArgumentException("Unreachable code");
                    break;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly PointRangeQuery pclass;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, PointRangeQuery pclass) : base(query, boost)
        {
            this.boost = boost;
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

    public virtual byte[] GetLowerPoint()
    {
        return lowerPoint.Clone();
    }

    public virtual byte[] GetUpperPoint()
    {
        return upperPoint.Clone();
    }

    public override int GetHashCode()
    {
        int hash = ClassHash();
        hash = 31 * hash + field.GetHashCode();
        hash = 31 * hash + DummyArrays.GetHashCode(lowerPoint);
        hash = 31 * hash + DummyArrays.GetHashCode(upperPoint);
        hash = 31 * hash + numDims;
        hash = 31 * hash + Objects.GetHashCode(bytesPerDim);
        return hash;
    }

    public override bool Equals(object o)
    {
        return SameClassAs(o) && EqualsTo(GetType().Cast(o));
    }

    private bool EqualsTo(PointRangeQuery other)
    {
        return Objects.Equals(field, other.field) && numDims == other.numDims && bytesPerDim == other.bytesPerDim && DummyArrays.Equals(lowerPoint, other.lowerPoint) && DummyArrays.Equals(upperPoint, other.upperPoint);
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        // print ourselves as "range per dimension"
        for (int i = 0; i < numDims; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            int startOffset = bytesPerDim * i;
            sb.Append('[');
            sb.Append(ToString(i, ArrayUtil.CopyOfSubArray(lowerPoint, startOffset, startOffset + bytesPerDim)));
            sb.Append(" TO ");
            sb.Append(ToString(i, ArrayUtil.CopyOfSubArray(upperPoint, startOffset, startOffset + bytesPerDim)));
            sb.Append(']');
        }

        return sb.ToString();
    }

    /// <summary>
    /// Returns a string of a single value in a human-readable format for debugging. This is used by
    /// {@link #toString()}.
    /// </summary>
    /// <param name = "dimension">dimension of the particular value</param>
    /// <param name = "value">single value, never null</param>
    /// <returns>human readable value for debugging</returns>
    protected abstract string ToString(int dimension, byte[] value);
}
