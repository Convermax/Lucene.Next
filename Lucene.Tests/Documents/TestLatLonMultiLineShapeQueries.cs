using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonMultiLineShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Line;
    }

    protected override Line[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        Line[] lines = new Line[n];
        for (int i = 0; i < n; i++)
        {
            lines[i] = NextLine();
        }

        return lines;
    }

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        Line[] lines = (Line[])o;
        IList<Field> allFields = new List<Field>();
        foreach (Line line in lines)
        {
            Field[] fields = LatLonShape.CreateIndexableFields(name, line);
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray();
    }

    protected override Validator GetValidator()
    {
        return new MultiLineValidator(encoder);
    }

    protected class MultiLineValidator : Validator
    {
        internal TestLatLonLineShapeQueries.LineValidator Linevalidator;
        internal MultiLineValidator(Encoder encoder) : base(encoder)
        {
            Linevalidator = new TestLatLonLineShapeQueries.LineValidator(encoder);
        }

        public override Validator SetRelation(ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            Linevalidator.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            Line[] lines = (Line[])shape;
            foreach (Line l in lines)
            {
                bool b = Linevalidator.TestComponentQuery(query, l);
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
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
