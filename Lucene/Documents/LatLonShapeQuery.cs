using Lucene.Geo;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Finds all previously indexed geo shapes that comply the given <see cref="QueryRelation"/> with the
/// specified array of <see cref="LatLonGeometry"/>.
/// </para>
/// <para>
/// The field must be indexed using <see cref="LatLonShape.CreateIndexableFields(string, Line)"/> added per document.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class LatLonShapeQuery : SpatialQuery
{
    /// <summary>
    /// Creates a query that matches all indexed shapes to the provided array of <see cref="LatLonGeometry"/>
    /// </summary>
    internal LatLonShapeQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries) : base(field, queryRelation, ValidateGeometries(queryRelation, geometries))
    {
    }

    private static LatLonGeometry[] ValidateGeometries(ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries)
    {
        if (geometries != null && queryRelation == QueryRelation.Within)
        {
            foreach (LatLonGeometry geometry in geometries)
            {
                if (geometry is Line)
                {
                    // TODO: line queries do not support within relations
                    throw new ArgumentException("LatLonShapeQuery does not support " + QueryRelation.Within.Name() + " queries with line geometries");
                }
            }
        }

        return geometries;
    }

    protected override IComponent2D CreateComponent2D(params Geometry[] geometries)
    {
        return LatLonGeometry.Create((LatLonGeometry[])geometries);
    }

    internal static SpatialVisitor GetSpatialVisitor(IComponent2D component2D)
    {
        return new AnonymousSpatialVisitor(component2D);
    }

    private sealed class AnonymousSpatialVisitor : SpatialVisitor
    {
        protected override PointValues.Relation Relate(byte[] minTriangle, byte[] maxTriangle)
        {
            double minLat = GeoEncodingUtils.DecodeLatitude(NumericUtils.SortableBytesToInt(minTriangle, 0));
            double minLon = GeoEncodingUtils.DecodeLongitude(NumericUtils.SortableBytesToInt(minTriangle, ShapeField.Bytes));
            double maxLat = GeoEncodingUtils.DecodeLatitude(NumericUtils.SortableBytesToInt(maxTriangle, 2 * ShapeField.Bytes));
            double maxLon = GeoEncodingUtils.DecodeLongitude(NumericUtils.SortableBytesToInt(maxTriangle, 3 * ShapeField.Bytes));
            // check internal node against query
            return component2D.Relate(minLon, maxLon, minLat, maxLat);
        }

        protected override Predicate<byte[]> Intersects()
        {
            ShapeField.DecodedTriangle scratchTriangle = new ShapeField.DecodedTriangle();
            return (triangle) =>
            {
                ShapeField.DecodeTriangle(triangle, scratchTriangle);
                switch (scratchTriangle.type)
                {
                    case DecodedTriangle.TYPE.Point:
                        {
                            double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                            double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                            return component2D.Contains(alon, alat);
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                            double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                            double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                            double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                            return component2D.IntersectsLine(alon, alat, blon, blat);
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type.Name() + "]");
                }
            };
        }

        protected override Predicate<byte[]> Within()
        {
            ShapeField.DecodedTriangle scratchTriangle = new ShapeField.DecodedTriangle();
            return (triangle) =>
            {
                ShapeField.DecodeTriangle(triangle, scratchTriangle);
                switch (scratchTriangle.type)
                {
                    case DecodedTriangle.TYPE.Point:
                        {
                            double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                            double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                            return component2D.Contains(alon, alat);
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                            double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                            double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                            double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                            return component2D.ContainsLine(alon, alat, blon, blat);
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type.Name() + "]");
                }
            };
        }

        internal override Func<byte[], IComponent2D.WithinRelation> Contains()
        {
            ShapeField.DecodedTriangle scratchTriangle = new ShapeField.DecodedTriangle();
            return (triangle) =>
            {
                ShapeField.DecodeTriangle(triangle, scratchTriangle);
                switch (scratchTriangle.type)
                {
                    case DecodedTriangle.TYPE.Point:
                        {
                            double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                            double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                            return component2D.WithinPoint(alon, alat);
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double alat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.aY);
                            double alon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.aX);
                            double blat = GeoEncodingUtils.DecodeLatitude(scratchTriangle.bY);
                            double blon = GeoEncodingUtils.DecodeLongitude(scratchTriangle.bX);
                            return component2D.WithinLine(alon, alat, scratchTriangle.ab, blon, blat);
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
                        throw new ArgumentException("Unsupported triangle type :[" + scratchTriangle.type.Name() + "]");
                }
            };
        }

        private readonly IComponent2D component2D;
        public AnonymousSpatialVisitor(IComponent2D component2D)
        {
            this.component2D = component2D;
        }
    }

    protected override SpatialVisitor GetSpatialVisitor()
    {
        return GetSpatialVisitor(queryComponent2D);
    }
}
