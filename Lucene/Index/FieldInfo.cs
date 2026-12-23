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

namespace Lucene.Index;
public sealed class FieldInfo
{
    /// <summary>
    /// Field's name
    /// </summary>
    public readonly string name;
    /// <summary>
    /// Internal field number
    /// </summary>
    public readonly int number;
    private DocValuesType docValuesType = DocValuesType.NONE;
    private readonly DocValuesSkipIndexType docValuesSkipIndex;
    // True if any document indexed term vectors
    private bool storeTermVector;
    // omit norms associated with indexed fields
    private bool omitNorms;
    private readonly IndexOptions indexOptions;
    // whether this field stores payloads together with term positions
    private bool storePayloads;
    private IDictionary<string, string> attributes;
    private long dvGen;
    /// <summary>
    /// If both of these are positive it means this field indexed points (see {@link
    /// lucene.codecs.PointsFormat}).
    /// </summary>
    private int pointDimensionCount;
    private int pointIndexDimensionCount;
    private int pointNumBytes;
    // if it is a positive value, it means this field indexes vectors
    private readonly int vectorDimension;
    private readonly VectorEncoding vectorEncoding;
    private readonly VectorSimilarityFunction vectorSimilarityFunction;
    // whether this field is used as the soft-deletes field
    private readonly bool softDeletesField;
    private readonly bool isParentField;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public FieldInfo(string name, int number, bool storeTermVector, bool omitNorms, bool storePayloads, IndexOptions indexOptions, DocValuesType docValues, DocValuesSkipIndexType docValuesSkipIndex, long dvGen, IDictionary<string, string> attributes, int pointDimensionCount, int pointIndexDimensionCount, int pointNumBytes, int vectorDimension, VectorEncoding vectorEncoding, VectorSimilarityFunction vectorSimilarityFunction, bool softDeletesField, bool isParentField)
    {
        this.name = Objects.RequireNonNull(name);
        this.number = number;
        this.docValuesType = Objects.RequireNonNull(docValues, "DocValuesType must not be null (field: \"" + name + "\")");
        this.docValuesSkipIndex = docValuesSkipIndex;
        this.indexOptions = Objects.RequireNonNull(indexOptions, "IndexOptions must not be null (field: \"" + name + "\")");
        if (indexOptions != IndexOptions.NONE)
        {
            this.storeTermVector = storeTermVector;
            this.storePayloads = storePayloads;
            this.omitNorms = omitNorms;
        }
        else
        {
            // for non-indexed fields, leave defaults
            this.storeTermVector = false;
            this.storePayloads = false;
            this.omitNorms = false;
        }

        this.dvGen = dvGen;
        this.attributes = Map.CopyOf(Objects.RequireNonNull(attributes));
        this.pointDimensionCount = pointDimensionCount;
        this.pointIndexDimensionCount = pointIndexDimensionCount;
        this.pointNumBytes = pointNumBytes;
        this.vectorDimension = vectorDimension;
        this.vectorEncoding = vectorEncoding;
        this.vectorSimilarityFunction = vectorSimilarityFunction;
        this.softDeletesField = softDeletesField;
        this.isParentField = isParentField;
        this.CheckConsistency();
    }

    /// <summary>
    /// Check correctness of the FieldInfo options
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if some options are incorrect</exception>
    public void CheckConsistency()
    {
        if (indexOptions == null)
        {
            throw new ArgumentException("IndexOptions must not be null (field: '" + name + "')");
        }

        if (indexOptions != IndexOptions.NONE)
        {
            // Cannot store payloads unless positions are indexed:
            if (!indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS) && storePayloads)
            {
                throw new ArgumentException("indexed field '" + name + "' cannot have payloads without positions");
            }
        }
        else
        {
            if (storeTermVector)
            {
                throw new ArgumentException("non-indexed field '" + name + "' cannot store term vectors");
            }

            if (storePayloads)
            {
                throw new ArgumentException("non-indexed field '" + name + "' cannot store payloads");
            }

            if (omitNorms)
            {
                throw new ArgumentException("non-indexed field '" + name + "' cannot omit norms");
            }
        }

        if (docValuesType == null)
        {
            throw new ArgumentException("DocValuesType must not be null (field: '" + name + "')");
        }

