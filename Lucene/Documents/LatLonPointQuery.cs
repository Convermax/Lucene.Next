using System.Text;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Documents.ShapeField;
using static Lucene.Geo.GeoEncodingUtils;
using static Lucene.Index.PointValues;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Finds all previously indexed geo points that comply the given <see cref="QueryRelation"/> with the
/// specified array of <see cref="LatLonGeometry"/>.
/// </para>
/// <para>
/// The field must be indexed using one or more <see cref="LatLonPoint"/> added per document.
/// </para>
/// </summary>
internal sealed class LatLonPointQuery : SpatialQuery
{
    /// <summary>
    /// Creates a query that matches all indexed shapes to the provided array of <see cref="LatLonGeometry"/>
    /// </summary>
    internal LatLonPointQuery(string field, ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries) : base(field, queryRelation, ValidateGeometry(queryRelation, geometries))
    {
    }

    private static LatLonGeometry[] ValidateGeometry(ShapeField.QueryRelation queryRelation, params LatLonGeometry[] geometries)
    {
        if (geometries != null)
        {
            if (queryRelation == QueryRelation.Within)
            {
                foreach (LatLonGeometry geometry in geometries)
                {
                    if (geometry is Line)
                    {
                        // TODO: line queries do not support within relations
                        throw new ArgumentException("LatLonPointQuery does not support " + QueryRelation.Within.Name() + " queries with line geometries");
                    }
                }
            }

            if (queryRelation == ShapeField.QueryRelation.Contains)
            {
                foreach (LatLonGeometry geometry in geometries)
                {
                    if ((geometry is Point) == false)
                    {
                        throw new ArgumentException("LatLonPointQuery does not support " + ShapeField.QueryRelation.Contains.Name() + " queries with non-points geometries");
                    }
                }
            }
        }

        return geometries;
    }

    protected override IComponent2D CreateComponent2D(params Geometry[] geometries)
    {
        return LatLonGeometry.Create((LatLonGeometry[])geometries);
    }

    protected override SpatialVisitor GetSpatialVisitor()
    {
        GeoEncodingUtils.Component2DPredicate component2DPredicate = GeoEncodingUtils.CreateComponentPredicate(queryComponent2D);
        // bounding box over all geometries, this can speed up tree intersection/cheaply improve
        // approximation for complex multi-geometries
        int minLat = EncodeLatitude(queryComponent2D.GetMinY());
        int maxLat = EncodeLatitude(queryComponent2D.GetMaxY());
        int minLon = EncodeLongitude(queryComponent2D.GetMinX());
        int maxLon = EncodeLongitude(queryComponent2D.GetMaxX());
        return new AnonymousSpatialVisitor(this, maxLat, minLat, maxLon, minLon, component2DPredicate);
    }

    private sealed class AnonymousSpatialVisitor : SpatialVisitor
    {
        protected override PointValues.Relation Relate(byte[] minPackedValue, byte[] maxPackedValue)
        {
            int latLowerBound = NumericUtils.SortableBytesToInt(minPackedValue, 0);
            int latUpperBound = NumericUtils.SortableBytesToInt(maxPackedValue, 0);
            if (latLowerBound > maxLat || latUpperBound < minLat)
            {
                // outside of global bounding box range
                return Relation.CellOutsideQuery;
            }

            int lonLowerBound = NumericUtils.SortableBytesToInt(minPackedValue, LatLonPoint.Bytes);
            int lonUpperBound = NumericUtils.SortableBytesToInt(maxPackedValue, LatLonPoint.Bytes);
            if (lonLowerBound > maxLon || lonUpperBound < minLon)
            {
                // outside of global bounding box range
                return Relation.CellOutsideQuery;
            }

            double cellMinLat = DecodeLatitude(latLowerBound);
            double cellMinLon = DecodeLongitude(lonLowerBound);
            double cellMaxLat = DecodeLatitude(latUpperBound);
            double cellMaxLon = DecodeLongitude(lonUpperBound);
            return this.pclass.queryComponent2D.Relate(cellMinLon, cellMaxLon, cellMinLat, cellMaxLat);
        }

        protected override Predicate<byte[]> Intersects()
        {
            return (packedValue) => component2DPredicate.Test(NumericUtils.SortableBytesToInt(packedValue, 0), NumericUtils.SortableBytesToInt(packedValue, sizeof(int)));
        }

        protected override Predicate<byte[]> Within()
        {
            return (packedValue) => component2DPredicate.Test(NumericUtils.SortableBytesToInt(packedValue, 0), NumericUtils.SortableBytesToInt(packedValue, sizeof(int)));
        }

        internal override Func<byte[], IComponent2D.WithinRelation> Contains()
        {
            return (packedValue) => this.pclass.queryComponent2D.WithinPoint(GeoEncodingUtils.DecodeLongitude(NumericUtils.SortableBytesToInt(packedValue, sizeof(int))), GeoEncodingUtils.DecodeLatitude(NumericUtils.SortableBytesToInt(packedValue, 0)));
        }

        private readonly LatLonPointQuery pclass;
        private readonly int maxLat;
        private readonly // bounding box over all geometries, this can speed up tree intersection/cheaply improve
        // approximation for complex multi-geometries
        int minLat;
        private readonly int maxLon;
        private readonly int minLon;
        private readonly GeoEncodingUtils.Component2DPredicate component2DPredicate;
        public AnonymousSpatialVisitor(LatLonPointQuery pclass, int maxLat, // bounding box over all geometries, this can speed up tree intersection/cheaply improve
        // approximation for complex multi-geometries
        int minLat, int maxLon, int minLon, GeoEncodingUtils.Component2DPredicate component2DPredicate)
        {
            this.pclass = pclass;
            this.maxLat = maxLat;
            this.minLat = minLat;
            this.maxLon = maxLon;
            this.minLon = minLon;
            this.component2DPredicate = component2DPredicate;
        }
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

        sb.Append("[");
        for (int i = 0; i < geometries.Length; i++)
        {
            sb.Append(geometries[i].ToString());
            sb.Append(',');
        }

        sb.Append(']');
        return sb.ToString();
    }

    protected override bool EqualsTo(object o)
    {
        return base.EqualsTo(o) && Arrays.Equals(geometries, ((LatLonPointQuery)o).geometries);
    }

    public override int GetHashCode()
    {
        int hash = base.GetHashCode();
        hash = 31 * hash + Arrays.GetHashCode(geometries);
        return hash;
    }
}
