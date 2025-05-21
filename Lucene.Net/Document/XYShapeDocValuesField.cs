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
public sealed class XYShapeDocValuesField : ShapeDocValuesField
{
    /// <summary>
    /// constructs a {@code XYShapeDocValueField} from a pre-tessellated geometry
    /// </summary>
    protected XYShapeDocValuesField(string name, IList<ShapeField.DecodedTriangle> tessellation) : base(name, new XYShapeDocValues(tessellation))
    {
    }

    /// <summary>
    /// Creates a {@code XYShapeDocValueField} from a given serialized value
    /// </summary>
    protected XYShapeDocValuesField(string name, BytesRef binaryValue) : base(name, new XYShapeDocValues(binaryValue))
    {
    }

    /// <summary>
    /// retrieves the centroid location for the geometry
    /// </summary>
    public override XYPoint GetCentroid()
    {
        return (XYPoint)(shapeDocValues.GetCentroid());
    }

    public override XYRectangle GetBoundingBox()
    {
        return (XYRectangle)(shapeDocValues.GetBoundingBox());
    }

    protected override double DecodeX(int encoded)
    {
        return XYEncodingUtils.Decode(encoded);
    }

    protected override double DecodeY(int encoded)
    {
        return XYEncodingUtils.Decode(encoded);
    }
}