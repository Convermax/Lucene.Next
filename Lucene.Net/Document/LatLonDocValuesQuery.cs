using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
internal class LatLonDocValuesQuery : Query
{
    private readonly string field;
    private readonly LatLonGeometry[] geometries;
    private readonly ShapeField.QueryRelation queryRelation;
    private readonly Component2D component2D;
    internal LatLonDocValuesQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (queryRelation == null)
        {
            throw new ArgumentException("queryRelation must not be null");
        }

        if (queryRelation == ShapeField.QueryRelation.WITHIN)
        {
            foreach (LatLonGeometry geometry in geometries)
            {
                if (geometry is Line)
                {
                    // TODO: line queries do not support within relations
                    throw new ArgumentException("LatLonDocValuesPointQuery does not support " + ShapeField.QueryRelation.WITHIN + " queries with line geometries");
                }
            }
        }

        if (queryRelation == ShapeField.QueryRelation.CONTAINS)
        {
            foreach (LatLonGeometry geometry in geometries)
            {
                if ((geometry is Point) == false)
                {
                    throw new ArgumentException("LatLonDocValuesPointQuery does not support " + ShapeField.QueryRelation.CONTAINS + " queries with non-points geometries");
                }
            }
        }

        this.field = field;
        this.geometries = geometries;
        this.queryRelation = queryRelation;
        this.component2D = LatLonGeometry.Create(geometries);
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        if (!this.field.Equals(field))
        {
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append(queryRelation).Append(':');
        sb.Append("geometries(").Append(Arrays.ToString(geometries));
        return sb.Append(")").ToString();
    }

    public override bool Equals(object obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        LatLonDocValuesQuery other = (LatLonDocValuesQuery)(obj);
        return field.Equals(other.field) && queryRelation == other.queryRelation && DummyArrays.Equals(geometries, other.geometries);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + field.GetHashCode();
        h = 31 * h + queryRelation.GetHashCode();
        h = 31 * h + DummyArrays.GetHashCode(geometries);
        return h;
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
        GeoEncodingUtils.Component2DPredicate component2DPredicate = queryRelation == ShapeField.QueryRelation.CONTAINS ? null : GeoEncodingUtils.CreateComponentPredicate(component2D);
        return new AnonymousConstantScoreWeight(this, boost, this, component2DPredicate, boost, scoreMode);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            SortedNumericDocValues values = context.Reader().GetSortedNumericDocValues(this.pclass.field);
            if (values == null)
            {
                return null;
            }

            TwoPhaseIterator iterator;
            switch (this.pclass.queryRelation)
            {
                case INTERSECTS:
                    iterator = Intersects(values, component2DPredicate);
                    break;
                case WITHIN:
                    iterator = Within(values, component2DPredicate);
                    break;
                case DISJOINT:
                    iterator = Disjoint(values, component2DPredicate);
                    break;
                case CONTAINS:
                    iterator = this.pclass.Contains(values, this.pclass.geometries);
                    break;
                default:
                    throw new ArgumentException("Invalid query relationship:[" + this.pclass.queryRelation + "]");
                    break;
            }

            var scorer = new ConstantScoreScorer(boost, scoreMode, iterator);
            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        private readonly Org.Apache.Lucene.Search.Query query;
        private readonly float boost;
        private readonly LatLonDocValuesQuery pclass;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        private readonly float boost;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, LatLonDocValuesQuery pclass, GeoEncodingUtils.Component2DPredicate component2DPredicate, float boost, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.component2DPredicate = component2DPredicate;
            this.boost = boost;
            this.scoreMode = scoreMode;
        }
    }

    private TwoPhaseIterator Intersects(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate)
    {
        return new AnonymousTwoPhaseIterator(values, values, component2DPredicate);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long value = values.NextValue();
                int lat = (int)((value >>> 32));
                int lon = (int)((value & 0xFFFFFFFF));
                if (component2DPredicate.Test(lat, lon))
                {
                    return true;
                }
            }

            return false;
        }

        public override float MatchCost()
        {
            // TODO: what should it be?
            return 1000F;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly SortedNumericDocValues values;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator values, SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate) : base(values)
        {
            this.values = values;
            this.values = values;
            this.component2DPredicate = component2DPredicate;
        }
    }

    private TwoPhaseIterator Within(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate)
    {
        return new AnonymousTwoPhaseIterator1(values, values, component2DPredicate);
    }

    private sealed class AnonymousTwoPhaseIterator1 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long value = values.NextValue();
                int lat = (int)((value >>> 32));
                int lon = (int)((value & 0xFFFFFFFF));
                if (component2DPredicate.Test(lat, lon) == false)
                {
                    return false;
                }
            }

            return true;
        }

        public override float MatchCost()
        {
            // TODO: what should it be?
            return 1000F;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly SortedNumericDocValues values;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        public AnonymousTwoPhaseIterator1(Org.Apache.Lucene.Search.DocIdSetIterator values, SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate) : base(values)
        {
            this.values = values;
            this.values = values;
            this.component2DPredicate = component2DPredicate;
        }
    }

    private TwoPhaseIterator Disjoint(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate)
    {
        return new AnonymousTwoPhaseIterator2(values, values, component2DPredicate);
    }

    private sealed class AnonymousTwoPhaseIterator2 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long value = values.NextValue();
                int lat = (int)((value >>> 32));
                int lon = (int)((value & 0xFFFFFFFF));
                if (component2DPredicate.Test(lat, lon))
                {
                    return false;
                }
            }

            return true;
        }

        public override float MatchCost()
        {
            // TODO: what should it be?
            return 1000F;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly SortedNumericDocValues values;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        public AnonymousTwoPhaseIterator2(Org.Apache.Lucene.Search.DocIdSetIterator values, SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate) : base(values)
        {
            this.values = values;
            this.values = values;
            this.component2DPredicate = component2DPredicate;
        }
    }

    private TwoPhaseIterator Contains(SortedNumericDocValues values, LatLonGeometry[] geometries)
    {
        IList<Component2D> component2Ds = new List(geometries.Length);
        for (int i = 0; i < geometries.Length; i++)
        {
            component2Ds.Add(LatLonGeometry.Create(geometries[i]));
        }

        return new AnonymousTwoPhaseIterator3(values, values, component2Ds);
    }

    private sealed class AnonymousTwoPhaseIterator3 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            Component2D.WithinRelation answer = Component2D.WithinRelation.DISJOINT;
            for (int i = 0, count = values.DocValueCount(); i < count; ++i)
            {
                long value = values.NextValue();
                double lat = GeoEncodingUtils.DecodeLatitude((int)((value >>> 32)));
                double lon = GeoEncodingUtils.DecodeLongitude((int)((value & 0xFFFFFFFF)));
                foreach (Component2D component2D in component2Ds)
                {
                    Component2D.WithinRelation relation = component2D.WithinPoint(lon, lat);
                    if (relation == Component2D.WithinRelation.NOTWITHIN)
                    {
                        return false;
                    }
                    else if (relation != Component2D.WithinRelation.DISJOINT)
                    {
                        answer = relation;
                    }
                }
            }

            return answer == Component2D.WithinRelation.CANDIDATE;
        }

        public override float MatchCost()
        {
            // TODO: what should it be?
            return 1000F;
        }

        private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
        private readonly SortedNumericDocValues values;
        private readonly IList<Component2D> component2Ds;
        public AnonymousTwoPhaseIterator3(Org.Apache.Lucene.Search.DocIdSetIterator values, SortedNumericDocValues values, IList<Component2D> component2Ds) : base(values)
        {
            this.values = values;
            this.values = values;
            this.component2Ds = component2Ds;
        }
    }
}