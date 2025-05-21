using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Tests.Geo;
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
public class TestXYMultiPointShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override XYPoint[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        XYPoint[] points = new XYPoint[n];
        for (int i = 0; i < n; i++)
        {
            points[i] = ShapeTestUtil.NextXYPoint();
        }

        return points;
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        XYPoint[] points = (XYPoint[])(o);
        IList<Org.Apache.Lucene.Document.Field> allFields = new List();
        foreach (XYPoint point in points)
        {
            Org.Apache.Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(name, point.GetX(), point.GetY());
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray(new Org.Apache.Lucene.Document.Field[0]);
    }

    public override Validator GetValidator()
    {
        return new MultiPointValidator(ENCODER);
    }

    protected class MultiPointValidator : Validator
    {
        internal TestXYPointShapeQueries.PointValidator POINTVALIDATOR;
        internal MultiPointValidator(Encoder encoder) : base(encoder)
        {
            POINTVALIDATOR = new TestXYPointShapeQueries.PointValidator(encoder);
        }

        public override Validator SetRelation(Org.Apache.Lucene.Document.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            POINTVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            XYPoint[] points = (XYPoint[])(shape);
            foreach (XYPoint p in points)
            {
                bool b = POINTVALIDATOR.TestComponentQuery(query, p);
                if (b == true && queryRelation == QueryRelation.INTERSECTS)
                {
                    return true;
                }
                else if (b == true && queryRelation == QueryRelation.CONTAINS)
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
    }

    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}