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
public class TestLatLonMultiPolygonShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POLYGON;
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
                Polygon p = (Polygon)(GetShapeType().NextShape());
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

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        Polygon[] polygons = (Polygon[])(o);
        IList<Org.Apache.Lucene.Document.Field> allFields = new List();
        foreach (Polygon polygon in polygons)
        {
            Org.Apache.Lucene.Document.Field[] fields = LatLonShape.CreateIndexableFields(name, polygon);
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
        internal TestLatLonPolygonShapeQueries.PolygonValidator POLYGONVALIDATOR;
        internal MultiPolygonValidator(Encoder encoder) : base(encoder)
        {
            POLYGONVALIDATOR = new TestLatLonPolygonShapeQueries.PolygonValidator(encoder);
        }

        public override Validator SetRelation(Org.Apache.Lucene.Document.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            POLYGONVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            Polygon[] polygons = (Polygon[])(shape);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinPolygon(query, polygons);
            }

            foreach (Polygon p in polygons)
            {
                bool b = POLYGONVALIDATOR.TestComponentQuery(query, p);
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

        private bool TestWithinPolygon(Component2D query, Polygon[] polygons)
        {
            Component2D.WithinRelation answer = Component2D.WithinRelation.DISJOINT;
            foreach (Polygon p in polygons)
            {
                Component2D.WithinRelation relation = POLYGONVALIDATOR.TestWithinPolygon(query, p);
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