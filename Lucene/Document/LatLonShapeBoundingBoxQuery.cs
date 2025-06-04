using static Lucene.Geo.GeoEncodingUtils;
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
internal sealed class LatLonShapeBoundingBoxQuery : SpatialQuery
{
    private readonly Rectangle rectangle;
    internal LatLonShapeBoundingBoxQuery(string field, Lucene.Document.ShapeField.QueryRelation queryRelation, Rectangle rectangle) : base(field, queryRelation, rectangle)
    {
        this.rectangle = rectangle;
    }

    protected override Component2D CreateComponent2D(params Geometry[] geometries)
    {
        // todo: this isn't actually used by the query so maybe we can just return null?
        return LatLonGeometry.Create((Rectangle)(geometries[0]));
    }

    protected override SpatialVisitor GetSpatialVisitor()
    {
        EncodedLatLonRectangle encodedRectangle = new EncodedLatLonRectangle(rectangle.minLat, rectangle.maxLat, rectangle.minLon, rectangle.maxLon);
        return new AnonymousSpatialVisitor(this, encodedRectangle);
    }

    private sealed class AnonymousSpatialVisitor : SpatialVisitor
    {
        protected override Lucene.Index.PointValues.Relation Relate(byte[] minTriangle, byte[] maxTriangle)
        {
            if (this.pclass.queryRelation == QueryRelation.INTERSECTS || this.pclass.queryRelation == QueryRelation.DISJOINT)
            {
                return encodedRectangle.IntersectRangeBBox(ShapeField.BYTES, 0, minTriangle, 3 * ShapeField.BYTES, 2 * ShapeField.BYTES, maxTriangle);
            }

            return encodedRectangle.RelateRangeBBox(ShapeField.BYTES, 0, minTriangle, 3 * ShapeField.BYTES, 2 * ShapeField.BYTES, maxTriangle);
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
                        return encodedRectangle.Contains(scratchTriangle.aX, scratchTriangle.aY);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        int aY = scratchTriangle.aY;
                        int aX = scratchTriangle.aX;
                        int bY = scratchTriangle.bY;
                        int bX = scratchTriangle.bX;
                        return encodedRectangle.IntersectsLine(aX, aY, bX, bY);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        int aY = scratchTriangle.aY;
                        int aX = scratchTriangle.aX;
                        int bY = scratchTriangle.bY;
                        int bX = scratchTriangle.bX;
                        int cY = scratchTriangle.cY;
                        int cX = scratchTriangle.cX;
                        return encodedRectangle.IntersectsTriangle(aX, aY, bX, bY, cX, cY);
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
                        return encodedRectangle.Contains(scratchTriangle.aX, scratchTriangle.aY);
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        int aY = scratchTriangle.aY;
                        int aX = scratchTriangle.aX;
                        int bY = scratchTriangle.bY;
                        int bX = scratchTriangle.bX;
                        return encodedRectangle.ContainsLine(aX, aY, bX, bY);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        int aY = scratchTriangle.aY;
                        int aX = scratchTriangle.aX;
                        int bY = scratchTriangle.bY;
                        int bX = scratchTriangle.bX;
                        int cY = scratchTriangle.cY;
                        int cX = scratchTriangle.cX;
                        return encodedRectangle.ContainsTriangle(aX, aY, bX, bY, cX, cY);
                    }

