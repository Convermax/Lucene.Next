using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Util;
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
public sealed class LatLonShapeDocValues : ShapeDocValues
{
    /// <summary>
    /// protected ctor for instantiating a lat lon doc value based on a tessellation
    /// </summary>
    protected LatLonShapeDocValues(IList<ShapeField.DecodedTriangle> tessellation) : base(tessellation)
    {
    }

    /// <summary>
    /// protected ctor for instantiating a lat lon doc value based on an already retrieved binary
    /// format
    /// </summary>
    protected LatLonShapeDocValues(BytesRef binaryValue) : base(binaryValue)
    {
    }

    public override Point GetCentroid()
    {
        return (Point)(centroid);
    }

    public override Rectangle GetBoundingBox()
    {
        return (Rectangle)(boundingBox);
    }

    protected override Point ComputeCentroid()
    {
        Encoder encoder = GetEncoder();
        return new Point(encoder.DecodeY(GetEncodedCentroidY()), encoder.DecodeX(GetEncodedCentroidX()));
    }

    protected override Rectangle ComputeBoundingBox()
    {
        Encoder encoder = GetEncoder();
        return new Rectangle(encoder.DecodeY(GetEncodedMinY()), encoder.DecodeY(GetEncodedMaxY()), encoder.DecodeX(GetEncodedMinX()), encoder.DecodeX(GetEncodedMaxX()));
    }

    protected override Encoder GetEncoder()
    {
        return new AnonymousEncoder();
    }

    private sealed class AnonymousEncoder : Encoder
    {
        public int EncodeX(double x)
        {
            return GeoEncodingUtils.EncodeLongitude(x);
        }

        public int EncodeY(double y)
        {
            return GeoEncodingUtils.EncodeLatitude(y);
        }

        public double DecodeX(int encoded)
        {
            return GeoEncodingUtils.DecodeLongitude(encoded);
        }

        public double DecodeY(int encoded)
        {
            return GeoEncodingUtils.DecodeLatitude(encoded);
        }
    }
}