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
public class TestXYPointShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override XYLine RandomQueryLine(params object[] shapes)
    {
        Random random = Random();
        if (random.NextInt(100) == 42)
        {
            // we want to ensure some cross, so randomly generate lines that share vertices with the
            // indexed point set
            int maxBound = (int)(Math.Floor(shapes.Length * 0.1D));
            if (maxBound < 2)
            {
                maxBound = shapes.Length;
            }

            float[] x = new float[RandomNumbers.RandomIntBetween(random, 2, maxBound)];
            float[] y = new float[x.Length];
            for (int i = 0, j = 0; j < x.Length && i < shapes.Length; ++i, ++j)
            {
                XYPoint p = (XYPoint)((shapes[i]));
                if (random.NextBoolean() && p != null)
                {
                    x[j] = p.GetX();
                    y[j] = p.GetY();
                }
                else
                {
                    x[j] = ShapeTestUtil.NextFloat(random);
                    y[j] = ShapeTestUtil.NextFloat(random);
                }
            }

            return new XYLine(x, y);
        }

        return NextLine();
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string field, object point)
    {
        XYPoint p = (XYPoint)(point);
        return XYShape.CreateIndexableFields(field, p.GetX(), p.GetY());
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
            XYPoint point = (XYPoint)(shape);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", point.GetX(), point.GetY())) == Component2D.WithinRelation.CANDIDATE;
            }

            return TestComponentQuery(query, XYShape.CreateIndexableFields("dummy", point.GetX(), point.GetY()));
        }
    }
}