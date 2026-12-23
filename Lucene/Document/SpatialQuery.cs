using static Lucene.Geo.GeoEncodingUtils;
using static Lucene.Document.ShapeField;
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
internal abstract class SpatialQuery : Query
{
    /// <summary>
    /// field name
    /// </summary>
    internal readonly string field;
    /// <summary>
    /// query relation disjoint: {@link QueryRelation#DISJOINT}, intersects: {@link
    /// QueryRelation#INTERSECTS}, within: {@link QueryRelation#DISJOINT}, contains: {@link
    /// QueryRelation#CONTAINS}
    /// </summary>
    internal readonly Lucene.Document.ShapeField.QueryRelation queryRelation;
    internal readonly Geometry[] geometries;
    internal readonly Component2D queryComponent2D;
    protected SpatialQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, params Geometry[] geometries)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (queryRelation == null)
        {
            throw new ArgumentException("queryRelation must not be null");
        }

        this.field = field;
        this.queryRelation = queryRelation;
        this.geometries =(Geometry[]) geometries.Clone();
        this.queryComponent2D = CreateComponent2D(geometries);
    }

    protected abstract Component2D CreateComponent2D(params Geometry[] geometries);
    /// <summary>
    /// returns the spatial visitor to be used for this query. Called before generating the query
    /// {@link Weight}
    /// </summary>
    protected abstract SpatialVisitor GetSpatialVisitor();
    /// <summary>
    /// Visitor used for walking the BKD tree.
    /// </summary>
    internal abstract class SpatialVisitor
    {
        /// <summary>
        /// relates a range of points (internal node) to the query
        /// </summary>
        protected abstract Lucene.Index.PointValues.Relation Relate(byte[] minPackedValue, byte[] maxPackedValue);
        /// <summary>
        /// Gets a intersects predicate. Called when constructing a {@link Scorer}
        /// </summary>
        protected abstract Predicate<byte[]> Intersects();
        /// <summary>
        /// Gets a within predicate. Called when constructing a {@link Scorer}
        /// </summary>
        protected abstract Predicate<byte[]> Within();
        /// <summary>
        /// Gets a contains function. Called when constructing a {@link Scorer}
        /// </summary>
        internal abstract Func<byte[], Component2D.WithinRelation> Contains();
        private Predicate<byte[]> ContainsPredicate()
        {
            Func<byte[], Component2D.WithinRelation> contains = Contains();
            return ((bytes) => contains.Apply(bytes) == Component2D.WithinRelation.CANDIDATE);
        }

        internal Func<byte[], byte[], Lucene.Index.PointValues.Relation> GetInnerFunction(ShapeField.QueryRelation queryRelation)
        {
            if (queryRelation == QueryRelation.DISJOINT)
            {
                return ((minPackedValue, maxPackedValue) => TransposeRelation(Relate(minPackedValue, maxPackedValue)));
            }

            return ((minPackedValue, maxPackedValue) => Relate(minPackedValue, maxPackedValue));
        }

        internal Predicate<byte[]> GetLeafPredicate(ShapeField.QueryRelation queryRelation)
        {
            switch (queryRelation)
            {
                case ShapeField.QueryRelation.INTERSECTS:
                    return Intersects();
                case ShapeField.QueryRelation.WITHIN:
                    return Within();
                case ShapeField.QueryRelation.DISJOINT:
                    return Intersects().Negate();
                case ShapeField.QueryRelation.CONTAINS:
                    return ContainsPredicate();
                default:
                    throw new ArgumentException("Unsupported query type :[" + queryRelation + "]");
                    break;
            }
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    protected virtual bool QueryIsCacheable(LeafReaderContext ctx)
    {
        return true;
    }

    protected virtual ScorerSupplier GetScorerSupplier(LeafReader reader, SpatialVisitor spatialVisitor, ScoreMode scoreMode, float boost, float score)
    {
        PointValues values = reader.GetPointValues(field);
        if (values == null)
        {
            // No docs in this segment had any points fields
            return null;
        }

        FieldInfo fieldInfo = reader.GetFieldInfos().FieldInfo(field);
        if (fieldInfo == null)
        {
            // No docs in this segment indexed this field at all
            return null;
        }

        Lucene.Index.PointValues.Relation rel = spatialVisitor.GetInnerFunction(queryRelation).Apply(values.GetMinPackedValue(), values.GetMaxPackedValue());
        if (rel == Relation.CELL_OUTSIDE_QUERY || (rel == Relation.CELL_INSIDE_QUERY && queryRelation == QueryRelation.CONTAINS))
        {
            // no documents match the query
            return null;
        }
        else if (values.GetDocCount() == reader.MaxDoc() && rel == Relation.CELL_INSIDE_QUERY)
        {
            // all documents match the query
            return new AnonymousScorerSupplier(score, scoreMode, reader);
        }
        else
        {
            if (queryRelation != QueryRelation.INTERSECTS && queryRelation != QueryRelation.CONTAINS && values.GetDocCount() != values.Size() && HasAnyHits(spatialVisitor, queryRelation, values) == false)
            {
                // First we check if we have any hits so we are fast in the adversarial case where
                // the shape does not match any documents and we are in the dense case
                return null;
            }

            // walk the tree to get matching documents
            return new AnonymousRelationScorerSupplier(values, spatialVisitor, queryRelation, reader, score, scoreMode);
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return new ConstantScoreScorer(score, scoreMode, DocIdSetIterator.All(reader.MaxDoc()));
        }

        public override long Cost()
        {
            return reader.MaxDoc();
        }

        private readonly float score;
        private readonly ScoreMode scoreMode;
        private readonly LeafReader reader;
        public AnonymousScorerSupplier(float score, ScoreMode scoreMode, LeafReader reader)
        {
            this.score = score;
            this.scoreMode = scoreMode;
            this.reader = reader;
        }
    }

    private sealed class AnonymousRelationScorerSupplier : RelationScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return GetScorer(reader, score, scoreMode);
        }

        private readonly Lucene.Index.PointValues values;
        private readonly Lucene.Document.SpatialQuery.SpatialVisitor spatialVisitor;
        private readonly Lucene.Document.ShapeField.QueryRelation queryRelation;
        private readonly LeafReader reader;
        private readonly float score;
        private readonly ScoreMode scoreMode;
        public AnonymousRelationScorerSupplier(Lucene.Index.PointValues values, Lucene.Document.SpatialQuery.SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, LeafReader reader, float score, ScoreMode scoreMode) : base(values, spatialVisitor, queryRelation)
        {
            this.values = values;
            this.spatialVisitor = spatialVisitor;
            this.queryRelation = queryRelation;
            this.reader = reader;
            this.score = score;
            this.scoreMode = scoreMode;
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpatialQuery query = this;
        SpatialVisitor spatialVisitor = GetSpatialVisitor();
        return new AnonymousConstantScoreWeight(query, boost, this, spatialVisitor, scoreMode);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            LeafReader reader = context.Reader();
            return this.pclass.GetScorerSupplier(reader, spatialVisitor, scoreMode, boost, Score());
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return this.pclass.QueryIsCacheable(ctx);
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly SpatialQuery pclass;
        private readonly SpatialVisitor spatialVisitor;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, SpatialQuery pclass, SpatialVisitor spatialVisitor, ScoreMode scoreMode) : base(query, boost)
        {
            this.query = query;
            this.boost = boost;
            this.pclass = pclass;
            this.spatialVisitor = spatialVisitor;
            this.scoreMode = scoreMode;
        }
    }

    /// <summary>
    /// returns the field name
    /// </summary>
    public virtual string GetField()
    {
        return field;
    }

    /// <summary>
    /// returns the query relation
    /// </summary>
    public virtual Lucene.Document.ShapeField.QueryRelation GetQueryRelation()
    {
        return queryRelation;
    }

    public override int GetHashCode()
    {
        int hash = ClassHash();
        hash = 31 * hash + field.GetHashCode();
        hash = 31 * hash + queryRelation.GetHashCode();
        hash = 31 * hash + DummyArrays.GetHashCode(geometries);
        return hash;
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o) && EqualsTo(o);
    }

    /// <summary>
    /// class specific equals check
    /// </summary>
    protected virtual bool EqualsTo(object o)
    {
        return Objects.Equals(field, ((SpatialQuery)(o)).field) && this.queryRelation == ((SpatialQuery)(o)).queryRelation && DummyArrays.Equals(geometries, ((SpatialQuery)(o)).geometries);
    }

    /// <summary>
    /// transpose the relation; INSIDE becomes OUTSIDE, OUTSIDE becomes INSIDE, CROSSES remains
    /// unchanged
    /// </summary>
    protected static Lucene.Index.PointValues.Relation TransposeRelation(Lucene.Index.PointValues.Relation r)
    {
        if (r == Relation.CELL_INSIDE_QUERY)
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }
        else if (r == Relation.CELL_OUTSIDE_QUERY)
        {
            return Relation.CELL_INSIDE_QUERY;
        }

        return Relation.CELL_CROSSES_QUERY;
    }

    /// <summary>
    /// utility class for implementing constant score logic specific to INTERSECT, WITHIN, and DISJOINT
    /// </summary>
    private abstract class RelationScorerSupplier : ScorerSupplier
    {
        private readonly PointValues values;
        private readonly SpatialVisitor spatialVisitor;
        private readonly Lucene.Document.ShapeField.QueryRelation queryRelation;
        private long cost = -1;
        internal RelationScorerSupplier(PointValues values, SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation)
        {
            this.values = values;
            this.spatialVisitor = spatialVisitor;
            this.queryRelation = queryRelation;
        }

        protected virtual Scorer GetScorer(LeafReader reader, float boost, ScoreMode scoreMode)
        {
            switch (queryRelation)
            {
                case QueryRelation.INTERSECTS:
                    return GetSparseScorer(reader, boost, scoreMode);
                case QueryRelation.CONTAINS:
                    return GetContainsDenseScorer(reader, boost, scoreMode);
                case QueryRelation.WITHIN:
                case QueryRelation.DISJOINT:
                    return values.GetDocCount() == values.Size() ? GetSparseScorer(reader, boost, scoreMode) : GetDenseScorer(reader, boost, scoreMode);
                default:
                    throw new ArgumentException("Unsupported query type :[" + queryRelation + "]");
                    break;
            }
        }

        /// <summary>
        /// Scorer used for INTERSECTS and single value points
        /// </summary>
        private Scorer GetSparseScorer(LeafReader reader, float boost, ScoreMode scoreMode)
        {
            if (queryRelation == QueryRelation.DISJOINT && values.GetDocCount() == reader.MaxDoc() && values.GetDocCount() == values.Size() && Cost() > reader.MaxDoc() / 2)
            {
                // If all docs have exactly one value and the cost is greater
                // than half the leaf size then maybe we can make things faster
                // by computing the set of documents that do NOT match the query
                FixedBitSet result = new FixedBitSet(reader.MaxDoc());
                result.Set(0, reader.MaxDoc());
                long[] cost = new long[]
                {
                    reader.MaxDoc()
                };
                values.Intersect(GetInverseDenseVisitor(spatialVisitor, queryRelation, result, cost));
                DocIdSetIterator iterator = new BitSetIterator(result, cost[0]);
                return new ConstantScoreScorer(boost, scoreMode, iterator);
            }
            else if (values.GetDocCount() < (values.Size() >>> 2))
            {
                // we use a dense structure so we can skip already visited documents
                FixedBitSet result = new FixedBitSet(reader.MaxDoc());
                long[] cost = new long[]
                {
                    0
                };
                values.Intersect(GetIntersectsDenseVisitor(spatialVisitor, queryRelation, result, cost));
                if (Asserts.Enabled && !(cost[0] > 0 || result.Cardinality() == 0))
                    throw new InvalidOperationException("cost[0]>0||result.Cardinality()==0");
                DocIdSetIterator iterator = cost[0] == 0 ? DocIdSetIterator.Empty() : new BitSetIterator(result, cost[0]);
                return new ConstantScoreScorer(boost, scoreMode, iterator);
            }
            else
            {
                DocIdSetBuilder docIdSetBuilder = new DocIdSetBuilder(reader.MaxDoc(), values);
                values.Intersect(GetSparseVisitor(spatialVisitor, queryRelation, docIdSetBuilder));
                DocIdSetIterator iterator = docIdSetBuilder.Build().GetEnumerator();
                return new ConstantScoreScorer(boost, scoreMode, iterator);
            }
        }

        /// <summary>
        /// Scorer used for WITHIN and DISJOINT
        /// </summary>
        private Scorer GetDenseScorer(LeafReader reader, float boost, ScoreMode scoreMode)
        {
            FixedBitSet result = new FixedBitSet(reader.MaxDoc());
            long[] cost;
            if (values.GetDocCount() == reader.MaxDoc())
            {
                cost = new long[]
                {
                    values.Size()
                };
                // In this case we can spare one visit to the tree, all documents
                // are potential matches
                result.Set(0, reader.MaxDoc());
                // Remove false positives
                values.Intersect(GetInverseDenseVisitor(spatialVisitor, queryRelation, result, cost));
            }
            else
            {
                cost = new long[]
                {
                    0
                };
                // Get potential  documents.
                FixedBitSet excluded = new FixedBitSet(reader.MaxDoc());
                values.Intersect(GetDenseVisitor(spatialVisitor, queryRelation, result, excluded, cost));
                result.AndNot(excluded);
                // Remove false positives, we only care about the inner nodes as intersecting
                // leaf nodes have been already taken into account. Unfortunately this
                // process still reads the leaf nodes.
                values.Intersect(GetShallowInverseDenseVisitor(spatialVisitor, queryRelation, result));
            }

            if (Asserts.Enabled && !(cost[0] > 0 || result.Cardinality() == 0))
                throw new InvalidOperationException("cost[0]>0||result.Cardinality()==0");
            DocIdSetIterator iterator = cost[0] == 0 ? DocIdSetIterator.Empty() : new BitSetIterator(result, cost[0]);
            return new ConstantScoreScorer(boost, scoreMode, iterator);
        }

        private Scorer GetContainsDenseScorer(LeafReader reader, float boost, ScoreMode scoreMode)
        {
            FixedBitSet result = new FixedBitSet(reader.MaxDoc());
            long[] cost = new long[]
            {
                0
            };
            // Get potential  documents.
            FixedBitSet excluded = new FixedBitSet(reader.MaxDoc());
            values.Intersect(GetContainsDenseVisitor(spatialVisitor, queryRelation, result, excluded, cost));
            result.AndNot(excluded);
            if (Asserts.Enabled && !(cost[0] > 0 || result.Cardinality() == 0))
                throw new InvalidOperationException("cost[0]>0||result.Cardinality()==0");
            DocIdSetIterator iterator = cost[0] == 0 ? DocIdSetIterator.Empty() : new BitSetIterator(result, cost[0]);
            return new ConstantScoreScorer(boost, scoreMode, iterator);
        }

        public override long Cost()
        {
            if (cost == -1)
            {
                // Computing the cost may be expensive, so only do it if necessary
                cost = values.EstimateDocCount(GetEstimateVisitor(spatialVisitor, queryRelation));
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
            }

            return cost;
        }
    }

    /// <summary>
    /// create a visitor for calculating point count estimates for the provided relation
    /// </summary>
    private static Lucene.Index.PointValues.IntersectVisitor GetEstimateVisitor(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation)
    {
        Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
        return new AnonymousLuceneIndexPointValuesIntersectVisitor(innerFunction);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            throw new NotSupportedException();
        }

        public override void Visit(int docID, byte[] t)
        {
            throw new NotSupportedException();
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minTriangle, byte[] maxTriangle)
        {
            return innerFunction.Apply(minTriangle, maxTriangle);
        }

        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction;
        public AnonymousLuceneIndexPointValuesIntersectVisitor(Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction)
        {
            this.innerFunction = innerFunction;
        }
    }

    /// <summary>
    /// create a visitor that adds documents that match the query using a sparse bitset. (Used by
    /// INTERSECT when the number of docs <  =  4 * number  of  points )    
    /// </summary>
    private static Lucene.Index.PointValues.IntersectVisitor GetSparseVisitor(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, DocIdSetBuilder result)
    {
        Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
        Predicate<byte[]> leafPredicate = spatialVisitor.GetLeafPredicate(queryRelation);
        return new AnonymousLuceneIndexPointValuesIntersectVisitor1(result, leafPredicate, innerFunction);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor1 : Lucene.Index.PointValues.IntersectVisitor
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

        public override void Visit(int docID, byte[] t)
        {
            if (leafPredicate.Test(t))
            {
                Visit(docID);
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] t)
        {
            if (leafPredicate.Test(t))
            {
                adder.Add(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minTriangle, byte[] maxTriangle)
        {
            return innerFunction.Apply(minTriangle, maxTriangle);
        }

        private readonly DocIdSetBuilder result;
        private readonly Predicate<byte[]> leafPredicate;
        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction;
        public AnonymousLuceneIndexPointValuesIntersectVisitor1(DocIdSetBuilder result, Predicate<byte[]> leafPredicate, Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction)
        {
            this.result = result;
            this.leafPredicate = leafPredicate;
            this.innerFunction = innerFunction;
        }
    }

    /// <summary>
    /// Scorer used for INTERSECTS when the number of points > 4 * number of docs
    /// </summary>
    private static Lucene.Index.PointValues.IntersectVisitor GetIntersectsDenseVisitor(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, FixedBitSet result, long[] cost)
    {
        Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
        Predicate<byte[]> leafPredicate = spatialVisitor.GetLeafPredicate(queryRelation);
        return new AnonymousLuceneIndexPointValuesIntersectVisitor2(result, cost, leafPredicate, innerFunction);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor2 : Lucene.Index.PointValues.IntersectVisitor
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
            for (int i = 0; i < @ref.length; i++)
            {
                result.Set(@ref.ints[@ref.offset + i]);
            }

            cost[0] += @ref.length;
        }

        public override  void Visit(int docID, byte[] t)
        {
            if (result[docID] == false)
            {
                if (leafPredicate.Test(t))
                {
                    Visit(docID);
                }
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] t)
        {
            if (leafPredicate.Test(t))
            {
                Visit(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minTriangle, byte[] maxTriangle)
        {
            return innerFunction.Apply(minTriangle, maxTriangle);
        }

        private readonly FixedBitSet result;
        private readonly long[] cost;
        private readonly Predicate<byte[]> leafPredicate;
        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction;
        public AnonymousLuceneIndexPointValuesIntersectVisitor2(FixedBitSet result, long[] cost, Predicate<byte[]> leafPredicate, Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction)
        {
            this.result = result;
            this.cost = cost;
            this.leafPredicate = leafPredicate;
            this.innerFunction = innerFunction;
        }
    }

    /// <summary>
    /// create a visitor that adds documents that match the query using a dense bitset; used with
    /// WITHIN & DISJOINT
    /// </summary>
    private static Lucene.Index.PointValues.IntersectVisitor GetDenseVisitor(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, FixedBitSet result, FixedBitSet excluded, long[] cost)
    {
        Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
        Predicate<byte[]> leafPredicate = spatialVisitor.GetLeafPredicate(queryRelation);
        return new AnonymousLuceneIndexPointValuesIntersectVisitor3(result, cost, excluded, leafPredicate, innerFunction);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor3 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            result.Set(docID);
            cost[0]++;
        }

        public override void Visit(IntsRef @ref)
        {
            for (int i = 0; i < @ref.length; i++)
            {
                result.Set(@ref.ints[@ref.offset + i]);
            }

            cost[0] += @ref.length;
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            result.Or(iterator);
            cost[0] += iterator.Cost();
        }

        public override void Visit(int docID, byte[] t)
        {
            if (excluded[docID] == false)
            {
                if (leafPredicate.Test(t))
                {
                    Visit(docID);
                }
                else
                {
                    excluded.Set(docID);
                }
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] t)
        {
            if (leafPredicate.Test(t))
            {
                Visit(iterator);
            }
            else
            {
                excluded.Or(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minTriangle, byte[] maxTriangle)
        {
            return innerFunction.Apply(minTriangle, maxTriangle);
        }

        private readonly FixedBitSet result;
        private readonly long[] cost;
        private readonly FixedBitSet excluded;
        private readonly Predicate<byte[]> leafPredicate;
        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction;
        public AnonymousLuceneIndexPointValuesIntersectVisitor3(FixedBitSet result, long[] cost, FixedBitSet excluded, Predicate<byte[]> leafPredicate, Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction)
        {
            this.result = result;
            this.cost = cost;
            this.excluded = excluded;
            this.leafPredicate = leafPredicate;
            this.innerFunction = innerFunction;
        }
    }

    /// <summary>
    /// create a visitor that adds documents that match the query using a dense bitset; used with
    /// CONTAINS
    /// </summary>
    private static Lucene.Index.PointValues.IntersectVisitor GetContainsDenseVisitor(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, FixedBitSet result, FixedBitSet excluded, long[] cost)
    {
        Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
        Func<byte[], Component2D.WithinRelation> leafFunction = spatialVisitor.Contains();
        return new AnonymousLuceneIndexPointValuesIntersectVisitor4(excluded, leafFunction, cost, result, innerFunction);
    }

    private sealed class  AnonymousLuceneIndexPointValuesIntersectVisitor4 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            excluded.Set(docID);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            excluded.Or(iterator);
        }

        public override void Visit(IntsRef @ref)
        {
            for (int i = 0; i < @ref.length; i++)
            {
                Visit(@ref.ints[@ref.offset + i]);
            }
        }

        public override void Visit(int docID, byte[] t)
        {
            if (excluded[docID] == false)
            {
                Component2D.WithinRelation within = leafFunction.Apply(t);
                if (within == Component2D.WithinRelation.CANDIDATE)
                {
                    cost[0]++;
                    result.Set(docID);
                }
                else if (within == Component2D.WithinRelation.NOTWITHIN)
                {
                    excluded.Set(docID);
                }
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] t)
        {
            Component2D.WithinRelation within = leafFunction.Apply(t);
            int docID;
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                if (within == Component2D.WithinRelation.CANDIDATE)
                {
                    cost[0]++;
                    result.Set(docID);
                }
                else if (within == Component2D.WithinRelation.NOTWITHIN)
                {
                    excluded.Set(docID);
                }
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minTriangle, byte[] maxTriangle)
        {
            return innerFunction.Apply(minTriangle, maxTriangle);
        }

        private readonly FixedBitSet excluded;
        private readonly Func<byte[], Component2D.WithinRelation> leafFunction;
        private readonly long[] cost;
        private readonly FixedBitSet result;
        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction;
        public AnonymousLuceneIndexPointValuesIntersectVisitor4(FixedBitSet excluded, Func<byte[], Component2D.WithinRelation> leafFunction, long[] cost, FixedBitSet result, Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction)
        {
            this.excluded = excluded;
            this.leafFunction = leafFunction;
            this.cost = cost;
            this.result = result;
            this.innerFunction = innerFunction;
        }
    }

    /// <summary>
    /// create a visitor that clears documents that do not match the polygon query using a dense
    /// bitset; used with WITHIN & DISJOINT
    /// </summary>
    private static Lucene.Index.PointValues.IntersectVisitor GetInverseDenseVisitor(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, FixedBitSet result, long[] cost)
    {
        Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
        Predicate<byte[]> leafPredicate = spatialVisitor.GetLeafPredicate(queryRelation);
        return new AnonymousLuceneIndexPointValuesIntersectVisitor5(result, cost, leafPredicate, innerFunction);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor5 : Lucene.Index.PointValues.IntersectVisitor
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

        public override void Visit(int docID, byte[] packedTriangle)
        {
            if (result[docID])
            {
                if (leafPredicate.Test(packedTriangle) == false)
                {
                    Visit(docID);
                }
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] t)
        {
            if (leafPredicate.Test(t) == false)
            {
                Visit(iterator);
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return TransposeRelation(innerFunction.Apply(minPackedValue, maxPackedValue));
        }

        private readonly FixedBitSet result;
        private readonly long[] cost;
        private readonly Predicate<byte[]> leafPredicate;
        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction;
        public AnonymousLuceneIndexPointValuesIntersectVisitor5(FixedBitSet result, long[] cost, Predicate<byte[]> leafPredicate, Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction)
        {
            this.result = result;
            this.cost = cost;
            this.leafPredicate = leafPredicate;
            this.innerFunction = innerFunction;
        }
    }

    /// <summary>
    /// create a visitor that clears documents that do not match the polygon query using a dense
    /// bitset; used with WITHIN & DISJOINT. This visitor only takes into account inner nodes
    /// </summary>
    private static Lucene.Index.PointValues.IntersectVisitor GetShallowInverseDenseVisitor(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, FixedBitSet result)
    {
        Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
        return new AnonymousLuceneIndexPointValuesIntersectVisitor6(result, innerFunction);
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor6 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID)
        {
            result.Clear(docID);
        }

        public override void Visit(DocIdSetIterator iterator)
        {
            result.AndNot(iterator);
        }

        public override void Visit(IntsRef @ref)
        {
            for (int i = 0; i < @ref.length; i++)
            {
                Visit(@ref.ints[@ref.offset + i]);
            }
        }

        public override void Visit(int docID, byte[] packedTriangle)
        {
        }

        public override void Visit(DocIdSetIterator iterator, byte[] t)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return TransposeRelation(innerFunction.Apply(minPackedValue, maxPackedValue));
        }

        private readonly FixedBitSet result;
        private readonly Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction;
        public AnonymousLuceneIndexPointValuesIntersectVisitor6(FixedBitSet result, Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction)
        {
            this.result = result;
            this.innerFunction = innerFunction;
        }
    }

    /// <summary>
    /// Return true if the query matches at least one document. It creates a visitor that terminates as
    /// soon as one or more docs are matched.
    /// </summary>
    private static bool HasAnyHits(SpatialVisitor spatialVisitor, Lucene.Document.ShapeField.QueryRelation queryRelation, PointValues values)
    {
        try
        {
            Func<byte[], byte[], Lucene.Index.PointValues.Relation> innerFunction = spatialVisitor.GetInnerFunction(queryRelation);
            Predicate<byte[]> leafPredicate = spatialVisitor.GetLeafPredicate(queryRelation);
            values.Intersect(new AnonymousLuceneIndexPointValuesIntersectVisitor7(leafPredicate, innerFunction));
        }
        catch (CollectionTerminatedException _)
        {
            return true;
        }

        return false;
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor7 : Lucene.Index.PointValues.IntersectVisitor
    {
        private Predicate<byte[]> leafPredicate;
        private Func<byte[], byte[], Relation> innerFunction;

        public AnonymousLuceneIndexPointValuesIntersectVisitor7(Predicate<byte[]> leafPredicate, Func<byte[], byte[], Relation> innerFunction)
        {
            this.leafPredicate = leafPredicate;
            this.innerFunction = innerFunction;
        }

        public override void Visit(int docID)
        {
            throw new CollectionTerminatedException();
        }

        public override void Visit(int docID, byte[] t)
        {
            if (leafPredicate.Test(t))
            {
                throw new CollectionTerminatedException();
            }
        }

        public override void Visit(DocIdSetIterator iterator, byte[] t)
        {
            if (leafPredicate.Test(t))
            {
                throw new CollectionTerminatedException();
            }
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            Lucene.Index.PointValues.Relation rel = innerFunction.Apply(minPackedValue, maxPackedValue);
            if (rel == Relation.CELL_INSIDE_QUERY)
            {
                throw new CollectionTerminatedException();
            }

            return rel;
        }
    }

    /// <summary>
    /// Holds spatial logic for a bounding box that works in the encoded space
    /// </summary>
    public class EncodedRectangle
    {
        internal int minX;
        internal int maxX;
        internal int minY;
        internal int maxY;
        protected bool wrapsCoordinateSystem;
        protected EncodedRectangle(int minX, int maxX, int minY, int maxY, bool wrapsCoordinateSystem)
        {
            this.minX = minX;
            this.maxX = maxX;
            this.minY = minY;
            this.maxY = maxY;
            this.wrapsCoordinateSystem = wrapsCoordinateSystem;
        }

        protected virtual bool WrapsCoordinateSystem()
        {
            return wrapsCoordinateSystem;
        }

        /// <summary>
        /// Checks if the rectangle contains the provided point
        /// </summary>
        internal virtual bool Contains(int x, int y)
        {
            if (y < minY || y > maxY)
            {
                return false;
            }

            if (WrapsCoordinateSystem())
            {
                return (x > maxX && x < minX) == false;
            }
            else
            {
                return (x > maxX || x < minX) == false;
            }
        }

        /// <summary>
        /// Checks if the rectangle intersects the provided LINE
        /// </summary>
        internal virtual bool IntersectsLine(int aX, int aY, int bX, int bY)
        {
            if (Contains(aX, aY) || Contains(bX, bY))
            {
                return true;
            }

            // check bounding boxes are disjoint
            if (StrictMath.Max(aY, bY) < minY || StrictMath.Min(aY, bY) > maxY)
            {
                return false;
            }

            if (wrapsCoordinateSystem)
            {
                // crosses dateline
                if (StrictMath.Min(aX, bX) > maxX && StrictMath.Max(aX, bX) < minX)
                {
                    return false;
                }
            }
            else
            {
                if (StrictMath.Min(aX, bX) > maxX || StrictMath.Max(aX, bX) < minX)
                {
                    return false;
                }
            }

            // expensive part
            return EdgeIntersectsQuery(aX, aY, bX, bY);
        }

        /// <summary>
        /// Checks if the rectangle intersects the provided triangle
        /// </summary>
        internal virtual bool IntersectsTriangle(int aX, int aY, int bX, int bY, int cX, int cY)
        {
            // query contains any triangle points
            if (Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY))
            {
                return true;
            }

            // check bounding box of triangle
            int tMinY = StrictMath.Min(StrictMath.Min(aY, bY), cY);
            int tMaxY = StrictMath.Max(StrictMath.Max(aY, bY), cY);
            // check bounding boxes are disjoint
            if (tMaxY < minY || tMinY > maxY)
            {
                return false;
            }

            int tMinX = StrictMath.Min(StrictMath.Min(aX, bX), cX);
            int tMaxX = StrictMath.Max(StrictMath.Max(aX, bX), cX);
            if (wrapsCoordinateSystem)
            {
                // wraps coordinate system
                if (tMinX > maxX && tMaxX < minX)
                {
                    return false;
                }
            }
            else
            {
                if (tMinX > maxX || tMaxX < minX)
                {
                    return false;
                }
            }

            // expensive part
            return Component2D.PointInTriangle(tMinX, tMaxX, tMinY, tMaxY, minX, minY, aX, aY, bX, bY, cX, cY) || EdgeIntersectsQuery(aX, aY, bX, bY) || EdgeIntersectsQuery(bX, bY, cX, cY) || EdgeIntersectsQuery(cX, cY, aX, aY);
        }

        internal virtual bool IntersectsRectangle(int minX, int maxX, int minY, int maxY)
        {
            // simple Y check
            if (this.minY > maxY || this.maxY < minY)
            {
                return false;
            }

            if (this.minX <= maxX)
            {
                // if the triangle's minX is less than the query maxX
                if (wrapsCoordinateSystem || this.maxX >= minX)
                {
                    // intersects if the query box is wrapping (western box) or
                    // the triangle maxX is greater than the query minX
                    return true;
                }
            }

            return wrapsCoordinateSystem;
        }

        internal virtual bool ContainsRectangle(int minX, int maxX, int minY, int maxY)
        {
            return this.minX <= minX && this.maxX >= maxX && this.minY <= minY && this.maxY >= maxY;
        }

        /// <summary>
        /// Checks if the rectangle contains the provided LINE
        /// </summary>
        internal virtual bool ContainsLine(int aX, int aY, int bX, int bY)
        {
            if (aY < minY || bY < minY || aY > maxY || bY > maxY)
            {
                return false;
            }

            if (wrapsCoordinateSystem)
            {
                // wraps coordinate system
                return (aX >= minX && bX >= minX) || (aX <= maxX && bX <= maxX);
            }
            else
            {
                return aX >= minX && bX >= minX && aX <= maxX && bX <= maxX;
            }
        }

        /// <summary>
        /// Checks if the rectangle contains the provided triangle
        /// </summary>
        internal virtual bool ContainsTriangle(int aX, int aY, int bX, int bY, int cX, int cY)
        {
            if (aY < minY || bY < minY || cY < minY || aY > maxY || bY > maxY || cY > maxY)
            {
                return false;
            }

            if (wrapsCoordinateSystem)
            {
                // wraps coordinate system
                return (aX >= minX && bX >= minX && cX >= minX) || (aX <= maxX && bX <= maxX && cX <= maxX);
            }
            else
            {
                return aX >= minX && bX >= minX && cX >= minX && aX <= maxX && bX <= maxX && cX <= maxX;
            }
        }

        /// <summary>
        /// Returns the Within relation to the provided triangle
        /// </summary>
        internal virtual Component2D.WithinRelation WithinLine(int aX, int aY, bool ab, int bX, int bY)
        {
            if (Contains(aX, aY) || Contains(bX, bY))
            {
                return Component2D.WithinRelation.NOTWITHIN;
            }

            if (ab == true && EdgeIntersectsBox(aX, aY, bX, bY, minX, maxX, minY, maxY) == true)
            {
                return Component2D.WithinRelation.NOTWITHIN;
            }

            return Component2D.WithinRelation.DISJOINT;
        }

        /// <summary>
        /// Returns the Within relation to the provided triangle
        /// </summary>
        internal virtual Component2D.WithinRelation WithinTriangle(int aX, int aY, bool ab, int bX, int bY, bool bc, int cX, int cY, bool ca)
        {
            // Points belong to the shape so if points are inside the rectangle then it cannot be within.
            if (Contains(aX, aY) || Contains(bX, bY) || Contains(cX, cY))
            {
                return Component2D.WithinRelation.NOTWITHIN;
            }

            // Bounding boxes disjoint?
            int tMinY = StrictMath.Min(StrictMath.Min(aY, bY), cY);
            int tMaxY = StrictMath.Max(StrictMath.Max(aY, bY), cY);
            // check bounding boxes are disjoint
            if (tMaxY < minY || tMinY > maxY)
            {
                return Component2D.WithinRelation.DISJOINT;
            }

            int tMinX = StrictMath.Min(StrictMath.Min(aX, bX), cX);
            int tMaxX = StrictMath.Max(StrictMath.Max(aX, bX), cX);
            if (wrapsCoordinateSystem)
            {
                // wraps coordinate system
                if (tMinX > maxX && tMaxX < minX)
                {
                    return Component2D.WithinRelation.DISJOINT;
                }
            }
            else
            {
                if (tMinX > maxX || tMaxX < minX)
                {
                    return Component2D.WithinRelation.DISJOINT;
                }
            }

            // If any of the edges intersects an edge belonging to the shape then it cannot be within.
            Component2D.WithinRelation relation = Component2D.WithinRelation.DISJOINT;
            if (EdgeIntersectsBox(aX, aY, bX, bY, minX, maxX, minY, maxY) == true)
            {
                if (ab == true)
                {
                    return Component2D.WithinRelation.NOTWITHIN;
                }
                else
                {
                    relation = Component2D.WithinRelation.CANDIDATE;
                }
            }

            if (EdgeIntersectsBox(bX, bY, cX, cY, minX, maxX, minY, maxY) == true)
            {
                if (bc == true)
                {
                    return Component2D.WithinRelation.NOTWITHIN;
                }
                else
                {
                    relation = Component2D.WithinRelation.CANDIDATE;
                }
            }

            if (EdgeIntersectsBox(cX, cY, aX, aY, minX, maxX, minY, maxY) == true)
            {
                if (ca == true)
                {
                    return Component2D.WithinRelation.NOTWITHIN;
                }
                else
                {
                    relation = Component2D.WithinRelation.CANDIDATE;
                }
            }

            // Check if shape is within the triangle
            if (relation == Component2D.WithinRelation.CANDIDATE || Component2D.PointInTriangle(tMinX, tMaxX, tMinY, tMaxY, minX, minY, aX, aY, bX, bY, cX, cY))
            {
                return Component2D.WithinRelation.CANDIDATE;
            }

            return relation;
        }

        /// <summary>
        /// returns true if the edge (defined by (aX, aY) (bX, bY)) intersects the query
        /// </summary>
        private bool EdgeIntersectsQuery(int aX, int aY, int bX, int bY)
        {
            if (wrapsCoordinateSystem)
            {
                return EdgeIntersectsBox(aX, aY, bX, bY, MIN_LON_ENCODED, this.maxX, this.minY, this.maxY) || EdgeIntersectsBox(aX, aY, bX, bY, this.minX, MAX_LON_ENCODED, this.minY, this.maxY);
            }

            return EdgeIntersectsBox(aX, aY, bX, bY, this.minX, this.maxX, this.minY, this.maxY);
        }

        /// <summary>
        /// returns true if the edge (defined by (aX, aY) (bX, bY)) intersects the box
        /// </summary>
        private static bool EdgeIntersectsBox(int aX, int aY, int bX, int bY, int minX, int maxX, int minY, int maxY)
        {
            if (Math.Max(aX, bX) < minX || Math.Min(aX, bX) > maxX || Math.Min(aY, bY) > maxY || Math.Max(aY, bY) < minY)
            {
                return false;
            }

            return GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, minX, maxY, maxX, maxY) || GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, maxX, maxY, maxX, minY) || GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, maxX, minY, minX, minY) || GeoUtils.LineCrossesLineWithBoundary(aX, aY, bX, bY, minX, minY, minX, maxY); // right
        }
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(GetType().GetSimpleName());
        sb.Append(':');
        if (this.field.Equals(field) == false)
        {
            sb.Append(" field=");
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append("[");
        for (int i = 0; i < geometries.Length; i++)
        {
            sb.Append(geometries[i].ToString());
            sb.Append(',');
        }

        sb.Append(']');
        return sb.ToString();
    }
}
