using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Documents.ShapeField;
using static Lucene.Index.PointValues;

namespace Lucene.Documents;

/// <summary>
/// Base query class for ShapeDocValues queries. Concrete implementations include: <see cref="LatLonShapeDocValuesQuery"/> and <see cref="XYShapeDocValuesQuery"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal abstract class BaseShapeDocValuesQuery : SpatialQuery
{
    internal BaseShapeDocValuesQuery(string field, ShapeField.QueryRelation queryRelation, params Geometry[] geometries) : base(field, ValidateRelation(queryRelation), geometries)
    {
    }

    private static ShapeField.QueryRelation ValidateRelation(ShapeField.QueryRelation queryRelation)
    {
        if (queryRelation == QueryRelation.CONTAINS)
        {
            throw new ArgumentException("ShapeDocValuesBoundingBoxQuery does not yet support CONTAINS queries");
        }

        return queryRelation;
    }

    protected abstract ShapeDocValues GetShapeDocValues(BytesRef binaryValue);
    protected override ScorerSupplier GetScorerSupplier(LeafReader reader, SpatialVisitor spatialVisitor, ScoreMode scoreMode, float boost, float score)
    {
        BinaryDocValues values = reader.GetBinaryDocValues(field);
        if (values == null)
        {
            return null;
        }

        FieldInfo fieldInfo = reader.GetFieldInfos().FieldInfo(field);
        if (fieldInfo == null)
        {
            // No docs in this segment indexed this field at all
            return null;
        }

        TwoPhaseIterator iterator = new AnonymousTwoPhaseIterator(this, values);
        return new AnonymousScorerSupplier(boost, scoreMode, iterator, reader);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.pclass.Match(this.pclass.GetShapeDocValues(values.BinaryValue()));
        }

        public override float MatchCost()
        {
            return this.pclass.MatchCost();
        }

        private readonly BaseShapeDocValuesQuery pclass;
        private readonly BinaryDocValues values;
        public AnonymousTwoPhaseIterator(BaseShapeDocValuesQuery pclass, BinaryDocValues values) : base(values)
        {
            this.pclass = pclass;
            this.values = values;
        }
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return new ConstantScoreScorer(boost, scoreMode, iterator);
        }

        public override long Cost()
        {
            return reader.MaxDoc();
        }

        private readonly float boost;
        private readonly ScoreMode scoreMode;
        private readonly TwoPhaseIterator iterator;
        private readonly LeafReader reader;
        public AnonymousScorerSupplier(float boost, ScoreMode scoreMode, TwoPhaseIterator iterator, LeafReader reader)
        {
            this.boost = boost;
            this.scoreMode = scoreMode;
            this.iterator = iterator;
            this.reader = reader;
        }
    }

    /// <summary>
    /// matches the doc value to the query; overridable to provide custom query logic
    /// </summary>
    protected virtual bool Match(ShapeDocValues shapeDocValues)
    {
        bool result = MatchesComponent(shapeDocValues, queryRelation, queryComponent2D);
        if (queryRelation == QueryRelation.DISJOINT)
        {
            return result == false;
        }

        return result;
    }

    /// <summary>
    /// compute the cost of the query; overridable
    /// </summary>
    protected virtual float MatchCost()
    {
        // multiply comparisons (estimated 60) by number of terms (averaged at 100)
        // todo: revisit
        return 60 * 100;
    }

    protected virtual bool MatchesComponent(ShapeDocValues dv, ShapeField.QueryRelation queryRelation, IComponent2D component)
    {
        PointValues.Relation r = dv.Relate(component);
        if (r != Relation.CELL_OUTSIDE_QUERY)
        {
            if (queryRelation == ShapeField.QueryRelation.WITHIN)
            {
                return r == Relation.CELL_INSIDE_QUERY;
            }

            return true;
        }

        return false;
    }
}
