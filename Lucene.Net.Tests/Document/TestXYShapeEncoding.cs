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
public class TestXYShapeEncoding : BaseShapeEncodingTestCase
{
    protected override int EncodeX(double x)
    {
        return XYEncodingUtils.Encode((float)(x));
    }

    protected override int EncodeY(double y)
    {
        return XYEncodingUtils.Encode((float)(y));
    }

    protected override double DecodeX(int xEncoded)
    {
        return XYEncodingUtils.Decode(xEncoded);
    }

    protected override double DecodeY(int yEncoded)
    {
        return XYEncodingUtils.Decode(yEncoded);
    }

    protected override double NextX()
    {
        return ShapeTestUtil.NextFloat(Random());
    }

    protected override double NextY()
    {
        return ShapeTestUtil.NextFloat(Random());
    }

    protected override XYPolygon NextPolygon()
    {
        return ShapeTestUtil.NextPolygon();
    }

    protected override Component2D CreatePolygon2D(object polygon)
    {
        return XYGeometry.Create((XYPolygon)(polygon));
    }

    public virtual void TestRotationChangesOrientation()
    {
        double ay = -3.4028218437925203E+38;
        double ax = 3.4028220466166163E+38;
        double by = 3.4028218437925203E+38;
        double bx = -3.4028218437925203E+38;
        double cy = 3.4028230607370965E+38;
        double cx = -3.4028230607370965E+38;
        VerifyEncoding(ay, ax, by, bx, cy, cx);
    }
}