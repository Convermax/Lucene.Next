using Lucene.Geo;
using Lucene.Tests.Util;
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
using static Org.Apache.Lucene.Document.ShapeField.DecodedTriangle.TYPE;

namespace Lucene.Document;
public abstract class BaseShapeEncodingTestCase : LuceneTestCase
{
    protected abstract int EncodeX(double x);
    protected abstract double DecodeX(int x);
    protected abstract int EncodeY(double y);
    protected abstract double DecodeY(int y);
    protected abstract double NextX();
    protected abstract double NextY();
    protected abstract object NextPolygon();
    protected abstract Component2D CreatePolygon2D(object polygon);
    // One shared point with MBR -> MinY, MinX
    public virtual void TestPolygonEncodingMinLatMinLon()
    {
        double ay = 0.0;
        double ax = 0.0;
        double by = 1.0;
        double blon = 2.0;
        double cy = 2.0;
        double cx = 1.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(blon);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // One shared point with MBR -> MinLat, MaxLon
    public virtual void TestPolygonEncodingMinLatMaxLon()
    {
        double ay = 1.0;
        double ax = 0.0;
        double by = 0.0;
        double blon = 2.0;
        double cy = 2.0;
        double cx = 1.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(blon);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // One shared point with MBR -> MaxLat, MaxLon
    public virtual void TestPolygonEncodingMaxLatMaxLon()
    {
        double ay = 1.0;
        double ax = 0.0;
        double by = 2.0;
        double blon = 2.0;
        double cy = 0.0;
        double cx = 1.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(cy);
        int bxEnc = EncodeX(cx);
        int cyEnc = EncodeY(by);
        int cxEnc = EncodeX(blon);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // One shared point with MBR -> MaxLat, MinLon
    public virtual void TestPolygonEncodingMaxLatMinLon()
    {
        double ay = 2.0;
        double ax = 0.0;
        double by = 1.0;
        double blon = 2.0;
        double cy = 0.0;
        double cx = 1.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(cy);
        int bxEnc = EncodeX(cx);
        int cyEnc = EncodeY(by);
        int cxEnc = EncodeX(blon);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // Two shared point with MBR -> [MinLat, MinLon], [MaxLat, MaxLon], third point below
    public virtual void TestPolygonEncodingMinLatMinLonMaxLatMaxLonBelow()
    {
        double ay = 0.0;
        double ax = 0.0;
        double by = 0.25;
        double blon = 0.75;
        double cy = 2.0;
        double cx = 2.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(blon);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // Two shared point with MBR -> [MinLat, MinLon], [MaxLat, MaxLon], third point above
    public virtual void TestPolygonEncodingMinLatMinLonMaxLatMaxLonAbove()
    {
        double ay = 0.0;
        double ax = 0.0;
        double by = 2.0;
        double bx = 2.0;
        double cy = 1.75;
        double cx = 1.25;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(bx);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // Two shared point with MBR -> [MinLat, MaxLon], [MaxLat, MinLon], third point below
    public virtual void TestPolygonEncodingMinLatMaxLonMaxLatMinLonBelow()
    {
        double ay = 8.0;
        double ax = 6.0;
        double by = 6.25;
        double bx = 6.75;
        double cy = 6.0;
        double cx = 8.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(bx);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // Two shared point with MBR -> [MinLat, MaxLon], [MaxLat, MinLon], third point above
    public virtual void TestPolygonEncodingMinLatMaxLonMaxLatMinLonAbove()
    {
        double ay = 2.0;
        double ax = 0.0;
        double by = 0.0;
        double bx = 2.0;
        double cy = 1.75;
        double cx = 1.25;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(bx);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // all points shared with MBR
    public virtual void TestPolygonEncodingAllSharedAbove()
    {
        double ay = 0.0;
        double ax = 0.0;
        double by = 0.0;
        double bx = 2.0;
        double cy = 2.0;
        double cx = 2.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(bx);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        VerifyEncodingPermutations(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // all points shared with MBR
    public virtual void TestPolygonEncodingAllSharedBelow()
    {
        double ay = 2.0;
        double ax = 0.0;
        double by = 0.0;
        double bx = 0.0;
        double cy = 2.0;
        double cx = 2.0;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(bx);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, cyEnc);
        AssertEquals(encoded.cX, cxEnc);
    }

    // [a,b,c] == [c,a,b] == [b,c,a] == [c,b,a] == [b,a,c] == [a,c,b]
    public virtual void VerifyEncodingPermutations(int ayEnc, int axEnc, int byEnc, int bxEnc, int cyEnc, int cxEnc)
    {
        // this is only valid when points are not co-planar
        AssertTrue(GeoUtils.Orient(ayEnc, axEnc, byEnc, bxEnc, cyEnc, cxEnc) != 0);
        byte[] b = new byte[7 * ShapeField.BYTES];
        // [a,b,c]
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, false);
        ShapeField.DecodedTriangle encodedABC = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encodedABC);
        // [c,a,b]
        ShapeField.EncodeTriangle(b, cyEnc, cxEnc, false, ayEnc, axEnc, true, byEnc, bxEnc, true);
        ShapeField.DecodedTriangle encodedCAB = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encodedCAB);
        AssertEquals(encodedABC, encodedCAB);
        // [b,c,a]
        ShapeField.EncodeTriangle(b, byEnc, bxEnc, true, cyEnc, cxEnc, false, ayEnc, axEnc, true);
        ShapeField.DecodedTriangle encodedBCA = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encodedBCA);
        AssertEquals(encodedABC, encodedBCA);
        // [c,b,a]
        ShapeField.EncodeTriangle(b, cyEnc, cxEnc, true, byEnc, bxEnc, true, ayEnc, axEnc, false);
        ShapeField.DecodedTriangle encodedCBA = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encodedCBA);
        AssertEquals(encodedABC, encodedCBA);
        // [b,a,c]
        ShapeField.EncodeTriangle(b, byEnc, bxEnc, true, ayEnc, axEnc, false, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encodedBAC = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encodedBAC);
        AssertEquals(encodedABC, encodedBAC);
        // [a,c,b]
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, false, cyEnc, cxEnc, true, byEnc, bxEnc, true);
        ShapeField.DecodedTriangle encodedACB = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encodedACB);
        AssertEquals(encodedABC, encodedACB);
    }

    public virtual void TestPointEncoding()
    {
        double lat = 45.0;
        double lon = 45.0;
        int latEnc = EncodeY(lat);
        int lonEnc = EncodeX(lon);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, latEnc, lonEnc, true, latEnc, lonEnc, true, latEnc, lonEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, latEnc);
        AssertEquals(encoded.aX, lonEnc);
        AssertEquals(encoded.bY, latEnc);
        AssertEquals(encoded.bX, lonEnc);
        AssertEquals(encoded.cY, latEnc);
        AssertEquals(encoded.cX, lonEnc);
    }

    public virtual void TestLineEncodingSameLat()
    {
        double lat = 2.0;
        double ax = 0.0;
        double bx = 2.0;
        int latEnc = EncodeY(lat);
        int axEnc = EncodeX(ax);
        int bxEnc = EncodeX(bx);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, latEnc, axEnc, true, latEnc, bxEnc, true, latEnc, axEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, latEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, latEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, latEnc);
        AssertEquals(encoded.cX, axEnc);
        ShapeField.EncodeTriangle(b, latEnc, axEnc, true, latEnc, axEnc, true, latEnc, bxEnc, true);
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, latEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, latEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, latEnc);
        AssertEquals(encoded.cX, axEnc);
        ShapeField.EncodeTriangle(b, latEnc, bxEnc, true, latEnc, axEnc, true, latEnc, axEnc, true);
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, latEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, latEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, latEnc);
        AssertEquals(encoded.cX, axEnc);
    }

    public virtual void TestLineEncodingSameLon()
    {
        double ay = 0.0;
        double by = 2.0;
        double lon = 2.0;
        int ayEnc = EncodeY(ay);
        int byEnc = EncodeY(by);
        int lonEnc = EncodeX(lon);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, lonEnc, true, byEnc, lonEnc, true, ayEnc, lonEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, lonEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, lonEnc);
        AssertEquals(encoded.cY, ayEnc);
        AssertEquals(encoded.cX, lonEnc);
        ShapeField.EncodeTriangle(b, ayEnc, lonEnc, true, ayEnc, lonEnc, true, byEnc, lonEnc, true);
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, lonEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, lonEnc);
        AssertEquals(encoded.cY, ayEnc);
        AssertEquals(encoded.cX, lonEnc);
        ShapeField.EncodeTriangle(b, byEnc, lonEnc, true, ayEnc, lonEnc, true, ayEnc, lonEnc, true);
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, lonEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, lonEnc);
        AssertEquals(encoded.cY, ayEnc);
        AssertEquals(encoded.cX, lonEnc);
    }

    public virtual void TestLineEncoding()
    {
        double ay = 0.0;
        double by = 2.0;
        double ax = 0.0;
        double bx = 2.0;
        int ayEnc = EncodeY(ay);
        int byEnc = EncodeY(by);
        int axEnc = EncodeX(ax);
        int bxEnc = EncodeX(bx);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, ayEnc, axEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, ayEnc);
        AssertEquals(encoded.cX, axEnc);
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, ayEnc, axEnc, true, byEnc, bxEnc, true);
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, ayEnc);
        AssertEquals(encoded.cX, axEnc);
        ShapeField.EncodeTriangle(b, byEnc, bxEnc, true, ayEnc, axEnc, true, ayEnc, axEnc, true);
        ShapeField.DecodeTriangle(b, encoded);
        AssertEquals(encoded.aY, ayEnc);
        AssertEquals(encoded.aX, axEnc);
        AssertEquals(encoded.bY, byEnc);
        AssertEquals(encoded.bX, bxEnc);
        AssertEquals(encoded.cY, ayEnc);
        AssertEquals(encoded.cX, axEnc);
    }

    public virtual void TestRandomPointEncoding()
    {
        double ay = NextY();
        double ax = NextX();
        VerifyEncoding(ay, ax, ay, ax, ay, ax);
    }

    public virtual void TestRandomLineEncoding()
    {
        double ay = NextY();
        double ax = NextX();
        double by = NextY();
        double bx = NextX();
        VerifyEncoding(ay, ax, by, bx, ay, ax);
    }

    public virtual void TestRandomPolygonEncoding()
    {
        double ay = NextY();
        double ax = NextX();
        double by = NextY();
        double bx = NextX();
        double cy = NextY();
        double cx = NextX();
        VerifyEncoding(ay, ax, by, bx, cy, cx);
    }

    protected virtual void VerifyEncoding(double ay, double ax, double by, double bx, double cy, double cx)
    {
        // encode triangle
        int[] original = new int[]
        {
            EncodeX(ax),
            EncodeY(ay),
            EncodeX(bx),
            EncodeY(by),
            EncodeX(cx),
            EncodeY(cy)
        };
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, original[1], original[0], true, original[3], original[2], true, original[5], original[4], true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        // quantize decoded triangle
        double[] encodedQuantize = new double[]
        {
            DecodeX(encoded.aX),
            DecodeY(encoded.aY),
            DecodeX(encoded.bX),
            DecodeY(encoded.bY),
            DecodeX(encoded.cX),
            DecodeY(encoded.cY)
        };
        // quantize original and order it to reflect encoding
        double[] originalQuantize = OrderTriangle(original[0], original[1], original[2], original[3], original[4], original[5]);
        // check spatial property
        for (int i = 0; i < 100; i++)
        {
            Component2D polygon2D = CreatePolygon2D(NextPolygon());
            bool originalIntersects = false;
            bool encodedIntersects = false;
            bool originalContains = false;
            bool encodedContains = false;
            switch (encoded.type)
            {
                case POINT:
                    originalIntersects = polygon2D.Contains(originalQuantize[0], originalQuantize[1]);
                    encodedIntersects = polygon2D.Contains(encodedQuantize[0], encodedQuantize[1]);
                    originalContains = polygon2D.Contains(originalQuantize[0], originalQuantize[1]);
                    encodedContains = polygon2D.Contains(encodedQuantize[0], encodedQuantize[1]);
                    break;
                case LINE:
                    originalIntersects = polygon2D.IntersectsLine(originalQuantize[0], originalQuantize[1], originalQuantize[2], originalQuantize[3]);
                    encodedIntersects = polygon2D.IntersectsLine(encodedQuantize[0], encodedQuantize[1], encodedQuantize[2], encodedQuantize[3]);
                    originalContains = polygon2D.ContainsLine(originalQuantize[0], originalQuantize[1], originalQuantize[2], originalQuantize[3]);
                    encodedContains = polygon2D.ContainsLine(encodedQuantize[0], encodedQuantize[1], encodedQuantize[2], encodedQuantize[3]);
                    break;
                case TRIANGLE:
                    originalIntersects = polygon2D.IntersectsTriangle(originalQuantize[0], originalQuantize[1], originalQuantize[2], originalQuantize[3], originalQuantize[4], originalQuantize[5]);
                    encodedIntersects = polygon2D.IntersectsTriangle(originalQuantize[0], originalQuantize[1], originalQuantize[2], originalQuantize[3], originalQuantize[4], originalQuantize[5]);
                    originalContains = polygon2D.ContainsTriangle(originalQuantize[0], originalQuantize[1], originalQuantize[2], originalQuantize[3], originalQuantize[4], originalQuantize[5]);
                    encodedContains = polygon2D.ContainsTriangle(originalQuantize[0], originalQuantize[1], originalQuantize[2], originalQuantize[3], originalQuantize[4], originalQuantize[5]);
                    break;
            }

            AssertTrue(originalIntersects == encodedIntersects);
            AssertTrue(originalContains == encodedContains);
        }
    }

    private double[] OrderTriangle(int aX, int aY, int bX, int bY, int cX, int cY)
    {
        // quantize original and order it to reflect encoding
        int orientation = GeoUtils.Orient(aX, aY, bX, bY, cX, cY);
        if (orientation == -1)
        {
            // we need to change the orientation if CW for triangles
            return new double[]
            {
                DecodeX(cX),
                DecodeY(cY),
                DecodeX(bX),
                DecodeY(bY),
                DecodeX(aX),
                DecodeY(aY)
            };
        }
        else if (aX == bX && aY == bY)
        {
            if (aX != cX || aY != cY)
            {
                // not a point
                if (aX < cX)
                {
                    return new double[]
                    {
                        DecodeX(aX),
                        DecodeY(aY),
                        DecodeX(cX),
                        DecodeY(cY),
                        DecodeX(aX),
                        DecodeY(aY)
                    };
                }
                else
                {
                    return new double[]
                    {
                        DecodeX(cX),
                        DecodeY(cY),
                        DecodeX(aX),
                        DecodeY(aY),
                        DecodeX(cX),
                        DecodeY(cY)
                    };
                }
            }
        }
        else if ((aX == cX && aY == cY) || (bX == cX && bY == cY))
        {
            if (aX < bX)
            {
                return new double[]
                {
                    DecodeX(aX),
                    DecodeY(aY),
                    DecodeX(bX),
                    DecodeY(bY),
                    DecodeX(aX),
                    DecodeY(aY)
                };
            }
            else
            {
                return new double[]
                {
                    DecodeX(bX),
                    DecodeY(bY),
                    DecodeX(aX),
                    DecodeY(aY),
                    DecodeX(bX),
                    DecodeY(bY)
                };
            }
        }

        return new double[]
        {
            DecodeX(aX),
            DecodeY(aY),
            DecodeX(bX),
            DecodeY(bY),
            DecodeX(cX),
            DecodeY(cY)
        };
    }

    public virtual void TestDegeneratedTriangle()
    {
        double ay = 1E-26D;
        double ax = 0.0D;
        double by = -1.0D;
        double bx = 0.0D;
        double cy = 1.0D;
        double cx = 0.0D;
        int ayEnc = EncodeY(ay);
        int axEnc = EncodeX(ax);
        int byEnc = EncodeY(by);
        int bxEnc = EncodeX(bx);
        int cyEnc = EncodeY(cy);
        int cxEnc = EncodeX(cx);
        byte[] b = new byte[7 * ShapeField.BYTES];
        ShapeField.EncodeTriangle(b, ayEnc, axEnc, true, byEnc, bxEnc, true, cyEnc, cxEnc, true);
        ShapeField.DecodedTriangle encoded = new ShapeField.DecodedTriangle();
        ShapeField.DecodeTriangle(b, encoded);
        AssertTrue(encoded.aY == byEnc);
        AssertTrue(encoded.aX == bxEnc);
        AssertTrue(encoded.bY == cyEnc);
        AssertTrue(encoded.bX == cxEnc);
        AssertTrue(encoded.cY == ayEnc);
        AssertTrue(encoded.cX == axEnc);
    }
}