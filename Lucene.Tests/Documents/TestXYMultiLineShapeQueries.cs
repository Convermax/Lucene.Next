using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestXYMultiLineShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Line;
    }

    protected override XYLine[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        XYLine[] lines = new XYLine[n];
        for (int i = 0; i < n; i++)
        {
            lines[i] = NextLine();
        }

        return lines;
    }

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        XYLine[] lines = (XYLine[])o;
        IList<Field> allFields = new List<Field>();
        foreach (XYLine line in lines)
        {
            Field[] fields = XYShape.CreateIndexableFields(name, line);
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
        internal TestXYLineShapeQueries.LineValidator Linevalidator;
        internal MultiLineValidator(Encoder encoder) : base(encoder)
        {
            Linevalidator = new TestXYLineShapeQueries.LineValidator(encoder);
        }

        public override Validator SetRelation(ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            Linevalidator.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            XYLine[] lines = (XYLine[])shape;
            foreach (XYLine l in lines)
            {
                bool b = Linevalidator.TestComponentQuery(query, l);
                if (b == true && queryRelation == ShapeField.QueryRelation.Intersects)
                {
                    return true;
                }
                else if (b == true && queryRelation == QueryRelation.Contains)
                {
                    return true;
                }
                else if (b == false && queryRelation == ShapeField.QueryRelation.Disjoint)
                {
                    return false;
                }
                else if (b == false && queryRelation == ShapeField.QueryRelation.Within)
                {
                    return false;
                }
            }

            return queryRelation != ShapeField.QueryRelation.Intersects && queryRelation != QueryRelation.Contains;
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
