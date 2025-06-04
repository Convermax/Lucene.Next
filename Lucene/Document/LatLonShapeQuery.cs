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
internal sealed class LatLonShapeQuery : SpatialQuery
{
    /// <summary>
    /// Creates a query that matches all indexed shapes to the provided array of {@link LatLonGeometry}
    /// </summary>
    internal LatLonShapeQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries) : base(field, queryRelation, ValidateGeometries(queryRelation, geometries))
    {
    }

    private static LatLonGeometry[] ValidateGeometries(Lucene.Document.ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries)
    {
        if (geometries != null && queryRelation == QueryRelation.WITHIN)
        {
            foreach (LatLonGeometry geometry in geometries)
            {
                if (geometry is Line)
                {
                    // TODO: line queries do not support within relations
                    throw new ArgumentException("LatLonShapeQuery does not support " + QueryRelation.WITHIN + " queries with line geometries");
                }
            }
        }

        return geometries;
    }

    protected override Component2D CreateComponent2D(params Geometry[] geometries)
    {
        return LatLonGeometry.Create((LatLonGeometry[])(geometries));
    }

    internal static SpatialVisitor GetSpatialVisitor(Component2D component2D)
    {
        return new AnonymousSpatialVisitor(component2D);
    }

    private sealed class AnonymousSpatialVisitor : SpatialVisitor
    {
        protected override Lucene.Index.PointValues.Relation Relate(byte[] minTriangle, byte[] maxTriangle)
        {
            double minLat = GeoEncodingUtils.DecodeLatitude(NumericUtils.SortableBytesToInt(minTriangle, 0));
            double minLon = GeoEncodingUtils.DecodeLongitude(NumericUtils.SortableBytesToInt(minTriangle, ShapeField.BYTES));
            double maxLat = GeoEncodingUtils.DecodeLatitude(NumericUtils.SortableBytesToInt(maxTriangle, 2 * ShapeField.BYTES));
            double maxLon = GeoEncodingUtils.DecodeLongitude(NumericUtils.SortableBytesToInt(maxTriangle, 3 * ShapeField.BYTES));
            // check internal node against query
            return component2D.Relate(minLon, maxLon, minLat, maxLat);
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
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        return component2D.Contains(alon, alat);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                        double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                        return component2D.IntersectsLine(alon, alat, blon, blat);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                        double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                        double clat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.cY);
                        double clon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.cX);
                        return component2D.IntersectsTriangle(alon, alat, blon, blat, clon, clat);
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
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        return component2D.Contains(alon, alat);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                        double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                        return component2D.ContainsLine(alon, alat, blon, blat);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                        double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                        double clat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.cY);
                        double clon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.cX);
                        return component2D.ContainsTriangle(alon, alat, blon, blat, clon, clat);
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
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        return component2D.WithinPoint(alon, alat);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                        double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                        return component2D.WithinLine(alon, alat, scratchTriangle.ab, blon, blat);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                        double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                        double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                        double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                        double clat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.cY);
                        double clon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.cX);
                        return component2D.WithinTriangle(alon, alat, scratchTriangle.ab, blon, blat, scratchTriangle.bc, clon, clat, scratchTriangle.ca);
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