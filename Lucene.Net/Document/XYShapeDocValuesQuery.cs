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
internal sealed class XYShapeDocValuesQuery : BaseShapeDocValuesQuery
{
    internal XYShapeDocValuesQuery(string field, ShapeField.QueryRelation queryRelation, params XYGeometry[] geometries) : base(field, queryRelation, geometries)
    {
    }

    protected override Component2D CreateComponent2D(params Geometry[] geometries)
    {
        return XYGeometry.Create((XYGeometry[])(geometries));
    }

    protected override ShapeDocValues GetShapeDocValues(BytesRef binaryValue)
    {
        return new XYShapeDocValues(binaryValue);
    }

    protected override SpatialVisitor GetSpatialVisitor()
    {
        return XYShapeQuery.GetSpatialVisitor(queryComponent2D);
    }
}