        if (docValuesSkipIndex.IsCompatibleWith(docValuesType) == false)
        {
            throw new ArgumentException("field '" + name + "' cannot have docValuesSkipIndexType=" + docValuesSkipIndex + " with doc values type " + docValuesType);
        }

        if (dvGen != -1 && docValuesType == DocValuesType.NONE)
        {
            throw new ArgumentException("field '" + name + "' cannot have a docvalues update generation without having docvalues");
        }

        if (pointDimensionCount < 0)
        {
            throw new ArgumentException("pointDimensionCount must be >= 0; got " + pointDimensionCount + " (field: '" + name + "')");
        }

        if (pointIndexDimensionCount < 0)
        {
            throw new ArgumentException("pointIndexDimensionCount must be >= 0; got " + pointIndexDimensionCount + " (field: '" + name + "')");
        }

        if (pointNumBytes < 0)
        {
            throw new ArgumentException("pointNumBytes must be >= 0; got " + pointNumBytes + " (field: '" + name + "')");
        }

        if (pointDimensionCount != 0 && pointNumBytes == 0)
        {
            throw new ArgumentException("pointNumBytes must be > 0 when pointDimensionCount=" + pointDimensionCount + " (field: '" + name + "')");
        }

        if (pointIndexDimensionCount != 0 && pointDimensionCount == 0)
        {
            throw new ArgumentException("pointIndexDimensionCount must be 0 when pointDimensionCount=0" + " (field: '" + name + "')");
        }

        if (pointNumBytes != 0 && pointDimensionCount == 0)
        {
            throw new ArgumentException("pointDimensionCount must be > 0 when pointNumBytes=" + pointNumBytes + " (field: '" + name + "')");
        }

        if (vectorSimilarityFunction == null)
        {
            throw new ArgumentException("Vector similarity function must not be null (field: '" + name + "')");
        }

        if (vectorDimension < 0)
        {
            throw new ArgumentException("vectorDimension must be >=0; got " + vectorDimension + " (field: '" + name + "')");
        }

