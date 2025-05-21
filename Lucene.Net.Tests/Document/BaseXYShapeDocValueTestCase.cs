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
public abstract class BaseXYShapeDocValueTestCase : BaseXYShapeTestCase
{
    protected override ShapeField.QueryRelation[] GetSupportedQueryRelations()
    {
        return new ShapeField.QueryRelation[]
        {
            ShapeField.QueryRelation.INTERSECTS,
            ShapeField.QueryRelation.WITHIN,
            ShapeField.QueryRelation.DISJOINT
        };
    }

    protected override Query NewRectQuery(string field, ShapeField.QueryRelation queryRelation, double minX, double maxX, double minY, double maxY)
    {
        return XYShape.NewSlowDocValuesBoxQuery(field, queryRelation, (float)(minX), (float)(maxX), (float)(minY), (float)(maxY));
    }

    protected override Query NewLineQuery(string field, ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return ShapeDocValuesField.NewGeometryQuery(field, queryRelation, (object)(Arrays.Stream(lines).ToArray<XYLine[]>()));
    }

    protected override Query NewPolygonQuery(string field, ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return ShapeDocValuesField.NewGeometryQuery(field, queryRelation, (object)(Arrays.Stream(polygons).ToArray<XYPolygon[]>()));
    }

    protected override Query NewPointsQuery(string field, ShapeField.QueryRelation queryRelation, params object[] points)
    {
        return ShapeDocValuesField.NewGeometryQuery(field, queryRelation, (object)(Arrays.Stream(points).ToArray<float[][]>()));
    }

    protected override Query NewDistanceQuery(string field, ShapeField.QueryRelation queryRelation, object circle)
    {
        return LatLonShape.NewDistanceQuery(field, queryRelation, (Circle)(circle));
    }
}