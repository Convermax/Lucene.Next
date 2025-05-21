using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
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
public class TestLatLonPointShapeDVQueries : BaseLatLonShapeDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Org.Apache.Lucene.Document.Field[] CreateIndexableFields(string field, object shape)
    {
        Point point = (Point)(shape);
        Org.Apache.Lucene.Document.Field[] fields = new Org.Apache.Lucene.Document.Field[1];
        fields[0] = LatLonShape.CreateDocValueField(FIELD_NAME, point.GetLat(), point.GetLon());
        return fields;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonPointShapeQueries.PointValidator(this.ENCODER);
    }

    /// <summary>
    /// test random line queries
    /// </summary>
    protected override void VerifyRandomLineQueries(IndexReader reader, params object[] shapes)
    {
    }

    /// <summary>
    /// test random polygon queries
    /// </summary>
    protected override void VerifyRandomPolygonQueries(IndexReader reader, params object[] shapes)
    {
    }

    /// <summary>
    /// test random point queries
    /// </summary>
    protected override void VerifyRandomPointQueries(IndexReader reader, params object[] shapes)
    {
    }

    /// <summary>
    /// test random distance queries
    /// </summary>
    protected override void VerifyRandomDistanceQueries(IndexReader reader, params object[] shapes)
    {
    }
}