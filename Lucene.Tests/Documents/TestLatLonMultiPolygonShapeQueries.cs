using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonMultiPolygonShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Polygon;
    }

    protected override Polygon[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        Polygon[] polygons = new Polygon[n];
        for (int i = 0; i < n; i++)
        {
            int repetitions = 0;
            while (true)
            {
                Polygon p = (Polygon)GetShapeType().NextShape();
                // polygons are disjoint so CONTAINS works. Note that if we intersect
                // any shape then contains return false.
                if (IsDisjoint(polygons, p))
                {
                    polygons[i] = p;
                    break;
                }

                repetitions++;
                if (repetitions > 50)
                {
                    // try again
                    return NextShape();
                }
            }
        }

        return polygons;
    }

    private bool IsDisjoint(Polygon[] polygons, Polygon check)
    {
        // we use bounding boxes so we do not get intersecting polygons.
        foreach (Polygon polygon in polygons)
        {
            if (polygon != null)
            {
                if (GetEncoder().QuantizeY(polygon.minLat) > GetEncoder().QuantizeY(check.maxLat) || GetEncoder().QuantizeY(polygon.maxLat) < GetEncoder().QuantizeY(check.minLat) || GetEncoder().QuantizeX(polygon.minLon) > GetEncoder().QuantizeX(check.maxLon) || GetEncoder().QuantizeX(polygon.maxLon) < GetEncoder().QuantizeX(check.minLon))
                {
                    continue;
                }

                return false;
            }
        }

        return true;
    }

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        Polygon[] polygons = (Polygon[])o;
        IList<Field> allFields = new List<Field>();
        foreach (Polygon polygon in polygons)
        {
            Field[] fields = LatLonShape.CreateIndexableFields(name, polygon);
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
        internal TestLatLonPolygonShapeQueries.PolygonValidator Polygonvalidator;
        internal MultiPolygonValidator(Encoder encoder) : base(encoder)
        {
            Polygonvalidator = new TestLatLonPolygonShapeQueries.PolygonValidator(encoder);
        }

        public override Validator SetRelation(ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            Polygonvalidator.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            Polygon[] polygons = (Polygon[])shape;
            if (queryRelation == QueryRelation.Contains)
            {
                return TestWithinPolygon(query, polygons);
            }

            foreach (Polygon p in polygons)
            {
                bool b = Polygonvalidator.TestComponentQuery(query, p);
                if (b == true && queryRelation == QueryRelation.Intersects)
                {
                    return true;
                }
                else if (b == true && queryRelation == QueryRelation.Contains)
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

        private bool TestWithinPolygon(IComponent2D query, Polygon[] polygons)
        {
            IComponent2D.WithinRelation answer = IComponent2D.WithinRelation.Disjoint;
            foreach (Polygon p in polygons)
            {
                IComponent2D.WithinRelation relation = Polygonvalidator.TestWithinPolygon(query, p);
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
