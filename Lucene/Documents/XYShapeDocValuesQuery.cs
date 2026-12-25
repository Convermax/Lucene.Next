using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// Bounding Box query for <see cref="ShapeDocValuesField"/> representing <see cref="XYShape"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class XYShapeDocValuesQuery : BaseShapeDocValuesQuery
{
    internal XYShapeDocValuesQuery(string field, ShapeField.QueryRelation queryRelation, params XYGeometry[] geometries) : base(field, queryRelation, geometries)
    {
    }

    protected override IComponent2D CreateComponent2D(params Geometry[] geometries)
    {
        return XYGeometry.Create((XYGeometry[])geometries);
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
