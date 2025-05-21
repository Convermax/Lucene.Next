using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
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
public class TestLatLonDocValuesMultiPointPointQueries : BaseLatLonDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override object NextShape()
    {
        int n = Random().NextInt(4) + 1;
        Point[] points = new Point[n];
        for (int i = 0; i < n; i++)
        {
            points[i] = (Point)(ShapeType.POINT.NextShape());
        }

        return points;
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        Point[] points = (Point[])(o);
        Org.Apache.Lucene.Document.Field[] fields = new Org.Apache.Lucene.Document.Field[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            fields[i] = new LatLonDocValuesField(FIELD_NAME, points[i].GetLat(), points[i].GetLon());
        }

        return fields;
    }

    public override Validator GetValidator()
    {
        return new MultiPointValidator(ENCODER);
    }

    protected class MultiPointValidator : Validator
    {
        internal TestLatLonPointShapeQueries.PointValidator POINTVALIDATOR;
        internal MultiPointValidator(Encoder encoder) : base(encoder)
        {
            POINTVALIDATOR = new TestLatLonPointShapeQueries.PointValidator(encoder);
        }

        public override Validator SetRelation(Org.Apache.Lucene.Document.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            POINTVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            Point[] points = (Point[])(shape);
            foreach (Point p in points)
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