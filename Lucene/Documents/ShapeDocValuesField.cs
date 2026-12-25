using Lucene.Analysis;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// A doc values field for <see cref="LatLonShape"/> and <see cref="XYShape"/> that uses <see cref="ShapeDocValues"/>
/// as the underlying binary doc value format.
/// </para>
/// <para>
/// Note that this class cannot be instantiated directly due to different encodings <c>Lucene.Geo.XYEncodingUtils</c> and <c>Lucene.Geo.GeoEncodingUtils</c>
/// </para>
/// <para>
/// Concrete Implementations include: <see cref="LatLonShapeDocValuesField"/> and <see cref="XYShapeDocValuesField"/>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class ShapeDocValuesField : Field
{
    /// <summary>
    /// the binary doc value format for this field
    /// </summary>
    internal readonly ShapeDocValues shapeDocValues;
    /// <summary>
    /// FieldType for ShapeDocValues field
    /// </summary>
    protected static readonly FieldType FIELD_TYPE = new FieldType();
    static ShapeDocValuesField()
    {
        FIELD_TYPE.SetDocValuesType(DocValuesType.BINARY);
        FIELD_TYPE.SetOmitNorms(true);
        FIELD_TYPE.Freeze();
    }

    internal ShapeDocValuesField(string name, ShapeDocValues shapeDocValues) : base(name, FIELD_TYPE)
    {
        this.shapeDocValues = shapeDocValues;
        this.fieldsData = shapeDocValues.BinaryValue();
    }

    /// <summary>
    /// The name of the field
    /// </summary>
    public override string Name()
    {
        return name;
    }

    /// <summary>
    /// Gets the <c>IndexableFieldType</c> for this ShapeDocValue field
    /// </summary>
    public override IIndexableFieldType FieldType()
    {
        return FIELD_TYPE;
    }

    /// <summary>
    /// Currently there is no string representation for the ShapeDocValueField
    /// </summary>
    public override string StringValue()
    {
        return null;
    }

    /// <summary>
    /// TokenStreams are not yet supported
    /// </summary>
    public override TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
    {
        return null;
    }

    /// <summary>
    /// Returns the number of terms (tessellated triangles) for this shape
    /// </summary>
    public virtual int NumberOfTerms()
    {
        return shapeDocValues.NumberOfTerms();
    }

    /// <summary>
    /// Creates a geometry query for shape docvalues
    /// </summary>
    public static Query NewGeometryQuery(string field, ShapeField.QueryRelation relation, params object[] geometries)
    {
        // TODO add general geometry query
        throw new InvalidOperationException("geometry queries not yet supported on shape doc values for field [" + field + "]");
    }

    /// <summary>
    /// retrieves the centroid location for the geometry
    /// </summary>
    public abstract Geometry GetCentroid();
    /// <summary>
    /// retrieves the bounding box for the geometry
    /// </summary>
    public abstract Geometry GetBoundingBox();
    /// <summary>
    /// Retrieves the highest dimensional type (POINT, LINE, TRIANGLE) for computing the geometry(s)
    /// centroid
    /// </summary>
    public virtual ShapeField.DecodedTriangle.TYPE GetHighestDimensionType()
    {
        return shapeDocValues.GetHighestDimension();
    }

    /// <summary>
    /// decodes x coordinates from encoded space
    /// </summary>
    protected abstract double DecodeX(int encoded);
    /// <summary>
    /// decodes y coordinates from encoded space
    /// </summary>
    protected abstract double DecodeY(int encoded);
}
