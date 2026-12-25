using Lucene.Geo;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Documents.ShapeField;
using static Lucene.Geo.XYEncodingUtils;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Finds all previously indexed cartesian shapes that comply the given <see cref="QueryRelation"/> with
/// the specified array of <see cref="XYGeometry"/>.
/// </para>
/// <para>
/// The field must be indexed using <see cref="XYShape.CreateIndexableFields(string, XYLine)"/> added per document.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class XYShapeQuery : SpatialQuery
{
    /// <summary>
    /// Creates a query that matches all indexed shapes to the provided polygons
    /// </summary>
    internal XYShapeQuery(string field, ShapeField.QueryRelation queryRelation, params XYGeometry[] geometries) : base(field, queryRelation, geometries)
    {
    }

    protected override IComponent2D CreateComponent2D(params Geometry[] geometries)
    {
        return XYGeometry.Create((XYGeometry[])geometries);
    }

    internal static SpatialVisitor GetSpatialVisitor(IComponent2D component2D)
    {
        return new AnonymousSpatialVisitor(component2D);
    }

    private sealed class AnonymousSpatialVisitor : SpatialVisitor
    {
        protected override PointValues.Relation Relate(byte[] minTriangle, byte[] maxTriangle)
        {
            double minY = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(minTriangle, 0));
            double minX = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(minTriangle, ShapeField.Bytes));
            double maxY = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(maxTriangle, 2 * ShapeField.Bytes));
            double maxX = XYEncodingUtils.Decode(NumericUtils.SortableBytesToInt(maxTriangle, 3 * ShapeField.Bytes));
            // check internal node against query
            return component2D.Relate(minX, maxX, minY, maxY);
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
                            double y = Decode(scratchTriangle.aY);
                            double x = Decode(scratchTriangle.aX);
                            return component2D.Contains(x, y);
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double aY = Decode(scratchTriangle.aY);
                            double aX = Decode(scratchTriangle.aX);
                            double bY = Decode(scratchTriangle.bY);
                            double bX = Decode(scratchTriangle.bX);
                            return component2D.IntersectsLine(aX, aY, bX, bY);
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
                            double y = Decode(scratchTriangle.aY);
                            double x = Decode(scratchTriangle.aX);
                            return component2D.Contains(x, y);
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double aY = Decode(scratchTriangle.aY);
                            double aX = Decode(scratchTriangle.aX);
                            double bY = Decode(scratchTriangle.bY);
                            double bX = Decode(scratchTriangle.bX);
                            return component2D.ContainsLine(aX, aY, bX, bY);
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
                            double y = Decode(scratchTriangle.aY);
                            double x = Decode(scratchTriangle.aX);
                            return component2D.WithinPoint(x, y);
                        }

                    case DecodedTriangle.TYPE.Line:
                        {
                            double aY = Decode(scratchTriangle.aY);
                            double aX = Decode(scratchTriangle.aX);
                            double bY = Decode(scratchTriangle.bY);
                            double bX = Decode(scratchTriangle.bX);
                            return component2D.WithinLine(aX, aY, scratchTriangle.ab, bX, bY);
                        }

                    case DecodedTriangle.TYPE.Triangle:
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
