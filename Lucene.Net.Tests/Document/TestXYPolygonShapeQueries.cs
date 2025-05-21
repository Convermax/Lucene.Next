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
public class TestXYPolygonShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POLYGON;
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string field, object polygon)
    {
        return XYShape.CreateIndexableFields(field, (XYPolygon)(polygon));
    }

    protected override Validator GetValidator()
    {
        return new PolygonValidator(this.ENCODER);
    }

    protected class PolygonValidator : Validator
    {
        protected PolygonValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(Component2D query, object o)
        {
            XYPolygon polygon = (XYPolygon)(o);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", polygon)) == Component2D.WithinRelation.CANDIDATE;
            }

            return TestComponentQuery(query, XYShape.CreateIndexableFields("dummy", polygon));
        }
    }

    public override void TestRandomBig()
    {
        DoTestRandom(25000);
    }
}