                    default:
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type + "]");
                        break;
                }
            });
        }

        internal override Func<byte[], Component2D.WithinRelation> Contains()
        {
            if (encodedRectangle.CrossesDateline())
            {
                throw new ArgumentException("withinTriangle is not supported for rectangles crossing the date line");
            }

            ShapeField.DecodedTriangle scratchTriangle = new ShapeField.DecodedTriangle();
            return ((triangle) =>
            {
                // decode indexed triangle
                ShapeField.DecodeTriangle(triangle, scratchTriangle);
                switch (scratchTriangle.type)
                {
                    case DecodedTriangle.TYPE.POINT:
                    {
                        return encodedRectangle.Contains(scratchTriangle.aX, scratchTriangle.aY) ? Component2D.WithinRelation.NOTWITHIN : Component2D.WithinRelation.DISJOINT;
                    }

                    case DecodedTriangle.TYPE.LINE:
                    {
                        return encodedRectangle.WithinLine(scratchTriangle.aX, scratchTriangle.aY, scratchTriangle.ab, scratchTriangle.bX, scratchTriangle.bY);
                    }

                    case DecodedTriangle.TYPE.TRIANGLE:
                    {
                        return encodedRectangle.WithinTriangle(scratchTriangle.aX, scratchTriangle.aY, scratchTriangle.ab, scratchTriangle.bX, scratchTriangle.bY, scratchTriangle.bc, scratchTriangle.cX, scratchTriangle.cY, scratchTriangle.ca);
                    }

                    default:
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type + "]");
                        break;
                }
            });
        }

        private readonly LatLonShapeBoundingBoxQuery pclass;
        private readonly EncodedLatLonRectangle encodedRectangle;
        public AnonymousSpatialVisitor(LatLonShapeBoundingBoxQuery pclass, EncodedLatLonRectangle encodedRectangle)
        {
            this.pclass = pclass;
            this.encodedRectangle = encodedRectangle;
        }
    }

    protected override bool EqualsTo(object o)
    {
        return base.EqualsTo(o) && rectangle.Equals(((LatLonShapeBoundingBoxQuery)(o)).rectangle);
    }

    public override int GetHashCode()
    {
        int hash = base.GetHashCode();
        hash = 31 * hash + rectangle.GetHashCode();
        return hash;
    }

    public override string ToString(string field)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(GetType().GetSimpleName());
        sb.Append(':');
        if (this.field.Equals(field) == false)
        {
            sb.Append(" field=");
            sb.Append(this.field);
            sb.Append(':');
        }

        sb.Append(rectangle.ToString());
        return sb.ToString();
    }

    /// <summary>
    /// Holds spatial logic for a bounding box that works in the encoded space
    /// </summary>
    private class EncodedLatLonRectangle : Lucene.Document.SpatialQuery.EncodedRectangle
    {
        protected readonly byte[] bbox;
        private readonly byte[] west;
        internal EncodedLatLonRectangle(double minLat, double maxLat, double minLon, double maxLon) : base(EncodeLongitudeCeil(ValidateMinLon(minLon, maxLon)), EncodeLongitude(maxLon), EncodeLatitudeCeil(minLat), EncodeLatitude(maxLat), ValidateMinLon(minLon, maxLon) > maxLon)
        {
            this.bbox = new byte[4 * BYTES];
            if (wrapsCoordinateSystem)
            {
                // crossing dateline is split into east/west boxes
                this.west = new byte[4 * BYTES];
                Encode(MIN_LON_ENCODED, this.maxX, this.minY, this.maxY, this.west);
                Encode(this.minX, MAX_LON_ENCODED, this.minY, this.maxY, this.bbox);
            }
            else
            {
                this.west = null;
                Encode(this.minX, this.maxX, this.minY, this.maxY, bbox);
            }
        }

        /// <summary>
        /// returns a valid minLon (-180) if the bbox splits the dateline
        /// </summary>
        private static double ValidateMinLon(double minLon, double maxLon)
        {
            if (minLon == 180.0 && minLon > maxLon)
            {
                return -180D;
            }

            return minLon;
        }

        /// <summary>
        /// encodes a bounding box into the provided byte array
        /// </summary>
        private static void Encode(int minX, int maxX, int minY, int maxY, byte[] b)
        {
            if (b == null)
            {
                b = new byte[4 * BYTES];
            }

            NumericUtils.IntToSortableBytes(minY, b, 0);
            NumericUtils.IntToSortableBytes(minX, b, BYTES);
            NumericUtils.IntToSortableBytes(maxY, b, 2 * BYTES);
            NumericUtils.IntToSortableBytes(maxX, b, 3 * BYTES);
        }

        internal bool CrossesDateline()
        {
            return wrapsCoordinateSystem;
        }

        /// <summary>
        /// compare this to a provided range bounding box
        /// </summary>
        internal virtual Lucene.Index.PointValues.Relation RelateRangeBBox(int minXOffset, int minYOffset, byte[] minTriangle, int maxXOffset, int maxYOffset, byte[] maxTriangle)
        {
            Lucene.Index.PointValues.Relation eastRelation = CompareBBoxToRangeBBox(this.bbox, minXOffset, minYOffset, minTriangle, maxXOffset, maxYOffset, maxTriangle);
            if (this.CrossesDateline() && eastRelation == Relation.CELL_OUTSIDE_QUERY)
            {
                return CompareBBoxToRangeBBox(this.west, minXOffset, minYOffset, minTriangle, maxXOffset, maxYOffset, maxTriangle);
            }

            return eastRelation;
        }

        /// <summary>
        /// intersects this to a provided range bounding box
        /// </summary>
        internal virtual Lucene.Index.PointValues.Relation IntersectRangeBBox(int minXOffset, int minYOffset, byte[] minTriangle, int maxXOffset, int maxYOffset, byte[] maxTriangle)
        {
            Lucene.Index.PointValues.Relation eastRelation = IntersectBBoxWithRangeBBox(this.bbox, minXOffset, minYOffset, minTriangle, maxXOffset, maxYOffset, maxTriangle);
            if (this.CrossesDateline() && eastRelation == Relation.CELL_OUTSIDE_QUERY)
            {
                return IntersectBBoxWithRangeBBox(this.west, minXOffset, minYOffset, minTriangle, maxXOffset, maxYOffset, maxTriangle);
            }

            return eastRelation;
        }

        /// <summary>
        /// static utility method to compare a bbox with a range of triangles (just the bbox of the
        /// triangle collection)
        /// </summary>
        private Lucene.Index.PointValues.Relation CompareBBoxToRangeBBox(byte[] bbox, int minXOffset, int minYOffset, byte[] minTriangle, int maxXOffset, int maxYOffset, byte[] maxTriangle)
        {
            // check bounding box (DISJOINT)
            if (Disjoint(bbox, minXOffset, minYOffset, minTriangle, maxXOffset, maxYOffset, maxTriangle))
            {
                return Relation.CELL_OUTSIDE_QUERY;
            }

            if (ArrayUtil.CompareUnsigned4(minTriangle, minXOffset, bbox, BYTES) >= 0 && ArrayUtil.CompareUnsigned4(maxTriangle, maxXOffset, bbox, 3 * BYTES) <= 0 && ArrayUtil.CompareUnsigned4(minTriangle, minYOffset, bbox, 0) >= 0 && ArrayUtil.CompareUnsigned4(maxTriangle, maxYOffset, bbox, 2 * BYTES) <= 0)
            {
                return Relation.CELL_INSIDE_QUERY;
            }

            return Relation.CELL_CROSSES_QUERY;
        }

        /// <summary>
        /// static utility method to compare a bbox with a range of triangles (just the bbox of the
        /// triangle collection) for intersection
        /// </summary>
        private Lucene.Index.PointValues.Relation IntersectBBoxWithRangeBBox(byte[] bbox, int minXOffset, int minYOffset, byte[] minTriangle, int maxXOffset, int maxYOffset, byte[] maxTriangle)
        {
            // check bounding box (DISJOINT)
            if (Disjoint(bbox, minXOffset, minYOffset, minTriangle, maxXOffset, maxYOffset, maxTriangle))
            {
                return Relation.CELL_OUTSIDE_QUERY;
            }

            if (ArrayUtil.CompareUnsigned4(minTriangle, minXOffset, bbox, BYTES) >= 0 && ArrayUtil.CompareUnsigned4(minTriangle, minYOffset, bbox, 0) >= 0)
            {
                if (ArrayUtil.CompareUnsigned4(maxTriangle, minXOffset, bbox, 3 * BYTES) <= 0 && ArrayUtil.CompareUnsigned4(maxTriangle, maxYOffset, bbox, 2 * BYTES) <= 0)
                {
                    return Relation.CELL_INSIDE_QUERY;
                }

                if (ArrayUtil.CompareUnsigned4(maxTriangle, maxXOffset, bbox, 3 * BYTES) <= 0 && ArrayUtil.CompareUnsigned4(maxTriangle, minYOffset, bbox, 2 * BYTES) <= 0)
                {
                    return Relation.CELL_INSIDE_QUERY;
                }
            }

            if (ArrayUtil.CompareUnsigned4(maxTriangle, maxXOffset, bbox, 3 * BYTES) <= 0 && ArrayUtil.CompareUnsigned4(maxTriangle, maxYOffset, bbox, 2 * BYTES) <= 0)
            {
                if (ArrayUtil.CompareUnsigned4(minTriangle, minXOffset, bbox, BYTES) >= 0 && ArrayUtil.CompareUnsigned4(minTriangle, maxYOffset, bbox, 0) >= 0)
                {
                    return Relation.CELL_INSIDE_QUERY;
                }

                if (ArrayUtil.CompareUnsigned4(minTriangle, maxXOffset, bbox, BYTES) >= 0 && ArrayUtil.CompareUnsigned4(minTriangle, minYOffset, bbox, 0) >= 0)
                {
                    return Relation.CELL_INSIDE_QUERY;
                }
            }

            return Relation.CELL_CROSSES_QUERY;
        }

        /// <summary>
        /// static utility method to check a bbox is disjoint with a range of triangles
        /// </summary>
        private bool Disjoint(byte[] bbox, int minXOffset, int minYOffset, byte[] minTriangle, int maxXOffset, int maxYOffset, byte[] maxTriangle)
        {
            return ArrayUtil.CompareUnsigned4(minTriangle, minXOffset, bbox, 3 * BYTES) > 0 || ArrayUtil.CompareUnsigned4(maxTriangle, maxXOffset, bbox, BYTES) < 0 || ArrayUtil.CompareUnsigned4(minTriangle, minYOffset, bbox, 2 * BYTES) > 0 || ArrayUtil.CompareUnsigned4(maxTriangle, maxYOffset, bbox, 0) < 0;
        }
    }
}