        if (softDeletesField && isParentField)
        {
            throw new ArgumentException("field can't be used as soft-deletes field and parent document field (field: '" + name + "')");
        }
    }

    /// <summary>
    /// Verify that the provided FieldInfo has the same schema as this FieldInfo
    /// </summary>
    /// <param name = "o">– other FieldInfo whose schema is verified against this FieldInfo's schema</param>
    /// <exception cref = "IllegalArgumentException">if the field schemas are not the same</exception>
    internal void VerifySameSchema(FieldInfo o)
    {
        string fieldName = this.name;
        VerifySameIndexOptions(fieldName, this.indexOptions, o.GetIndexOptions());
        if (this.indexOptions != IndexOptions.NONE)
        {
            VerifySameOmitNorms(fieldName, this.omitNorms, o.omitNorms);
            VerifySameStoreTermVectors(fieldName, this.storeTermVector, o.storeTermVector);
        }

        VerifySameDocValuesType(fieldName, this.docValuesType, o.docValuesType);
        VerifySameDocValuesSkipIndex(fieldName, this.docValuesSkipIndex, o.docValuesSkipIndex);
        VerifySamePointsOptions(fieldName, this.pointDimensionCount, this.pointIndexDimensionCount, this.pointNumBytes, o.pointDimensionCount, o.pointIndexDimensionCount, o.pointNumBytes);
        VerifySameVectorOptions(fieldName, this.vectorDimension, this.vectorEncoding, this.vectorSimilarityFunction, o.vectorDimension, o.vectorEncoding, o.vectorSimilarityFunction);
    }

    /// <summary>
    /// Verify that the provided index options are the same
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if they are not the same</exception>
    internal static void VerifySameIndexOptions(string fieldName, IndexOptions indexOptions1, IndexOptions indexOptions2)
    {
        if (indexOptions1 != indexOptions2)
        {
            throw new ArgumentException("cannot change field \"" + fieldName + "\" from index options=" + indexOptions1 + " to inconsistent index options=" + indexOptions2);
        }
    }

    /// <summary>
    /// Verify that the provided docValues type are the same
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if they are not the same</exception>
    internal static void VerifySameDocValuesType(string fieldName, DocValuesType docValuesType1, DocValuesType docValuesType2)
    {
        if (docValuesType1 != docValuesType2)
        {
            throw new ArgumentException("cannot change field \"" + fieldName + "\" from doc values type=" + docValuesType1 + " to inconsistent doc values type=" + docValuesType2);
        }
    }

    /// <summary>
    /// Verify that the provided docValues type are the same
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if they are not the same</exception>
    internal static void VerifySameDocValuesSkipIndex(string fieldName, DocValuesSkipIndexType hasDocValuesSkipIndex1, DocValuesSkipIndexType hasDocValuesSkipIndex2)
    {
        if (hasDocValuesSkipIndex1 != hasDocValuesSkipIndex2)
        {
            throw new ArgumentException("cannot change field \"" + fieldName + "\" from docValuesSkipIndexType=" + hasDocValuesSkipIndex1 + " to inconsistent docValuesSkipIndexType=" + hasDocValuesSkipIndex2);
        }
    }

    /// <summary>
    /// Verify that the provided store term vectors options are the same
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if they are not the same</exception>
    internal static void VerifySameStoreTermVectors(string fieldName, bool storeTermVector1, bool storeTermVector2)
    {
        if (storeTermVector1 != storeTermVector2)
        {
            throw new ArgumentException("cannot change field \"" + fieldName + "\" from storeTermVector=" + JavaText.Format(storeTermVector1) + " to inconsistent storeTermVector=" + JavaText.Format(storeTermVector2));
        }
    }

    /// <summary>
    /// Verify that the provided omitNorms are the same
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if they are not the same</exception>
    internal static void VerifySameOmitNorms(string fieldName, bool omitNorms1, bool omitNorms2)
    {
        if (omitNorms1 != omitNorms2)
        {
            throw new ArgumentException("cannot change field \"" + fieldName + "\" from omitNorms=" + JavaText.Format(omitNorms1) + " to inconsistent omitNorms=" + JavaText.Format(omitNorms2));
        }
    }

    /// <summary>
    /// Verify that the provided points indexing options are the same
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if they are not the same</exception>
    internal static void VerifySamePointsOptions(string fieldName, int pointDimensionCount1, int indexDimensionCount1, int numBytes1, int pointDimensionCount2, int indexDimensionCount2, int numBytes2)
    {
        if (pointDimensionCount1 != pointDimensionCount2 || indexDimensionCount1 != indexDimensionCount2 || numBytes1 != numBytes2)
        {
            throw new ArgumentException("cannot change field \"" + fieldName + "\" from points dimensionCount=" + pointDimensionCount1 + ", indexDimensionCount=" + indexDimensionCount1 + ", numBytes=" + numBytes1 + " to inconsistent dimensionCount=" + pointDimensionCount2 + ", indexDimensionCount=" + indexDimensionCount2 + ", numBytes=" + numBytes2);
        }
    }

    /// <summary>
    /// Verify that the provided vector indexing options are the same
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if they are not the same</exception>
    internal static void VerifySameVectorOptions(string fieldName, int vd1, VectorEncoding ve1, VectorSimilarityFunction vsf1, int vd2, VectorEncoding ve2, VectorSimilarityFunction vsf2)
    {
        if (vd1 != vd2 || vsf1 != vsf2 || ve1 != ve2)
        {
            throw new ArgumentException("cannot change field \"" + fieldName + "\" from vector dimension=" + vd1 + ", vector encoding=" + ve1 + ", vector similarity function=" + vsf1 + " to inconsistent vector dimension=" + vd2 + ", vector encoding=" + ve2 + ", vector similarity function=" + vsf2);
        }
    }

    /// <summary>
    /// Record that this field is indexed with points, with the specified number of dimensions and
    /// bytes per dimension.
    /// </summary>
    public void SetPointDimensions(int dimensionCount, int indexDimensionCount, int numBytes)
    {
        if (dimensionCount <= 0)
        {
            throw new ArgumentException("point dimension count must be >= 0; got " + dimensionCount + " for field=\"" + name + "\"");
        }

        if (indexDimensionCount > PointValues.MAX_INDEX_DIMENSIONS)
        {
            throw new ArgumentException("point index dimension count must be < PointValues.MAX_INDEX_DIMENSIONS (= " + PointValues.MAX_INDEX_DIMENSIONS + "); got " + indexDimensionCount + " for field=\"" + name + "\"");
        }

        if (indexDimensionCount > dimensionCount)
        {
            throw new ArgumentException("point index dimension count must be <= point dimension count (= " + dimensionCount + "); got " + indexDimensionCount + " for field=\"" + name + "\"");
        }

        if (numBytes <= 0)
        {
            throw new ArgumentException("point numBytes must be >= 0; got " + numBytes + " for field=\"" + name + "\"");
        }

        if (numBytes > PointValues.MAX_NUM_BYTES)
        {
            throw new ArgumentException("point numBytes must be <= PointValues.MAX_NUM_BYTES (= " + PointValues.MAX_NUM_BYTES + "); got " + numBytes + " for field=\"" + name + "\"");
        }

        if (pointDimensionCount != 0 && pointDimensionCount != dimensionCount)
        {
            throw new ArgumentException("cannot change point dimension count from " + pointDimensionCount + " to " + dimensionCount + " for field=\"" + name + "\"");
        }

        if (pointIndexDimensionCount != 0 && pointIndexDimensionCount != indexDimensionCount)
        {
            throw new ArgumentException("cannot change point index dimension count from " + pointIndexDimensionCount + " to " + indexDimensionCount + " for field=\"" + name + "\"");
        }

        if (pointNumBytes != 0 && pointNumBytes != numBytes)
        {
            throw new ArgumentException("cannot change point numBytes from " + pointNumBytes + " to " + numBytes + " for field=\"" + name + "\"");
        }

        pointDimensionCount = dimensionCount;
        pointIndexDimensionCount = indexDimensionCount;
        pointNumBytes = numBytes;
        this.CheckConsistency();
    }

    /// <summary>
    /// Return point data dimension count
    /// </summary>
    public int GetPointDimensionCount()
    {
        return pointDimensionCount;
    }

    /// <summary>
    /// Return point data dimension count
    /// </summary>
    public int GetPointIndexDimensionCount()
    {
        return pointIndexDimensionCount;
    }

    /// <summary>
    /// Return number of bytes per dimension
    /// </summary>
    public int GetPointNumBytes()
    {
        return pointNumBytes;
    }

    /// <summary>
    /// Returns the number of dimensions of the vector value
    /// </summary>
    public int GetVectorDimension()
    {
        return vectorDimension;
    }

    /// <summary>
    /// Returns the number of dimensions of the vector value
    /// </summary>
    public VectorEncoding GetVectorEncoding()
    {
        return vectorEncoding;
    }

    /// <summary>
    /// Returns {@link VectorSimilarityFunction} for the field
    /// </summary>
    public VectorSimilarityFunction GetVectorSimilarityFunction()
    {
        return vectorSimilarityFunction;
    }

    /// <summary>
    /// Record that this field is indexed with docvalues, with the specified type
    /// </summary>
    public void SetDocValuesType(DocValuesType type)
    {
        if (type == null)
        {
            throw new NullReferenceException("DocValuesType must not be null (field: \"" + name + "\")");
        }

        if (docValuesType != DocValuesType.NONE && type != DocValuesType.NONE && docValuesType != type)
        {
            throw new ArgumentException("cannot change DocValues type from " + docValuesType + " to " + type + " for field \"" + name + "\"");
        }

        docValuesType = type;
        this.CheckConsistency();
    }

    /// <summary>
    /// Returns IndexOptions for the field, or IndexOptions.NONE if the field is not indexed
    /// </summary>
    public IndexOptions GetIndexOptions()
    {
        return indexOptions;
    }

    /// <summary>
    /// Returns name of this field
    /// </summary>
    /// <returns>name</returns>
    public string GetName()
    {
        return name;
    }

    /// <summary>
    /// Returns the field number
    /// </summary>
    /// <returns>field number</returns>
    public int GetFieldNumber()
    {
        return number;
    }

    /// <summary>
    /// Returns {@link DocValuesType} of the docValues; this is {@code DocValuesType.NONE} if the field
    /// has no docvalues.
    /// </summary>
    public DocValuesType GetDocValuesType()
    {
        return docValuesType;
    }

    /// <summary>
    /// Returns true if, and only if, this field has a skip index.
    /// </summary>
    public DocValuesSkipIndexType DocValuesSkipIndexType()
    {
        return docValuesSkipIndex;
    }

    /// <summary>
    /// Sets the docValues generation of this field.
    /// </summary>
    internal void SetDocValuesGen(long dvGen)
    {
        this.dvGen = dvGen;
        this.CheckConsistency();
    }

    /// <summary>
    /// Returns the docValues generation of this field, or -1 if no docValues updates exist for it.
    /// </summary>
    public long GetDocValuesGen()
    {
        return dvGen;
    }

    internal void SetStoreTermVectors()
    {
        storeTermVector = true;
        this.CheckConsistency();
    }

    internal void SetStorePayloads()
    {
        if (indexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS))
        {
            storePayloads = true;
        }

        this.CheckConsistency();
    }

    /// <summary>
    /// Returns true if norms are explicitly omitted for this field
    /// </summary>
    public bool OmitsNorms()
    {
        return omitNorms;
    }

    /// <summary>
    /// Omit norms for this field.
    /// </summary>
    public void SetOmitsNorms()
    {
        if (indexOptions == IndexOptions.NONE)
        {
            throw new InvalidOperationException("cannot omit norms: this field is not indexed");
        }

        omitNorms = true;
        this.CheckConsistency();
    }

    /// <summary>
    /// Returns true if this field actually has any norms.
    /// </summary>
    public bool HasNorms()
    {
        return indexOptions != IndexOptions.NONE && omitNorms == false;
    }

    /// <summary>
    /// Returns true if any payloads exist for this field.
    /// </summary>
    public bool HasPayloads()
    {
        return storePayloads;
    }

    /// <summary>
    /// Returns true if any term vectors exist for this field.
    /// </summary>
    public bool HasTermVectors()
    {
        return storeTermVector;
    }

    /// <summary>
    /// Returns whether any (numeric) vector values exist for this field
    /// </summary>
    public bool HasVectorValues()
    {
        return vectorDimension > 0;
    }

    /// <summary>
    /// Get a codec attribute value, or null if it does not exist
    /// </summary>
    public string GetAttribute(string key)
    {
        lock (this)
        {
            return attributes.GetValueOrDefaultNullable(key);
        }
    }

    /// <summary>
    /// Puts a codec attribute value.
    /// 
    /// <p>This is a key-value mapping for the field that the codec can use to store additional
    /// metadata, and will be available to the codec when reading the segment via {@link
    /// #getAttribute(String)}
    /// 
    /// <p>If a value already exists for the key in the field, it will be replaced with the new value.
    /// If the value of the attributes for a same field is changed between the documents, the behaviour
    /// after merge is undefined.
    /// </summary>
    public string PutAttribute(string key, string value)
    {
        lock (this)
        {
            Dictionary<string, string> newMap = new Dictionary<string, string>(attributes);
            string oldValue = newMap.Put(key, value);
            // This needs to be thread-safe as multiple threads may be updating (different) attributes
            // concurrently due to concurrent merging.
            attributes = Collections.UnmodifiableMap(newMap);
            return oldValue;
        }
    }

    /// <summary>
    /// Puts some codec attribute values.
    /// 
    /// <p>If multiples attributes need to be added {@code putAttributes} is more efficient than
    /// calling {@code putAttribute} multiple times as it avoid unnecessary copies and synchronisation.
    /// </summary>
    public void PutAttributes(IDictionary<string, string> map)
    {
        lock (this)
        {
            Dictionary<string, string> newMap = new Dictionary<string, string>(attributes);
            newMap.PutAll(map);
            // This needs to be thread-safe as multiple threads may be updating (different) attributes
            // concurrently due to concurrent merging.
            attributes = Collections.UnmodifiableMap(newMap);
        }
    }

    /// <summary>
    /// Returns internal codec attributes map.
    /// </summary>
    public IDictionary<string, string> Attributes()
    {
        lock (this)
        {
            return attributes;
        }
    }

    /// <summary>
    /// Returns true if this field is configured and used as the soft-deletes field. See {@link
    /// IndexWriterConfig#softDeletesField}
    /// </summary>
    public bool IsSoftDeletesField()
    {
        return softDeletesField;
    }

    /// <summary>
    /// Returns true if this field is configured and used as the parent document field field. See
    /// {@link IndexWriterConfig#setParentField(String)}
    /// </summary>
    public bool IsParentField()
    {
        return isParentField;
    }

    /// <summary>
    /// Returns true if the field has custom term frequencies indexed that are to be treated as opaque
    /// values, while the term frequency for statistical and scoring purposes is treated as 1.
    /// </summary>
    public bool IsTermDocField()
    {
        return indexOptions == IndexOptions.DOCS_AND_CUSTOM_FREQS;
    }
}