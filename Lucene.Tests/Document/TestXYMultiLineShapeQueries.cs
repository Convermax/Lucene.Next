using J2N;
using Lucene.Geo;
using static Lucene.Document.ShapeField;

namespace Lucene.Document;

public class TestXYMultiLineShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.LINE;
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

    protected override Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        XYLine[] lines = (XYLine[])(o);
        IList<Lucene.Document.Field> allFields = new List<Lucene.Document.Field>();
        foreach (XYLine line in lines)
        {
            Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(name, line);
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray();
    }

    protected override Validator GetValidator()
    {
        return new MultiLineValidator(ENCODER);
    }

    protected class MultiLineValidator : Validator
    {
        internal TestXYLineShapeQueries.LineValidator LINEVALIDATOR;
        internal MultiLineValidator(Encoder encoder) : base(encoder)
        {
            LINEVALIDATOR = new TestXYLineShapeQueries.LineValidator(encoder);
        }

        public override Validator SetRelation(Lucene.Document.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            LINEVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            XYLine[] lines = (XYLine[])(shape);
            foreach (XYLine l in lines)
            {
                bool b = LINEVALIDATOR.TestComponentQuery(query, l);
                if (b == true && queryRelation == ShapeField.QueryRelation.INTERSECTS)
                {
                    return true;
                }
                else if (b == true && queryRelation == QueryRelation.CONTAINS)
                {
                    return true;
                }
                else if (b == false && queryRelation == ShapeField.QueryRelation.DISJOINT)
                {
                    return false;
                }
                else if (b == false && queryRelation == ShapeField.QueryRelation.WITHIN)
                {
                    return false;
                }
            }

            return queryRelation != ShapeField.QueryRelation.INTERSECTS && queryRelation != QueryRelation.CONTAINS;
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
