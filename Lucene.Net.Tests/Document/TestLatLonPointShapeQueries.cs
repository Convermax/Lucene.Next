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
public class TestLatLonPointShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Line RandomQueryLine(params object[] shapes)
    {
        if (Random().NextInt(100) == 42)
        {
            // we want to ensure some cross, so randomly generate lines that share vertices with the
            // indexed point set
            int maxBound = (int)(Math.Floor(shapes.Length * 0.1D));
            if (maxBound < 2)
            {
                maxBound = shapes.Length;
            }

            double[] lats = new double[RandomNumbers.RandomIntBetween(Random(), 2, maxBound)];
            double[] lons = new double[lats.Length];
            for (int i = 0, j = 0; j < lats.Length && i < shapes.Length; ++i, ++j)
            {
                Point p = (Point)((shapes[i]));
                if (Random().NextBoolean() && p != null)
                {
                    lats[j] = p.GetLat();
                    lons[j] = p.GetLon();
                }
                else
                {
                    lats[j] = GeoTestUtil.NextLatitude();
                    lons[j] = GeoTestUtil.NextLongitude();
                }
            }

            return new Line(lats, lons);
        }

        return NextLine();
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string field, object point)
    {
        Point p = (Point)(point);
        return LatLonShape.CreateIndexableFields(field, p.GetLat(), p.GetLon());
    }

    protected override Validator GetValidator()
    {
        return new PointValidator(this.ENCODER);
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
}