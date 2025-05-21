using Org.Apache.Lucene.Analysis;
using static Org.Apache.Lucene.Document.ShapeField.DecodedTriangle;
using static Org.Apache.Lucene.Document.ShapeField;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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
public abstract class ShapeDocValuesField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// the binary doc value format for this field
    /// </summary>
    protected readonly ShapeDocValues shapeDocValues;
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
    /// Gets the {@code IndexableFieldType} for this ShapeDocValue field
    /// </summary>
    public override IndexableFieldType FieldType()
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
    public static Query NewGeometryQuery(string field, Org.Apache.Lucene.Document.ShapeField.QueryRelation relation, params object[] geometries)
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
    public virtual Org.Apache.Lucene.Document.ShapeField.DecodedTriangle.TYPE GetHighestDimensionType()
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