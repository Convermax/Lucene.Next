using Lucene.Geo;
using Lucene.Tests.Util;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestXYMultiPolygonShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POLYGON;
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
        return new MultiPolygonValidator(ENCODER);
    }

    protected class MultiPolygonValidator : Validator
    {
        internal TestXYPolygonShapeQueries.PolygonValidator POLYGONVALIDATOR;
        internal MultiPolygonValidator(Encoder encoder) : base(encoder)
        {
            POLYGONVALIDATOR = new TestXYPolygonShapeQueries.PolygonValidator(encoder);
        }

        public override Validator SetRelation(ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            POLYGONVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            XYPolygon[] polygons = (XYPolygon[])shape;
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinPolygon(query, polygons);
            }

            foreach (XYPolygon p in polygons)
            {
                bool b = POLYGONVALIDATOR.TestComponentQuery(query, p);
                if (b == true && queryRelation == QueryRelation.INTERSECTS)
                {
                    return true;
                }
                else if (b == false && queryRelation == QueryRelation.DISJOINT)
                {
                    return false;
                }
                else if (b == false && queryRelation == QueryRelation.WITHIN)
                {
                    return false;
                }
            }

            return queryRelation != QueryRelation.INTERSECTS && queryRelation != QueryRelation.CONTAINS;
        }

        private bool TestWithinPolygon(IComponent2D query, XYPolygon[] polygons)
        {
            IComponent2D.WithinRelation answer = IComponent2D.WithinRelation.DISJOINT;
            foreach (XYPolygon p in polygons)
            {
                IComponent2D.WithinRelation relation = POLYGONVALIDATOR.TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", p));
                if (relation == IComponent2D.WithinRelation.NOTWITHIN)
                {
                    return false;
                }
                else if (relation == IComponent2D.WithinRelation.CANDIDATE)
                {
                    answer = relation;
                }
            }

            return answer == IComponent2D.WithinRelation.CANDIDATE;
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
