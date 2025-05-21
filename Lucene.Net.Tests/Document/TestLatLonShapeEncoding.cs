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
public class TestLatLonShapeEncoding : BaseShapeEncodingTestCase
{
    protected override int EncodeX(double x)
    {
        return GeoEncodingUtils.EncodeLongitude(x);
    }

    protected override int EncodeY(double y)
    {
        return GeoEncodingUtils.EncodeLatitude(y);
    }

    protected override double DecodeX(int xEncoded)
    {
        return GeoEncodingUtils.DecodeLongitude(xEncoded);
    }

    protected override double DecodeY(int yEncoded)
    {
        return GeoEncodingUtils.DecodeLatitude(yEncoded);
    }

    protected override double NextX()
    {
        return GeoTestUtil.NextLongitude();
    }

    protected override double NextY()
    {
        return GeoTestUtil.NextLatitude();
    }

    protected override Polygon NextPolygon()
    {
        return GeoTestUtil.NextPolygon();
    }

    protected override Component2D CreatePolygon2D(object polygon)
    {
        return LatLonGeometry.Create((Polygon)(polygon));
    }
}