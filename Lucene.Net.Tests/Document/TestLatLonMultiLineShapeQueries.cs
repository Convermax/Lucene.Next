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
public class TestLatLonMultiLineShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.LINE;
    }

    protected override Line[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        Line[] lines = new Line[n];
        for (int i = 0; i < n; i++)
        {
            lines[i] = NextLine();
        }

        return lines;
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        Line[] lines = (Line[])(o);
        IList<Org.Apache.Lucene.Document.Field> allFields = new List();
        foreach (Line line in lines)
        {
            Org.Apache.Lucene.Document.Field[] fields = LatLonShape.CreateIndexableFields(name, line);
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray(new Org.Apache.Lucene.Document.Field[0]);
    }

    public override Validator GetValidator()
    {
        return new MultiLineValidator(ENCODER);
    }

    protected class MultiLineValidator : Validator
    {
        internal TestLatLonLineShapeQueries.LineValidator LINEVALIDATOR;
        internal MultiLineValidator(Encoder encoder) : base(encoder)
        {
            LINEVALIDATOR = new TestLatLonLineShapeQueries.LineValidator(encoder);
        }

        public override Validator SetRelation(Org.Apache.Lucene.Document.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            LINEVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            Line[] lines = (Line[])(shape);
            foreach (Line l in lines)
            {
                bool b = LINEVALIDATOR.TestComponentQuery(query, l);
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