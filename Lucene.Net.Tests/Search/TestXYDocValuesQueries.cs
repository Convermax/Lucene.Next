using Org.Apache.Lucene.Document;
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

namespace Org.Apache.Lucene.Search;
public class TestXYDocValuesQueries : BaseXYPointTestCase
{
    protected override void AddPointToDoc(string field, Org.Apache.Lucene.Document.Document doc, float x, float y)
    {
        doc.Add(new XYDocValuesField(field, x, y));
    }

    protected override Query NewRectQuery(string field, float minX, float maxX, float minY, float maxY)
    {
        return XYDocValuesField.NewSlowBoxQuery(field, minX, maxX, minY, maxY);
    }

    protected override Query NewDistanceQuery(string field, float centerX, float centerY, float radius)
    {
        return XYDocValuesField.NewSlowDistanceQuery(field, centerX, centerY, radius);
    }

    protected override Query NewPolygonQuery(string field, params XYPolygon[] polygons)
    {
        return XYDocValuesField.NewSlowPolygonQuery(field, polygons);
    }

    protected override Query NewGeometryQuery(string field, params XYGeometry[] geometries)
    {
        return XYDocValuesField.NewSlowGeometryQuery(field, geometries);
    }
}