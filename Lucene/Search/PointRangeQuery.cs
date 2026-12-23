using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.PointValues;
using static Lucene.Index.PointValues.Relation;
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

namespace Lucene.Search;
public abstract class PointRangeQuery : Query
{
    internal readonly string field;
    internal readonly int numDims;
    internal readonly int bytesPerDim;
    internal readonly byte[] lowerPoint;
    internal readonly byte[] upperPoint;
    internal readonly Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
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
        this.comparator = ArrayUtil.GetUnsignedComparator(bytesPerDim);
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
        return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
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
            adder.Add(docID);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            adder.Add(iterator);
        }

        public override void Visit(IntsRef @ref)
        {
            adder.Add(@ref);
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (this.aclass.Matches(packedValue))
            {
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (this.aclass.Matches(packedValue))
            {
                adder.Add(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return this.pclass.Relate(minPackedValue, maxPackedValue);
        }

        private readonly PointRangeQuery pclass;
        private readonly AnonymousConstantScoreWeight aclass;
        private readonly DocIdSetBuilder result;
        public AnonymousLuceneIndexPointValuesIntersectVisitor(AnonymousConstantScoreWeight aclass, DocIdSetBuilder result, PointRangeQuery pclass)
        {
            this.pclass = pclass;
            this.result = result;
            this.aclass = aclass;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor1 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            result.Set(docID);
            cost[0]++;
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            result.Or(iterator);
            cost[0] += iterator.Cost();
        }

        public override void Visit(IntsRef @ref)
        {
            for (int i = @ref.offset, to = @ref.offset + @ref.length; i < to; i++)
            {
                result.Set(@ref.ints[i]);
            }

            cost[0] += @ref.length;
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (this.aclass.Matches(packedValue) == false)
            {
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] packedValue)
        {
            if (this.aclass.Matches(packedValue) == false)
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

        private readonly AnonymousConstantScoreWeight aclass;
        private readonly PointRangeQuery pclass;
        private readonly FixedBitSet result;
        private readonly long[] cost;
        public AnonymousLuceneIndexPointValuesIntersectVisitor1(AnonymousConstantScoreWeight aclass, FixedBitSet result, long[] cost, PointRangeQuery pclass)
        {
            this.aclass = aclass;
            this.pclass = pclass;
            this.result = result;
            this.cost = cost;
        }
    }

    private sealed class AnonymousConstantScoreScorerSupplier : ConstantScoreScorerSupplier
    {
        internal readonly DocIdSetBuilder result;
        internal readonly Lucene.Index.PointValues.IntersectVisitor visitor;
        internal long cost = -1;
        public override DocIdSetIterator GetEnumerator(long leadCost)
        {
            if (values.GetDocCount() == reader.MaxDoc() && values.GetDocCount() == values.Size() && Cost() > reader.MaxDoc() / 2)
            {
                // If all docs have exactly one value and the cost is greater
                // than half the leaf size then maybe we can make things faster
                // by computing the set of documents that do NOT match the range
                FixedBitSet result = new FixedBitSet(reader.MaxDoc());
                long[] cost = new long[1];
                values.Intersect(this.aclass.GetInverseIntersectVisitor(result, cost));
                // Flip the bit set and cost
                result.Flip(0, reader.MaxDoc());
                cost[0] = Math.Max(0, reader.MaxDoc() - cost[0]);
                return new BitSetIterator(result, cost[0]);
            }

            if (cost != -1 && pclass.numDims == 1)
            {
                // A 1D range has at most two crossing leaves, so its estimate is accurate enough
                // to choose the builder representation up front.
                result.ExpectMore(cost);
            }

            values.Intersect(visitor);
            return result.Build().GetEnumerator();
        }

        public override long Cost()
        {
            if (cost == -1)
            {
                // Computing the cost may be expensive, so only do it if necessary
                cost = values.EstimateDocCount(visitor);
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
            }

            return cost;
        }

        private readonly float score;
        private readonly AnonymousConstantScoreWeight aclass;
        private readonly Lucene.Search.ScoreMode scoreMode;
        private readonly int maxDoc;
        private readonly LeafReader reader;
        private readonly PointValues values;
        private readonly PointRangeQuery pclass;
        public AnonymousConstantScoreScorerSupplier(float score, Lucene.Search.ScoreMode scoreMode, int maxDoc, LeafReader reader, PointValues values, PointRangeQuery pclass, AnonymousConstantScoreWeight aclass) : base(score, scoreMode, maxDoc)
        {
            this.aclass = aclass;
            this.scoreMode = scoreMode;
            this.reader = reader;
            this.values = values;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
            result = new DocIdSetBuilder(reader.MaxDoc(), values);
            visitor = aclass.GetIntersectVisitor(result);
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor2 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            // this branch should be unreachable
            throw new NotSupportedException("This IntersectVisitor does not perform any actions on a " + "docID=" + docID + " node being visited");
        }

        public override void Visit(int docID, byte[] packedValue)
        {
            if (leafComparator.Test(packedValue))
            {
                matchingNodeCount[0]++;
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return nodeComparator.Apply(minPackedValue, maxPackedValue);
        }

        private readonly Predicate<byte[]> leafComparator;
        private readonly long[] matchingNodeCount;
        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> nodeComparator;
        public AnonymousLuceneIndexPointValuesIntersectVisitor2(Predicate<byte[]> leafComparator, long[] matchingNodeCount, Func<byte[], byte[], Lucene.Index.PointValues.Relation> nodeComparator)
        {
            this.leafComparator = leafComparator;
            this.matchingNodeCount = matchingNodeCount;
            this.nodeComparator = nodeComparator;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        internal bool Matches(byte[] packedValue)
        {
            int offset = 0;
            for (int dim = 0; dim < this.pclass.numDims; dim++, offset += this.pclass.bytesPerDim)
            {
                if (this.pclass.comparator(packedValue, offset, this.pclass.lowerPoint, offset) < 0)
                {
                    // Doc's value is too low, in this dimension
                    return false;
                }

                if (this.pclass.comparator(packedValue, offset, this.pclass.upperPoint, offset) > 0)
                {
                    // Doc's value is too high, in this dimension
                    return false;
                }
            }

            return true;
        }

        internal Lucene.Index.PointValues.IntersectVisitor GetIntersectVisitor(DocIdSetBuilder result)
        {
            return new AnonymousLuceneIndexPointValuesIntersectVisitor(this, result, this.pclass);
        }

        /// <summary>
        /// Create a visitor that sets documents that do NOT match the range.
        /// </summary>
        internal Lucene.Index.PointValues.IntersectVisitor GetInverseIntersectVisitor(FixedBitSet result, long[] cost)
        {
            return new AnonymousLuceneIndexPointValuesIntersectVisitor1(this, result, cost, this.pclass);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (this.pclass.CheckValidPointValues(values) == false)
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
                    if (this.pclass.comparator(this.pclass.lowerPoint, offset, fieldPackedUpper, offset) > 0 || this.pclass.comparator(this.pclass.upperPoint, offset, fieldPackedLower, offset) < 0)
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
                    if (this.pclass.comparator(this.pclass.lowerPoint, offset, fieldPackedLower, offset) > 0 || this.pclass.comparator(this.pclass.upperPoint, offset, fieldPackedUpper, offset) < 0)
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
                return ConstantScoreScorerSupplier.MatchAll(Score(), scoreMode, reader.MaxDoc());
            }
            else
            {
                return new AnonymousConstantScoreScorerSupplier(Score(), scoreMode, reader.MaxDoc(), reader, values, this.pclass, this);
            }
        }

        public override int Count(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (this.pclass.CheckValidPointValues(values) == false)
            {
                return 0;
            }

            if (reader.HasDeletions() == false)
            {
                if (this.pclass.Relate(values.GetMinPackedValue(), values.GetMaxPackedValue()) == Relation.CELL_INSIDE_QUERY)
                {
                    return values.GetDocCount();
                }

                // only 1D: we have the guarantee that it will actually run fast since there are at most 2
                // crossing leaves.
                // docCount == size : counting according number of points in leaf node, so must be
                // single-valued.
                if (this.pclass.numDims == 1 && values.GetDocCount() == values.Size())
                {
                    return (int)(PointCount(values.GetPointTree(), this.pclass.Relate, this.Matches));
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
        private long PointCount(PointValues.PointTree pointTree, Func<byte[], byte[], Lucene.Index.PointValues.Relation> nodeComparator, Predicate<byte[]> leafComparator)
        {
            long[] matchingNodeCount = new[]
            {
                0L
            };
            // create a custom IntersectVisitor that records the number of leafNodes that matched
            Lucene.Index.PointValues.IntersectVisitor visitor = new AnonymousLuceneIndexPointValuesIntersectVisitor2(leafComparator, matchingNodeCount, nodeComparator);
            PointCount(visitor, pointTree, matchingNodeCount);
            return matchingNodeCount[0];
        }

        private void PointCount(Lucene.Index.PointValues.IntersectVisitor visitor, PointValues.PointTree pointTree, long[] matchingNodeCount)
        {
            Lucene.Index.PointValues.Relation r = visitor.Compare(pointTree.GetMinPackedValue(), pointTree.GetMaxPackedValue());
            switch (r)
            {
                case Relation.CELL_OUTSIDE_QUERY:
                    // This cell is fully outside the query shape: return 0 as the count of its nodes
                    return;
                case Relation.CELL_INSIDE_QUERY:
                    // This cell is fully inside the query shape: return the size of the entire node as the
                    // count
                    matchingNodeCount[0] += pointTree.Size();
                    return;
                case Relation.CELL_CROSSES_QUERY:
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

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly PointRangeQuery pclass;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, PointRangeQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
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
        return (byte[])lowerPoint.Clone();
    }

    public virtual byte[] GetUpperPoint()
    {
        return (byte[])upperPoint.Clone();
    }

    public override int GetHashCode()
    {
        int hash = ClassHash();
        hash = 31 * hash + field.GetHashCode();
        hash = 31 * hash + DummyArrays.GetHashCode(lowerPoint);
        hash = 31 * hash + DummyArrays.GetHashCode(upperPoint);
        hash = 31 * hash + numDims;
        hash = 31 * hash + bytesPerDim.GetHashCode();
        return hash;
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo((PointRangeQuery)(o));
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
    public override Query Rewrite(IndexSearcher searcher)
    {
        IndexReader reader = searcher.GetIndexReader();
        foreach (LeafReaderContext leaf in reader.Leaves())
        {
            CheckValidPointValues(leaf.Reader().GetPointValues(field));
        }

        // fetch the global min/max packed values across all segments
        byte[] globalMinPacked = PointValues.GetMinPackedValue(reader, GetField());
        byte[] globalMaxPacked = PointValues.GetMaxPackedValue(reader, GetField());
        if (globalMinPacked == null || globalMaxPacked == null)
        {
            return MatchNoDocsQuery.INSTANCE;
        }

        return Relate(globalMinPacked, globalMaxPacked) switch
        {
            CELL_INSIDE_QUERY => ((Func<Query>)(() =>
            {
                if (CanRewriteToMatchAllQuery(reader))
                {
                    return MatchAllDocsQuery.INSTANCE;
                }
                else if (CanRewriteToFieldExistsQuery(reader))
                {
                    return new FieldExistsQuery(field);
                }
                else
                {
                    return base.Rewrite(searcher);
                }
            }))(),
            CELL_OUTSIDE_QUERY => MatchNoDocsQuery.INSTANCE,
            CELL_CROSSES_QUERY => base.Rewrite(searcher)};
    }

    private bool CanRewriteToMatchAllQuery(IndexReader reader)
    {
        return reader.MaxDoc() == PointValues.GetDocCount(reader, field);
    }

    private bool CanRewriteToFieldExistsQuery(IndexReader reader)
    {
        foreach (LeafReaderContext leaf in reader.Leaves())
        {
            FieldInfo info = leaf.Reader().GetFieldInfos().FieldInfo(field);
            if (info != null && info.GetDocValuesType() == DocValuesType.NONE && !info.HasNorms() && info.GetVectorDimension() == 0)
            {
                // Can't use a FieldExistsQuery on this segment, so return false
                return false;
            }
        }

        return true;
    }

    private Lucene.Index.PointValues.Relation Relate(byte[] minPackedValue, byte[] maxPackedValue)
    {
        bool crosses = false;
        int offset = 0;
        for (int dim = 0; dim < numDims; dim++, offset += bytesPerDim)
        {
            if (comparator(minPackedValue, offset, upperPoint, offset) > 0 || comparator(maxPackedValue, offset, lowerPoint, offset) < 0)
            {
                return Relation.CELL_OUTSIDE_QUERY;
            }

            // Evaluate crosses only when false. Still need to iterate through
            // all the dimensions to ensure, none of them is completely outside
            if (crosses == false)
            {
                crosses = comparator(minPackedValue, offset, lowerPoint, offset) < 0 || comparator(maxPackedValue, offset, upperPoint, offset) > 0;
            }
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

    private bool CheckValidPointValues(PointValues values)
    {
        if (values == null)
        {
            // No docs in this segment/field indexed any points
            return false;
        }

        if (values.GetNumIndexDimensions() != numDims)
        {
            throw new ArgumentException("field=\"" + field + "\" was indexed with numIndexDimensions=" + values.GetNumIndexDimensions() + " but this query has numDims=" + numDims);
        }

        if (bytesPerDim != values.GetBytesPerDimension())
        {
            throw new ArgumentException("field=\"" + field + "\" was indexed with bytesPerDim=" + values.GetBytesPerDimension() + " but this query has bytesPerDim=" + bytesPerDim);
        }

        return true;
    }
}
