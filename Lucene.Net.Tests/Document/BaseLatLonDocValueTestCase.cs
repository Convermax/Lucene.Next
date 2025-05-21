using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Search;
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
public abstract class BaseLatLonDocValueTestCase : BaseLatLonSpatialTestCase
{
    protected override Query NewRectQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, double minLon, double maxLon, double minLat, double maxLat)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, new Rectangle(minLat, maxLat, minLon, maxLon));
    }

    protected override Query NewLineQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, DummyArrays.Stream(lines).ToArray<Line[]>());
    }

    protected override Query NewPolygonQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, DummyArrays.Stream(polygons).ToArray<Polygon[]>());
    }

    protected override Query NewDistanceQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, object circle)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, (Circle)(circle));
    }

    protected override Query NewPointsQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params object[] points)
    {
        Point[] pointsArray = new Point[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            double[] point = (double[])(points[i]);
            pointsArray[i] = new Point(point[0], point[1]);
        }

        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, pointsArray);
    }
}