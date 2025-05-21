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
public class TestLatLonDocValuesQueries : BaseGeoPointTestCase
{
    protected override void AddPointToDoc(string field, Org.Apache.Lucene.Document.Document doc, double lat, double lon)
    {
        doc.Add(new LatLonDocValuesField(field, lat, lon));
    }

    protected override Query NewRectQuery(string field, double minLat, double maxLat, double minLon, double maxLon)
    {
        return LatLonDocValuesField.NewSlowBoxQuery(field, minLat, maxLat, minLon, maxLon);
    }

    protected override Query NewDistanceQuery(string field, double centerLat, double centerLon, double radiusMeters)
    {
        return LatLonDocValuesField.NewSlowDistanceQuery(field, centerLat, centerLon, radiusMeters);
    }

    protected override Query NewPolygonQuery(string field, params Polygon[] polygons)
    {
        return LatLonDocValuesField.NewSlowPolygonQuery(field, polygons);
    }

    protected override Query NewGeometryQuery(string field, params LatLonGeometry[] geometry)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, ShapeField.QueryRelation.INTERSECTS, geometry);
    }

    protected override double QuantizeLat(double latRaw)
    {
        return GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(latRaw));
    }

    protected override double QuantizeLon(double lonRaw)
    {
        return GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(lonRaw));
    }
}