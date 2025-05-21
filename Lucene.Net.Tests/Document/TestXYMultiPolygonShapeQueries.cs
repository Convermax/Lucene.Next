using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Tests.Util;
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
            polygons[i] = (XYPolygon)(GetShapeType().NextShape());
        }

        return polygons;
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        XYPolygon[] polygons = (XYPolygon[])(o);
        IList<Org.Apache.Lucene.Document.Field> allFields = new List();
        foreach (XYPolygon polygon in polygons)
        {
            Org.Apache.Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(name, polygon);
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray(new Org.Apache.Lucene.Document.Field[0]);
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

        public override Validator SetRelation(Org.Apache.Lucene.Document.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            POLYGONVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            XYPolygon[] polygons = (XYPolygon[])(shape);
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

        private bool TestWithinPolygon(Component2D query, XYPolygon[] polygons)
        {
            Component2D.WithinRelation answer = Component2D.WithinRelation.DISJOINT;
            foreach (XYPolygon p in polygons)
            {
                Component2D.WithinRelation relation = POLYGONVALIDATOR.TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", p));
                if (relation == Component2D.WithinRelation.NOTWITHIN)
                {
                    return false;
                }
                else if (relation == Component2D.WithinRelation.CANDIDATE)
                {
                    answer = relation;
                }
            }

            return answer == Component2D.WithinRelation.CANDIDATE;
        }
    }

    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}