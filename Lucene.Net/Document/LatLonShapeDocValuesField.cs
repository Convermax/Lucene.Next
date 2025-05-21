using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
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
public sealed class LatLonShapeDocValuesField : ShapeDocValuesField
{
    /// <summary>
    /// constructs a {@code LatLonShapeDocValueField} from a pre-tessellated geometry
    /// </summary>
    protected LatLonShapeDocValuesField(string name, IList<ShapeField.DecodedTriangle> tessellation) : base(name, new LatLonShapeDocValues(tessellation))
    {
    }

    /// <summary>
    /// Creates a {@code LatLonShapeDocValueField} from a given serialized value
    /// </summary>
    protected LatLonShapeDocValuesField(string name, BytesRef binaryValue) : base(name, new LatLonShapeDocValues(binaryValue))
    {
    }

    /// <summary>
    /// retrieves the centroid location for the geometry
    /// </summary>
    public override Point GetCentroid()
    {
        return (Point)(shapeDocValues.GetCentroid());
    }

    /// <summary>
    /// retrieves the bounding box for the geometry
    /// </summary>
    public override Rectangle GetBoundingBox()
    {
        return (Rectangle)(shapeDocValues.GetBoundingBox());
    }

    protected override double DecodeX(int encoded)
    {
        return GeoEncodingUtils.DecodeLongitude(encoded);
    }

    protected override double DecodeY(int encoded)
    {
        return GeoEncodingUtils.DecodeLatitude(encoded);
    }
}