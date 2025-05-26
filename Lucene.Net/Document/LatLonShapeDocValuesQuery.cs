using static Org.Apache.Lucene.Document.ShapeField;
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
internal sealed class LatLonShapeDocValuesQuery : BaseShapeDocValuesQuery
{
    internal LatLonShapeDocValuesQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries) : base(field, queryRelation, geometries)
    {
    }

    protected override Component2D CreateComponent2D(params Geometry[] geometries)
    {
        return LatLonGeometry.Create((LatLonGeometry[])(geometries));
    }

    protected override ShapeDocValues GetShapeDocValues(BytesRef binaryValue)
    {
        return new LatLonShapeDocValues(binaryValue);
    }

    /// <summary>
    /// compute the cost of the query
    /// </summary>
    public override float MatchCost()
    {
        // multiply number of terms (averaged at 100) by worst number of comparisons (estimated 60
        // comparisons)
        // todo: revisit?
        return 60 * 100;
    }

    protected override SpatialVisitor GetSpatialVisitor()
    {
        return LatLonShapeQuery.GetSpatialVisitor(queryComponent2D);
    }
}