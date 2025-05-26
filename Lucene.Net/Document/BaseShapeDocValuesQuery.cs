using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Document;
internal abstract class BaseShapeDocValuesQuery : SpatialQuery
{
    internal BaseShapeDocValuesQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params Geometry[] geometries) : base(field, ValidateRelation(queryRelation), geometries)
    {
    }

    private static Org.Apache.Lucene.Document.ShapeField.QueryRelation ValidateRelation(Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation)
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

        TwoPhaseIterator iterator = new AnonymousTwoPhaseIterator(values, this, values);
        return new AnonymousScorerSupplier(boost, scoreMode, iterator, reader);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.pclass.Match(GetShapeDocValues(values.BinaryValue()));
        }

        public override float MatchCost()
        {
            return this.MatchCost();
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly BaseShapeDocValuesQuery pclass;
        private readonly BinaryDocValues values;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator values, BaseShapeDocValuesQuery pclass, BinaryDocValues values) : base(values)
        {
            this.values = values;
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
    /// compute the cost of the query; overrideable
    /// </summary>
    protected virtual float MatchCost()
    {
        // multiply comparisons (estimated 60) by number of terms (averaged at 100)
        // todo: revisit
        return 60 * 100;
    }

    protected virtual bool MatchesComponent(ShapeDocValues dv, ShapeField.QueryRelation queryRelation, Component2D component)
    {
        Org.Apache.Lucene.Index.PointValues.Relation r = dv.Relate(component);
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