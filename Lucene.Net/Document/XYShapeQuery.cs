using static Lucene.Geo.XYEncodingUtils;
using static Lucene.Document.ShapeField;
using Lucene.Geo;
using static Lucene.Index.PointValues;
using Lucene.Util;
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

namespace Lucene.Document;
internal sealed class XYShapeQuery : SpatialQuery
{
    /// <summary>
    /// Creates a query that matches all indexed shapes to the provided polygons
    /// </summary>
    internal XYShapeQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, params XYGeometry[] geometries) : base(field, queryRelation, geometries)
    {
    }

    protected override Component2D CreateComponent2D(params Geometry[] geometries)
    {
        return XYGeometry.Create((XYGeometry[])(geometries));
    }

    internal static SpatialVisitor GetSpatialVisitor(Component2D component2D)
    {
        return new AnonymousSpatialVisitor(component2D);
    }

    private sealed class AnonymousSpatialVisitor : SpatialVisitor
    {
        protected override Lucene.Index.PointValues.Relation Relate(byte[] minTriangle, byte[] maxTriangle)
        {
            double minY = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(minTriangle, 0));
            double minX = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(minTriangle, ShapeField.BYTES));
            double maxY = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(maxTriangle, 2 * ShapeField.BYTES));
            double maxX = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(maxTriangle, 3 * ShapeField.BYTES));
            // check internal node against query
            return component2D.Relate(minX, maxX, minY, maxY);
        }

        protected override Predicate<byte[]> Intersects()
        {
            ShapeField.DecodedTriangle scratchTriangle = new ShapeField.DecodedTriangle();
            return ((triangle) =>
            {
                ShapeField.DecodeTriangle(triangle, scratchTriangle);
                switch (scratchTriangle.type)
                {
                    case DecodedTriangle.TYPE.POINT:
                    {
                        double y = Decode(scratchTriangle.aY);
                        double x = Decode(scratchTriangle.aX);
                        return component2D.Contains(x, y);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        double aY = Decode(scratchTriangle.aY);
                        double aX = Decode(scratchTriangle.aX);
                        double bY = Decode(scratchTriangle.bY);
                        double bX = Decode(scratchTriangle.bX);
                        return component2D.IntersectsLine(aX, aY, bX, bY);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        double aY = Decode(scratchTriangle.aY);
                        double aX = Decode(scratchTriangle.aX);
                        double bY = Decode(scratchTriangle.bY);
                        double bX = Decode(scratchTriangle.bX);
                        double cY = Decode(scratchTriangle.cY);
                        double cX = Decode(scratchTriangle.cX);
                        return component2D.IntersectsTriangle(aX, aY, bX, bY, cX, cY);
                    }

                    default:
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type + "]");
                        break;
                }
            });
        }

        protected override Predicate<byte[]> Within()
        {
            ShapeField.DecodedTriangle scratchTriangle = new ShapeField.DecodedTriangle();
            return ((triangle) =>
            {
                ShapeField.DecodeTriangle(triangle, scratchTriangle);
                switch (scratchTriangle.type)
                {
                    case DecodedTriangle.TYPE.POINT:
                    {
                        double y = Decode(scratchTriangle.aY);
                        double x = Decode(scratchTriangle.aX);
                        return component2D.Contains(x, y);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        double aY = Decode(scratchTriangle.aY);
                        double aX = Decode(scratchTriangle.aX);
                        double bY = Decode(scratchTriangle.bY);
                        double bX = Decode(scratchTriangle.bX);
                        return component2D.ContainsLine(aX, aY, bX, bY);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        double aY = Decode(scratchTriangle.aY);
                        double aX = Decode(scratchTriangle.aX);
                        double bY = Decode(scratchTriangle.bY);
                        double bX = Decode(scratchTriangle.bX);
                        double cY = Decode(scratchTriangle.cY);
                        double cX = Decode(scratchTriangle.cX);
                        return component2D.ContainsTriangle(aX, aY, bX, bY, cX, cY);
                    }

                    default:
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type + "]");
                        break;
                }
            });
        }

        internal override Func<byte[], Component2D.WithinRelation> Contains()
        {
            ShapeField.DecodedTriangle scratchTriangle = new ShapeField.DecodedTriangle();
            return ((triangle) =>
            {
                ShapeField.DecodeTriangle(triangle, scratchTriangle);
                switch (scratchTriangle.type)
                {
                    case DecodedTriangle.TYPE.POINT:
                    {
                        double y = Decode(scratchTriangle.aY);
                        double x = Decode(scratchTriangle.aX);
                        return component2D.WithinPoint(x, y);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        double aY = Decode(scratchTriangle.aY);
                        double aX = Decode(scratchTriangle.aX);
                        double bY = Decode(scratchTriangle.bY);
                        double bX = Decode(scratchTriangle.bX);
                        return component2D.WithinLine(aX, aY, scratchTriangle.ab, bX, bY);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        double aY = Decode(scratchTriangle.aY);
                        double aX = Decode(scratchTriangle.aX);
                        double bY = Decode(scratchTriangle.bY);
                        double bX = Decode(scratchTriangle.bX);
                        double cY = Decode(scratchTriangle.cY);
                        double cX = Decode(scratchTriangle.cX);
                        return component2D.WithinTriangle(aX, aY, scratchTriangle.ab, bX, bY, scratchTriangle.bc, cX, cY, scratchTriangle.ca);
                    }

                    default:
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type + "]");
                        break;
                }
            });
        }

        private readonly Component2D component2D;
        public AnonymousSpatialVisitor(Component2D component2D)
        {
            this.component2D = component2D;
        }
    }

    protected override SpatialVisitor GetSpatialVisitor()
    {
        return GetSpatialVisitor(queryComponent2D);
    }
}