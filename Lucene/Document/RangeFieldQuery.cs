using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Search;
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
using static System.Runtime.InteropServices.JavaScript.JSType;
using static Lucene.Document.RangeFieldQuery;

namespace Lucene.Document;
public abstract class RangeFieldQuery : Query
{
    /// <summary>
    /// field name
    /// </summary>
    internal readonly string field;
    /// <summary>
    /// query relation intersects: {@code CELL_CROSSES_QUERY}, contains: {@code CELL_CONTAINS_QUERY},
    /// within: {@code CELL_WITHIN_QUERY}
    /// </summary>
    internal readonly Lucene.Document.RangeFieldQuery.QueryType queryType;
    /// <summary>
    /// number of dimensions - max 4
    /// </summary>
    internal readonly int numDims;
    /// <summary>
    /// ranges encoded as a sortable byte array
    /// </summary>
    internal readonly byte[] ranges;
    /// <summary>
    /// number of bytes per dimension
    /// </summary>
    internal readonly int bytesPerDim;
    /// <summary>
    /// ByteArrayComparator selected by bytesPerDim
    /// </summary>
    internal readonly Lucene.Util.ArrayUtil.ByteArrayComparator comparator;
    /// <summary>
    /// Used by {@code RangeFieldQuery} to check how each internal or leaf node relates to the query.
    /// </summary>
    public enum QueryType
    {
        /// <summary>
        /// Use this for intersects queries.
        /// </summary>
         // /**
        //  * Use this for intersects queries.
        //  */
        // INTERSECTS {
        // 
        //     @Override
        //     Relation compare(byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         int minOffset = dim * bytesPerDim;
        //         int maxOffset = minOffset + bytesPerDim * numDims;
        //         if (comparator.compare(queryPackedValue, maxOffset, minPackedValue, minOffset) < 0 || comparator.compare(queryPackedValue, minOffset, maxPackedValue, maxOffset) > 0) {
        //             // disjoint
        //             return Relation.CELL_OUTSIDE_QUERY;
        //         }
        //         if (comparator.compare(queryPackedValue, maxOffset, maxPackedValue, minOffset) >= 0 && comparator.compare(queryPackedValue, minOffset, minPackedValue, maxOffset) <= 0) {
        //             return Relation.CELL_INSIDE_QUERY;
        //         }
        //         return Relation.CELL_CROSSES_QUERY;
        //     }
        // 
        //     @Override
        //     boolean matches(byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         int minOffset = dim * bytesPerDim;
        //         int maxOffset = minOffset + bytesPerDim * numDims;
        //         return comparator.compare(queryPackedValue, maxOffset, packedValue, minOffset) >= 0 && comparator.compare(queryPackedValue, minOffset, packedValue, maxOffset) <= 0;
        //     }
        // }
        // 
        INTERSECTS,
        /// <summary>
        /// Use this for within queries.
        /// </summary>
         // /**
        //  * Use this for within queries.
        //  */
        // WITHIN {
        // 
        //     @Override
        //     Relation compare(byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         int minOffset = dim * bytesPerDim;
        //         int maxOffset = minOffset + bytesPerDim * numDims;
        //         if (comparator.compare(queryPackedValue, maxOffset, minPackedValue, maxOffset) < 0 || comparator.compare(queryPackedValue, minOffset, maxPackedValue, minOffset) > 0) {
        //             // all ranges have at least one point outside of the query
        //             return Relation.CELL_OUTSIDE_QUERY;
        //         }
        //         if (comparator.compare(queryPackedValue, maxOffset, maxPackedValue, maxOffset) >= 0 && comparator.compare(queryPackedValue, minOffset, minPackedValue, minOffset) <= 0) {
        //             return Relation.CELL_INSIDE_QUERY;
        //         }
        //         return Relation.CELL_CROSSES_QUERY;
        //     }
        // 
        //     @Override
        //     boolean matches(byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         int minOffset = dim * bytesPerDim;
        //         int maxOffset = minOffset + bytesPerDim * numDims;
        //         return comparator.compare(queryPackedValue, minOffset, packedValue, minOffset) <= 0 && comparator.compare(queryPackedValue, maxOffset, packedValue, maxOffset) >= 0;
        //     }
        // }
        // 
        WITHIN,
        /// <summary>
        /// Use this for contains
        /// </summary>
         // /**
        //  * Use this for contains
        //  */
        // CONTAINS {
        // 
        //     @Override
        //     Relation compare(byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         int minOffset = dim * bytesPerDim;
        //         int maxOffset = minOffset + bytesPerDim * numDims;
        //         if (comparator.compare(queryPackedValue, maxOffset, maxPackedValue, maxOffset) > 0 || comparator.compare(queryPackedValue, minOffset, minPackedValue, minOffset) < 0) {
        //             // all ranges are either less than the query max or greater than the query min
        //             return Relation.CELL_OUTSIDE_QUERY;
        //         }
        //         if (comparator.compare(queryPackedValue, maxOffset, minPackedValue, maxOffset) <= 0 && comparator.compare(queryPackedValue, minOffset, maxPackedValue, minOffset) >= 0) {
        //             return Relation.CELL_INSIDE_QUERY;
        //         }
        //         return Relation.CELL_CROSSES_QUERY;
        //     }
        // 
        //     @Override
        //     boolean matches(byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         int minOffset = dim * bytesPerDim;
        //         int maxOffset = minOffset + bytesPerDim * numDims;
        //         return comparator.compare(queryPackedValue, minOffset, packedValue, minOffset) >= 0 && comparator.compare(queryPackedValue, maxOffset, packedValue, maxOffset) <= 0;
        //     }
        // }
        // 
        CONTAINS,
        /// <summary>
        /// Use this for crosses queries
        /// </summary>
         // /**
        //  * Use this for crosses queries
        //  */
        // CROSSES {
        // 
        //     @Override
        //     Relation compare(byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         throw new UnsupportedOperationException();
        //     }
        // 
        //     @Override
        //     boolean matches(byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator) {
        //         throw new UnsupportedOperationException();
        //     }
        // 
        //     @Override
        //     Relation compare(byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, ByteArrayComparator comparator) {
        //         Relation intersectRelation = QueryType.INTERSECTS.compare(queryPackedValue, minPackedValue, maxPackedValue, numDims, bytesPerDim, comparator);
        //         if (intersectRelation == Relation.CELL_OUTSIDE_QUERY) {
        //             return Relation.CELL_OUTSIDE_QUERY;
        //         }
        //         Relation withinRelation = QueryType.WITHIN.compare(queryPackedValue, minPackedValue, maxPackedValue, numDims, bytesPerDim, comparator);
        //         if (withinRelation == Relation.CELL_INSIDE_QUERY) {
        //             return Relation.CELL_OUTSIDE_QUERY;
        //         }
        //         if (intersectRelation == Relation.CELL_INSIDE_QUERY && withinRelation == Relation.CELL_OUTSIDE_QUERY) {
        //             return Relation.CELL_INSIDE_QUERY;
        //         }
        //         return Relation.CELL_CROSSES_QUERY;
        //     }
        // 
        //     @Override
        //     public boolean matches(byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, ByteArrayComparator comparator) {
        //         return INTERSECTS.matches(queryPackedValue, packedValue, numDims, bytesPerDim, comparator) && WITHIN.matches(queryPackedValue, packedValue, numDims, bytesPerDim, comparator) == false;
        //     }
        // }
        // 
        CROSSES
    // --------------------
    // TODO enum body members
    // abstract Relation compare(byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator);
    // Relation compare(byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, ByteArrayComparator comparator) {
    //     boolean inside = true;
    //     for (int dim = 0; dim < numDims; ++dim) {
    //         Relation relation = compare(queryPackedValue, minPackedValue, maxPackedValue, numDims, bytesPerDim, dim, comparator);
    //         if (relation == Relation.CELL_OUTSIDE_QUERY) {
    //             return Relation.CELL_OUTSIDE_QUERY;
    //         } else if (relation != Relation.CELL_INSIDE_QUERY) {
    //             inside = false;
    //         }
    //     }
    //     return inside ? Relation.CELL_INSIDE_QUERY : Relation.CELL_CROSSES_QUERY;
    // }
    // abstract boolean matches(byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator);
    // /**
    //  * Compares every dim for 2 encoded ranges and returns true if all dims match. Matching
    //  * implementation is based on the QueryType.
    //  */
    // public boolean matches(byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, ByteArrayComparator comparator) {
    //     for (int dim = 0; dim < numDims; ++dim) {
    //         if (matches(queryPackedValue, packedValue, numDims, bytesPerDim, dim, comparator) == false) {
    //             return false;
    //         }
    //     }
    //     return true;
    // }
    // --------------------
    }

