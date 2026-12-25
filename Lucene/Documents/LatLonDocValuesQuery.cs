using System.Text;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Finds all previously indexed geo points that comply the given <see cref="Lucene.Documents.ShapeField.QueryRelation"/>
/// with the specified array of <see cref="LatLonGeometry"/>.
/// </para>
/// <para>
/// The field must be indexed using <see cref="LatLonDocValuesField"/> added per document.
/// </para>
/// </summary>
internal class LatLonDocValuesQuery : Query
{
    private readonly string field;
    private readonly LatLonGeometry[] geometries;
    private readonly ShapeField.QueryRelation queryRelation;
    private readonly IComponent2D component2D;
    internal LatLonDocValuesQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries)
    {
        if (field == null)
        {
            throw new ArgumentException("field must not be null");
        }

        if (queryRelation == ShapeField.QueryRelation.Within)
        {
            foreach (LatLonGeometry geometry in geometries)
            {
                if (geometry is Line)
                {
                    // TODO: line queries do not support within relations
                    throw new ArgumentException("LatLonDocValuesPointQuery does not support " + ShapeField.QueryRelation.Within.Name() + " queries with line geometries");
                }
            }
        }

        if (queryRelation == ShapeField.QueryRelation.Contains)
        {
            foreach (LatLonGeometry geometry in geometries)
            {
                if ((geometry is Point) == false)
                {
                    throw new ArgumentException("LatLonDocValuesPointQuery does not support " + ShapeField.QueryRelation.Contains.Name() + " queries with non-points geometries");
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

        sb.Append(queryRelation.Name()).Append(':');
        sb.Append("geometries(").Append(Arrays.ToString(geometries));
        return sb.Append(")").ToString();
    }

    public override bool Equals(Query obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        LatLonDocValuesQuery other = (LatLonDocValuesQuery)obj;
        return field.Equals(other.field) && queryRelation == other.queryRelation && Arrays.Equals(geometries, other.geometries);
    }

    public override int GetHashCode()
    {
        int h = ClassHash;
        h = 31 * h + field.GetHashCode();
        h = 31 * h + queryRelation.GetHashCode();
        h = 31 * h + Arrays.GetHashCode(geometries);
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
        GeoEncodingUtils.Component2DPredicate component2DPredicate = queryRelation == ShapeField.QueryRelation.Contains ? null : GeoEncodingUtils.CreateComponentPredicate(component2D);
        return new AnonymousConstantScoreWeight(this, boost, this, component2DPredicate, scoreMode);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            SortedNumericDocValues values = context.Reader.GetSortedNumericDocValues(this.pclass.field);
            if (values == null)
            {
                return null;
            }

            TwoPhaseIterator iterator;
            switch (this.pclass.queryRelation)
            {
                case ShapeField.QueryRelation.Intersects:
                    iterator = this.pclass.Intersects(values, component2DPredicate);
                    break;
                case ShapeField.QueryRelation.Within:
                    iterator = this.pclass.Within(values, component2DPredicate);
                    break;
                case ShapeField.QueryRelation.Disjoint:
                    iterator = this.pclass.Disjoint(values, component2DPredicate);
                    break;
                case ShapeField.QueryRelation.Contains:
                    iterator = this.pclass.Contains(values, this.pclass.geometries);
                    break;
                default:
                    throw new ArgumentException("Invalid query relationship:[" + this.pclass.queryRelation.Name() + "]");
            }

            return ConstantScoreScorerSupplier.FromIterator(TwoPhaseIterator.AsDocIdSetIterator(iterator), boost, scoreMode, context.Reader.MaxDoc);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, this.pclass.field);
        }

        private readonly float boost;
        private readonly LatLonDocValuesQuery pclass;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Query query, float boost, LatLonDocValuesQuery pclass, GeoEncodingUtils.Component2DPredicate component2DPredicate, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.pclass = pclass;
            this.component2DPredicate = component2DPredicate;
            this.scoreMode = scoreMode;
        }
    }

    private TwoPhaseIterator Intersects(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate)
    {
        return new AnonymousTwoPhaseIterator(values, component2DPredicate);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount; i < count; ++i)
            {
                long value = values.NextValue();
                int lat = (int)(value >>> 32);
                int lon = (int)(value & 0xFFFFFFFF);
                if (component2DPredicate.Test(lat, lon))
                {
                    return true;
                }
            }

            return false;
        }

        public override float MatchCost
        {
            get
            {
                // TODO: what should it be?
                return 1000F;
            }
        }

        private readonly SortedNumericDocValues values;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        public AnonymousTwoPhaseIterator(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate) : base(values)
        {
            this.values = values;
            this.component2DPredicate = component2DPredicate;
        }
    }

    private TwoPhaseIterator Within(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate)
    {
        return new AnonymousTwoPhaseIterator1(values, component2DPredicate);
    }

    private sealed class AnonymousTwoPhaseIterator1 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount; i < count; ++i)
            {
                long value = values.NextValue();
                int lat = (int)(value >>> 32);
                int lon = (int)(value & 0xFFFFFFFF);
                if (component2DPredicate.Test(lat, lon) == false)
                {
                    return false;
                }
            }

            return true;
        }

        public override float MatchCost
        {
            get
            {
                // TODO: what should it be?
                return 1000F;
            }
        }

        private readonly SortedNumericDocValues values;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        public AnonymousTwoPhaseIterator1(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate) : base(values)
        {
            this.values = values;
            this.component2DPredicate = component2DPredicate;
        }
    }

    private TwoPhaseIterator Disjoint(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate)
    {
        return new AnonymousTwoPhaseIterator2(values, component2DPredicate);
    }

    private sealed class AnonymousTwoPhaseIterator2 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            for (int i = 0, count = values.DocValueCount; i < count; ++i)
            {
                long value = values.NextValue();
                int lat = (int)(value >>> 32);
                int lon = (int)(value & 0xFFFFFFFF);
                if (component2DPredicate.Test(lat, lon))
                {
                    return false;
                }
            }

            return true;
        }

        public override float MatchCost
        {
            get
            {
                // TODO: what should it be?
                return 1000F;
            }
        }

        private readonly SortedNumericDocValues values;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        public AnonymousTwoPhaseIterator2(SortedNumericDocValues values, GeoEncodingUtils.Component2DPredicate component2DPredicate) : base(values)
        {
            this.values = values;
            this.component2DPredicate = component2DPredicate;
        }
    }

    private TwoPhaseIterator Contains(SortedNumericDocValues values, LatLonGeometry[] geometries)
    {
        IList<IComponent2D> component2Ds = new List<IComponent2D>(geometries.Length);
        for (int i = 0; i < geometries.Length; i++)
        {
            component2Ds.Add(LatLonGeometry.Create(geometries[i]));
        }

        return new AnonymousTwoPhaseIterator3(values, component2Ds);
    }

    private sealed class AnonymousTwoPhaseIterator3 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            IComponent2D.WithinRelation answer = IComponent2D.WithinRelation.Disjoint;
            for (int i = 0, count = values.DocValueCount; i < count; ++i)
            {
                long value = values.NextValue();
                double lat = GeoEncodingUtils.DecodeLatitude((int)(value >>> 32));
                double lon = GeoEncodingUtils.DecodeLongitude((int)(value & 0xFFFFFFFF));
                foreach (IComponent2D component2D in component2Ds)
                {
                    IComponent2D.WithinRelation relation = component2D.WithinPoint(lon, lat);
                    if (relation == IComponent2D.WithinRelation.Notwithin)
                    {
                        return false;
                    }
                    else if (relation != IComponent2D.WithinRelation.Disjoint)
                    {
                        answer = relation;
                    }
                }
            }

            return answer == IComponent2D.WithinRelation.Candidate;
        }

        public override float MatchCost
        {
            get
            {
                // TODO: what should it be?
                return 1000F;
            }
        }

        private readonly SortedNumericDocValues values;
        private readonly IList<IComponent2D> component2Ds;
        public AnonymousTwoPhaseIterator3(SortedNumericDocValues values, IList<IComponent2D> component2Ds) : base(values)
        {
            this.values = values;
            this.component2Ds = component2Ds;
        }
    }
}
