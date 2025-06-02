using static Lucene.Document.ShapeField;
using Lucene.Geo;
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

namespace Lucene.Document;
public class TestLatLonDocValuesPointPointQueries : BaseLatLonDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        Point point = (Point)(o);
        Lucene.Document.Field[] fields = new Lucene.Document.Field[1];
        fields[0] = new LatLonDocValuesField(FIELD_NAME, point.GetLat(), point.GetLon());
        return fields;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonPointShapeQueries.PointValidator(this.ENCODER);
    }

    protected class PointValidator : Validator
    {
        protected PointValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            Point p = (Point)(shape);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinQuery(query, LatLonShape.CreateIndexableFields("dummy", p.GetLat(), p.GetLon())) == Component2D.WithinRelation.CANDIDATE;
            }

            return TestComponentQuery(query, LatLonShape.CreateIndexableFields("dummy", p.GetLat(), p.GetLon()));
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}