    /// <summary>
    /// Create a query for searching indexed ranges that match the provided relation.
    /// </summary>
    /// <param name = "field">field name. must not be null.</param>
    /// <param name = "ranges">encoded range values; this is done by the {@code RangeField} implementation</param>
    /// <param name = "queryType">the query relation</param>
    protected RangeFieldQuery(string field, byte[] ranges, int numDims, Lucene.Document.RangeFieldQuery.QueryType queryType)
    {
        CheckArgs(field, ranges, numDims);
        if (queryType == null)
        {
            throw new ArgumentException("Query type cannot be null");
        }

        this.field = field;
        this.queryType = queryType;
        this.numDims = numDims;
        this.ranges = ranges;
        this.bytesPerDim = ranges.Length / (2 * numDims);
        this.comparator = ArrayUtil.GetUnsignedComparator(bytesPerDim);
    }

    /// <summary>
    /// check input arguments
    /// </summary>
    private static void CheckArgs(string field, byte[] ranges, int numDims)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (numDims > 4)
        {
            throw new ArgumentException("dimension size cannot be greater than 4");
        }

        if (ranges == null || ranges.Length == 0)
        {
            throw new ArgumentException("encoded ranges cannot be null or empty");
        }
    }

    /// <summary>
    /// Check indexed field info against the provided query data.
    /// </summary>
    private void CheckFieldInfo(FieldInfo fieldInfo)
    {
        if (fieldInfo.GetPointDimensionCount() / 2 != numDims)
        {
            throw new ArgumentException("field=\"" + field + "\" was indexed with numDims=" + fieldInfo.GetPointDimensionCount() / 2 + " but this query has numDims=" + numDims);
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

        public override void Visit(IntsRef @ref)
        {
            adder.Add(@ref);
        }

        public override void Visit(int docID)
        {
            adder.Add(docID);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            adder.Add(iterator);
        }

        public override void Visit(int docID, byte[] leaf)
        {
            if (this.pclass.queryType.Matches(this.pclass.ranges, leaf, this.pclass.numDims, this.pclass.bytesPerDim, this.pclass.comparator))
            {
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] leaf)
        {
            if (this.pclass.queryType.Matches(this.pclass.ranges, leaf, this.pclass.numDims, this.pclass.bytesPerDim, this.pclass.comparator))
            {
                adder.Add(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return this.pclass.queryType.Compare(this.pclass.ranges, minPackedValue, maxPackedValue, this.pclass.numDims, this.pclass.bytesPerDim, this.pclass.comparator);
        }

        private readonly RangeFieldQuery pclass;
        private readonly DocIdSetBuilder result;
        public AnonymousLuceneIndexPointValuesIntersectVisitor(RangeFieldQuery pclass, DocIdSetBuilder result)
        {
            this.pclass = pclass;
            this.result = result;
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return new ConstantScoreScorer(this.pclass.Score(), scoreMode, DocIdSetIterator.All(reader.MaxDoc()));
        }

        public override long Cost()
        {
            return reader.MaxDoc();
        }

        private readonly AnonymousConstantScoreWeight pclass;
        private readonly LeafReader reader;
        private readonly ScoreMode scoreMode;

        public AnonymousScorerSupplier(AnonymousConstantScoreWeight pclass, LeafReader reader, ScoreMode scoreMode)
        {
            this.pclass = pclass;
            this.reader = reader;
            this.scoreMode = scoreMode;
        }
    }

    private sealed class AnonymousScorerSupplier1 : ScorerSupplier
    {
        internal readonly DocIdSetBuilder result;
        internal readonly Lucene.Index.PointValues.IntersectVisitor visitor;
        internal long cost = -1;
        public override Scorer Get(long leadCost)
        {
            values.Intersect(visitor);
            DocIdSetIterator iterator = result.Build().GetEnumerator();
            return new ConstantScoreScorer(this.aclass.Score(), scoreMode, iterator);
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

        private readonly LeafReader reader;
        private readonly PointValues values;
        private readonly AnonymousConstantScoreWeight aclass;
        private readonly RangeFieldQuery pclass;
        private readonly ScoreMode scoreMode;

        public AnonymousScorerSupplier1(LeafReader reader, PointValues values, AnonymousConstantScoreWeight aclass, RangeFieldQuery pclass, ScoreMode scoreMode)
        {
            this.reader = reader;
            this.values = values;
            this.aclass = aclass;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
            result = new DocIdSetBuilder(reader.MaxDoc(), values);
            visitor = this.aclass.GetIntersectVisitor(result);
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        internal Lucene.Index.PointValues.IntersectVisitor GetIntersectVisitor(DocIdSetBuilder result)
        {
            return new AnonymousLuceneIndexPointValuesIntersectVisitor(this.pclass, result);
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            PointValues values = reader.GetPointValues(this.pclass.field);
            if (values == null)
            {
                // no docs in this segment indexed any ranges
                return null;
            }

            FieldInfo fieldInfo = reader.GetFieldInfos().FieldInfo(this.pclass.field);
            if (fieldInfo == null)
            {
                // no docs in this segment indexed this field
                return null;
            }

            this.pclass.CheckFieldInfo(fieldInfo);
            bool allDocsMatch = false;
            if (values.GetDocCount() == reader.MaxDoc() && this.pclass.queryType.Compare(this.pclass.ranges, values.GetMinPackedValue(), values.GetMaxPackedValue(), this.pclass.numDims, this.pclass.bytesPerDim, this.pclass.comparator) == Relation.CELL_INSIDE_QUERY)
            {
                allDocsMatch = true;
            }

            if (allDocsMatch)
            {
                return new AnonymousScorerSupplier(this, reader, scoreMode);
            }
            else
            {
                return new AnonymousScorerSupplier1(reader, values, this, this.pclass, scoreMode);
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly RangeFieldQuery pclass;
        private readonly ScoreMode scoreMode;

        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, RangeFieldQuery pclass, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.scoreMode = scoreMode;
        }
    }

    public override int GetHashCode()
    {
        int hash = ClassHash();
        hash = 31 * hash + field.GetHashCode();
        hash = 31 * hash + numDims;
        hash = 31 * hash + queryType.GetHashCode();
        hash = 31 * hash + DummyArrays.GetHashCode(ranges);
        return hash;
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo((RangeFieldQuery)(o));
    }

    /// <summary>
    /// Check equality of two RangeFieldQuery objects
    /// </summary>
    protected virtual bool EqualsTo(RangeFieldQuery other)
    {
        return Objects.Equals(field, other.field) && numDims == other.numDims && DummyArrays.Equals(ranges, other.ranges) && other.queryType == queryType;
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (this.field.Equals(field) == false)
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append("<ranges:");
        sb.Append(ToString(ranges, 0));
        for (int d = 1; d < numDims; ++d)
        {
            sb.Append(' ');
            sb.Append(ToString(ranges, d));
        }

        sb.Append('>');
        return sb.ToString();
    }

    /// <summary>
    /// Returns a string of a single value in a human-readable format for debugging. This is used by
    /// {@link #toString()}.
    /// </summary>
    /// <param name = "dimension">dimension of the particular value</param>
    /// <param name = "ranges">encoded ranges, never null</param>
    /// <returns>human readable value for debugging</returns>
    protected abstract string ToString(byte[] ranges, int dimension);
}

public static class RangeFieldQueryTypeUtils
{
    public static Relation Compare(this RangeFieldQuery.QueryType type, byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator)
    {
        switch (type)
        {
            case RangeFieldQuery.QueryType.CROSSES:
                {
                    throw new NotSupportedException();
                }
            case QueryType.CONTAINS:
                {
                    int minOffset = dim * bytesPerDim;
                    int maxOffset = minOffset + bytesPerDim * numDims;
                    if (comparator(queryPackedValue, maxOffset, maxPackedValue, maxOffset) > 0 || comparator(queryPackedValue, minOffset, minPackedValue, minOffset) < 0)
                    {
                        // all ranges are either less than the query max or greater than the query min
                        return Relation.CELL_OUTSIDE_QUERY;
                    }
                    if (comparator(queryPackedValue, maxOffset, minPackedValue, maxOffset) <= 0 && comparator(queryPackedValue, minOffset, maxPackedValue, minOffset) >= 0)
                    {
                        return Relation.CELL_INSIDE_QUERY;
                    }
                    return Relation.CELL_CROSSES_QUERY;
                }

            case QueryType.WITHIN:
                {
                    int minOffset = dim * bytesPerDim;
                    int maxOffset = minOffset + bytesPerDim * numDims;
                    if (comparator(queryPackedValue, maxOffset, minPackedValue, maxOffset) < 0 || comparator(queryPackedValue, minOffset, maxPackedValue, minOffset) > 0)
                    {
                        // all ranges have at least one point outside of the query
                        return Relation.CELL_OUTSIDE_QUERY;
                    }
                    if (comparator(queryPackedValue, maxOffset, maxPackedValue, maxOffset) >= 0 && comparator(queryPackedValue, minOffset, minPackedValue, minOffset) <= 0)
                    {
                        return Relation.CELL_INSIDE_QUERY;
                    }
                    return Relation.CELL_CROSSES_QUERY;
                }
            case QueryType.INTERSECTS:
                {
                    int minOffset = dim * bytesPerDim;
                    int maxOffset = minOffset + bytesPerDim * numDims;
                    if (comparator(queryPackedValue, maxOffset, minPackedValue, minOffset) < 0 || comparator(queryPackedValue, minOffset, maxPackedValue, maxOffset) > 0)
                    {
                        // disjoint
                        return Relation.CELL_OUTSIDE_QUERY;
                    }
                    if (comparator(queryPackedValue, maxOffset, maxPackedValue, minOffset) >= 0 && comparator(queryPackedValue, minOffset, minPackedValue, maxOffset) <= 0)
                    {
                        return Relation.CELL_INSIDE_QUERY;
                    }
                    return Relation.CELL_CROSSES_QUERY;
                }
            default:
                throw new NotImplementedException();
        }
    }
    public static bool Matches(this RangeFieldQuery.QueryType type, byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, int dim, ByteArrayComparator comparator)
    {
        switch (type)
        {
            case RangeFieldQuery.QueryType.CROSSES:
                {
                    throw new NotSupportedException();
                }
            case QueryType.CONTAINS:
                {
                    int minOffset = dim * bytesPerDim;
                    int maxOffset = minOffset + bytesPerDim * numDims;
                    return comparator(queryPackedValue, minOffset, packedValue, minOffset) >= 0 && comparator(queryPackedValue, maxOffset, packedValue, maxOffset) <= 0;
                }
            case QueryType.WITHIN:
                {
                    int minOffset = dim * bytesPerDim;
                    int maxOffset = minOffset + bytesPerDim * numDims;
                    return comparator(queryPackedValue, minOffset, packedValue, minOffset) <= 0 && comparator(queryPackedValue, maxOffset, packedValue, maxOffset) >= 0;
                }
            case QueryType.INTERSECTS:
                {
                    int minOffset = dim * bytesPerDim;
                    int maxOffset = minOffset + bytesPerDim * numDims;
                    return comparator(queryPackedValue, maxOffset, packedValue, minOffset) >= 0 && comparator(queryPackedValue, minOffset, packedValue, maxOffset) <= 0;

                }
            default:
                throw new NotImplementedException();
        }
    }
    public static Relation Compare(this RangeFieldQuery.QueryType type, byte[] queryPackedValue, byte[] minPackedValue, byte[] maxPackedValue, int numDims, int bytesPerDim, ByteArrayComparator comparator)
    {
        switch (type)
        {
            case RangeFieldQuery.QueryType.CROSSES:
                {
                    Relation intersectRelation = QueryType.INTERSECTS.Compare(queryPackedValue, minPackedValue, maxPackedValue, numDims, bytesPerDim, comparator);
                    if (intersectRelation == Relation.CELL_OUTSIDE_QUERY)
                    {
                        return Relation.CELL_OUTSIDE_QUERY;
                    }
                    Relation withinRelation = QueryType.WITHIN.Compare(queryPackedValue, minPackedValue, maxPackedValue, numDims, bytesPerDim, comparator);
                    if (withinRelation == Relation.CELL_INSIDE_QUERY)
                    {
                        return Relation.CELL_OUTSIDE_QUERY;
                    }
                    if (intersectRelation == Relation.CELL_INSIDE_QUERY && withinRelation == Relation.CELL_OUTSIDE_QUERY)
                    {
                        return Relation.CELL_INSIDE_QUERY;
                    }
                    return Relation.CELL_CROSSES_QUERY;
                }
            default:
                {
                    bool inside = true;
                    for (int dim = 0; dim < numDims; ++dim)
                    {
                        Relation relation = Compare(type, queryPackedValue, minPackedValue, maxPackedValue, numDims, bytesPerDim, dim, comparator);
                        if (relation == Relation.CELL_OUTSIDE_QUERY)
                        {
                            return Relation.CELL_OUTSIDE_QUERY;
                        }
                        else if (relation != Relation.CELL_INSIDE_QUERY)
                        {
                            inside = false;
                        }
                    }
                    return inside ? Relation.CELL_INSIDE_QUERY : Relation.CELL_CROSSES_QUERY;
                }
        }
    }
    public static bool Matches(this RangeFieldQuery.QueryType type, byte[] queryPackedValue, byte[] packedValue, int numDims, int bytesPerDim, ByteArrayComparator comparator)
    {
        switch (type)
        {
            case RangeFieldQuery.QueryType.CROSSES:
                return RangeFieldQuery.QueryType.INTERSECTS.Matches(queryPackedValue, packedValue, numDims, bytesPerDim, comparator) && RangeFieldQuery.QueryType.WITHIN.Matches(queryPackedValue, packedValue, numDims, bytesPerDim, comparator) == false;

            default:
                {
                    for (int dim = 0; dim < numDims; ++dim)
                    {
                        if (Matches(type, queryPackedValue, packedValue, numDims, bytesPerDim, dim, comparator) == false)
                        {
                            return false;
                        }
                    }
                    return true;
                }

        }
    }
}