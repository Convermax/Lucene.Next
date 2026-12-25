using Lucene.Geo;
using Lucene.Tests.Util;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestXYMultiPolygonShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Polygon;
    }

    protected override XYPolygon[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        XYPolygon[] polygons = new XYPolygon[n];
        for (int i = 0; i < n; i++)
        {
            polygons[i] = (XYPolygon)GetShapeType().NextShape();
        }

        return polygons;
    }

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        XYPolygon[] polygons = (XYPolygon[])o;
        IList<Field> allFields = new List<Field>();
        foreach (XYPolygon polygon in polygons)
        {
            Field[] fields = XYShape.CreateIndexableFields(name, polygon);
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray();
    }

    protected override Validator GetValidator()
    {
        return new MultiPolygonValidator(encoder);
    }

    protected class MultiPolygonValidator : Validator
    {
        internal TestXYPolygonShapeQueries.PolygonValidator Polygonvalidator;
        internal MultiPolygonValidator(Encoder encoder) : base(encoder)
        {
            Polygonvalidator = new TestXYPolygonShapeQueries.PolygonValidator(encoder);
        }

        public override Validator SetRelation(ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            Polygonvalidator.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            XYPolygon[] polygons = (XYPolygon[])shape;
            if (queryRelation == QueryRelation.Contains)
            {
                return TestWithinPolygon(query, polygons);
            }

            foreach (XYPolygon p in polygons)
            {
                bool b = Polygonvalidator.TestComponentQuery(query, p);
                if (b == true && queryRelation == QueryRelation.Intersects)
                {
                    return true;
                }
                else if (b == false && queryRelation == QueryRelation.Disjoint)
                {
                    return false;
                }
                else if (b == false && queryRelation == QueryRelation.Within)
                {
                    return false;
                }
            }

            return queryRelation != QueryRelation.Intersects && queryRelation != QueryRelation.Contains;
        }

        private bool TestWithinPolygon(IComponent2D query, XYPolygon[] polygons)
        {
            IComponent2D.WithinRelation answer = IComponent2D.WithinRelation.Disjoint;
            foreach (XYPolygon p in polygons)
            {
                IComponent2D.WithinRelation relation = Polygonvalidator.TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", p));
                if (relation == IComponent2D.WithinRelation.Notwithin)
                {
                    return false;
                }
                else if (relation == IComponent2D.WithinRelation.Candidate)
                {
                    answer = relation;
                }
            }

            return answer == IComponent2D.WithinRelation.Candidate;
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
