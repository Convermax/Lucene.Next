using Lucene.Geo;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// Bounding Box query for <see cref="ShapeDocValuesField"/> representing <see cref="XYShape"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class LatLonShapeDocValuesQuery : BaseShapeDocValuesQuery
{
    internal LatLonShapeDocValuesQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries) : base(field, queryRelation, geometries)
    {
    }

    protected override IComponent2D CreateComponent2D(params Geometry[] geometries)
    {
        return LatLonGeometry.Create((LatLonGeometry[])geometries);
    }

    protected override ShapeDocValues GetShapeDocValues(BytesRef binaryValue)
    {
        return new LatLonShapeDocValues(binaryValue);
    }

    /// <summary>
    /// compute the cost of the query
    /// </summary>
    protected override float MatchCost
    {
        get
        {
            // multiply number of terms (averaged at 100) by worst number of comparisons (estimated 60
            // comparisons)
            // todo: revisit?
            return 60 * 100;
        }
    }

    protected override SpatialVisitor GetSpatialVisitor()
    {
        return LatLonShapeQuery.GetSpatialVisitor(queryComponent2D);
    }
}
