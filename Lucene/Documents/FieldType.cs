using System.Text;
using Lucene.Index;

namespace Lucene.Documents;

/// <summary>
/// Describes the properties of a field.
/// </summary>
public class FieldType : IIndexableFieldType
{
    private bool stored;
    private bool tokenized = true;
    private bool storeTermVectors;
    private bool storeTermVectorOffsets;
    private bool storeTermVectorPositions;
    private bool storeTermVectorPayloads;
    private bool omitNorms;
    private IndexOptions indexOptions = IndexOptions.NONE;
    private bool frozen;
    private DocValuesType docValuesType = Index.DocValuesType.NONE;
    private DocValuesSkipIndexType docValuesSkipIndex = Index.DocValuesSkipIndexType.NONE;
    private int dimensionCount;
    private int indexDimensionCount;
    private int dimensionNumBytes;
    private int vectorDimension;
    private VectorEncoding vectorEncoding = Index.VectorEncoding.FLOAT32;
    private VectorSimilarityFunction vectorSimilarityFunction = Index.VectorSimilarityFunction.EUCLIDEAN;
    private Dictionary<string, string> attributes;
    /// <summary>
    /// Create a new mutable FieldType with all of the properties from <c>ref</c>
    /// </summary>
    public FieldType(IIndexableFieldType @ref)
    {
        this.stored = @ref.IsStored;
        this.tokenized = @ref.IsTokenized;
        this.storeTermVectors = @ref.StoreTermVectors;
        this.storeTermVectorOffsets = @ref.StoreTermVectorOffsets();
        this.storeTermVectorPositions = @ref.StoreTermVectorPositions;
        this.storeTermVectorPayloads = @ref.StoreTermVectorPayloads();
        this.omitNorms = @ref.OmitNorms;
        this.indexOptions = @ref.IndexOptions;
        this.docValuesType = @ref.DocValuesType();
        this.docValuesSkipIndex = @ref.DocValuesSkipIndexType();
        this.dimensionCount = @ref.PointDimensionCount();
        this.indexDimensionCount = @ref.PointIndexDimensionCount();
        this.dimensionNumBytes = @ref.PointNumBytes();
        this.vectorDimension = @ref.VectorDimension();
        this.vectorEncoding = @ref.VectorEncoding();
        this.vectorSimilarityFunction = @ref.VectorSimilarityFunction();
        if (@ref.GetAttributes() != null)
        {
            this.attributes = new Dictionary<string, string>(@ref.GetAttributes());
        } // Do not copy frozen!
    }

    /// <summary>
    /// Create a new FieldType with default properties.
    /// </summary>
    public FieldType()
    {
    }

    /// <summary>
    /// Throws an exception if this FieldType is frozen. Subclasses should call this within setters for
    /// additional state.
    /// </summary>
    protected virtual void CheckIfFrozen()
    {
        if (frozen)
        {
            throw new InvalidOperationException("this FieldType is already frozen and cannot be changed");
        }
    }

    /// <summary>
    /// Prevents future changes. Note, it is recommended that this is called once the FieldTypes's
    /// properties have been set, to prevent unintentional state changes.
    /// </summary>
    public virtual void Freeze()
    {
        this.frozen = true;
    }

    /// <summary>
    /// Returns the frozen FieldTypes's state.
    /// </summary>
    /// <returns><c>true</c> if this FieldType is frozen against future modifications.</returns>
    public virtual bool IsFrozen()
    {
        return frozen;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>false</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetStored(bool)"/>
    public virtual bool IsStored
    {
        get
        {
            return this.stored;
        }
        set
        {
            SetStored(value);
        }
    }

    /// <summary>
    /// Set to <c>true</c> to store this field.
    /// </summary>
    /// <param name="value">true if this field should be stored.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>See <c>Stored()</c></remarks>
    public virtual void SetStored(bool value)
    {
        CheckIfFrozen();
        this.stored = value;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>true</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetTokenized(bool)"/>
    public virtual bool IsTokenized
    {
        get
        {
            return this.tokenized;
        }
        set
        {
            SetTokenized(value);
        }
    }

    /// <summary>
    /// Set to <c>true</c> to tokenize this field's contents via the configured <see cref="Lucene.Analysis.Analyzer"/>.
    /// </summary>
    /// <param name="value">true if this field should be tokenized.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>See <c>Tokenized()</c></remarks>
    public virtual void SetTokenized(bool value)
    {
        CheckIfFrozen();
        this.tokenized = value;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>false</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetStoreTermVectors(bool)"/>
    public virtual bool StoreTermVectors
    {
        get
        {
            return this.storeTermVectors;
        }
        set
        {
            SetStoreTermVectors(value);
        }
    }

    /// <summary>
    /// Set to <c>true</c> if this field's indexed form should be also stored into term vectors.
    /// </summary>
    /// <param name="value">true if this field should store term vectors.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>See <c>StoreTermVectors()</c></remarks>
    public virtual void SetStoreTermVectors(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectors = value;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>false</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetStoreTermVectorOffsets(bool)"/>
    public virtual bool StoreTermVectorOffsets()
    {
        return this.storeTermVectorOffsets;
    }

    /// <summary>
    /// Set to <c>true</c> to also store token character offsets into the term vector for this
    /// field.
    /// </summary>
    /// <param name="value">true if this field should store term vector offsets.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <seealso cref="StoreTermVectorOffsets()"/>
    public virtual void SetStoreTermVectorOffsets(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectorOffsets = value;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>false</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetStoreTermVectorPositions(bool)"/>
    public virtual bool StoreTermVectorPositions
    {
        get
        {
            return this.storeTermVectorPositions;
        }
        set
        {
            SetStoreTermVectorPositions(value);
        }
    }

    /// <summary>
    /// Set to <c>true</c> to also store token positions into the term vector for this field.
    /// </summary>
    /// <param name="value">true if this field should store term vector positions.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>See <c>StoreTermVectorPositions()</c></remarks>
    public virtual void SetStoreTermVectorPositions(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectorPositions = value;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>false</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetStoreTermVectorPayloads(bool)"/>
    public virtual bool StoreTermVectorPayloads()
    {
        return this.storeTermVectorPayloads;
    }

    /// <summary>
    /// Set to <c>true</c> to also store token payloads into the term vector for this field.
    /// </summary>
    /// <param name="value">true if this field should store term vector payloads.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <seealso cref="StoreTermVectorPayloads()"/>
    public virtual void SetStoreTermVectorPayloads(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectorPayloads = value;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>false</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetOmitNorms(bool)"/>
    public virtual bool OmitNorms
    {
        get
        {
            return this.omitNorms;
        }
        set
        {
            SetOmitNorms(value);
        }
    }

    /// <summary>
    /// Set to <c>true</c> to omit normalization values for the field.
    /// </summary>
    /// <param name="value">true if this field should omit norms.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>See <c>OmitNorms()</c></remarks>
    public virtual void SetOmitNorms(bool value)
    {
        CheckIfFrozen();
        this.omitNorms = value;
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>IndexOptions.DOCS_AND_FREQS_AND_POSITIONS</c>.
    /// </para>
    /// </summary>
    /// <seealso cref="SetIndexOptions(IndexOptions)"/>
    public virtual IndexOptions IndexOptions
    {
        get
        {
            return this.indexOptions;
        }
        set
        {
            SetIndexOptions(value);
        }
    }

    /// <summary>
    /// Sets the indexing options for the field:
    /// </summary>
    /// <param name="value">indexing options</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>See <c>IndexOptions()</c></remarks>
    public virtual void SetIndexOptions(IndexOptions value)
    {
        CheckIfFrozen();
        this.indexOptions = value;
    }

    /// <summary>
    /// Enables points indexing.
    /// </summary>
    public virtual void SetDimensions(int dimensionCount, int dimensionNumBytes)
    {
        this.SetDimensions(dimensionCount, dimensionCount, dimensionNumBytes);
    }

    /// <summary>
    /// Enables points indexing with selectable dimension indexing.
    /// </summary>
    public virtual void SetDimensions(int dimensionCount, int indexDimensionCount, int dimensionNumBytes)
    {
        CheckIfFrozen();
        if (dimensionCount < 0)
        {
            throw new ArgumentException("dimensionCount must be >= 0; got " + dimensionCount);
        }

        if (dimensionCount > PointValues.MAX_DIMENSIONS)
        {
            throw new ArgumentException("dimensionCount must be <= " + PointValues.MAX_DIMENSIONS + "; got " + dimensionCount);
        }

        if (indexDimensionCount < 0)
        {
            throw new ArgumentException("indexDimensionCount must be >= 0; got " + indexDimensionCount);
        }

        if (indexDimensionCount > dimensionCount)
        {
            throw new ArgumentException("indexDimensionCount must be <= dimensionCount: " + dimensionCount + "; got " + indexDimensionCount);
        }

        if (indexDimensionCount > PointValues.MAX_INDEX_DIMENSIONS)
        {
            throw new ArgumentException("indexDimensionCount must be <= " + PointValues.MAX_INDEX_DIMENSIONS + "; got " + indexDimensionCount);
        }

        if (dimensionNumBytes < 0)
        {
            throw new ArgumentException("dimensionNumBytes must be >= 0; got " + dimensionNumBytes);
        }

        if (dimensionNumBytes > PointValues.MAX_NUM_BYTES)
        {
            throw new ArgumentException("dimensionNumBytes must be <= " + PointValues.MAX_NUM_BYTES + "; got " + dimensionNumBytes);
        }

        if (dimensionCount == 0)
        {
            if (indexDimensionCount != 0)
            {
                throw new ArgumentException("when dimensionCount is 0, indexDimensionCount must be 0; got " + indexDimensionCount);
            }

            if (dimensionNumBytes != 0)
            {
                throw new ArgumentException("when dimensionCount is 0, dimensionNumBytes must be 0; got " + dimensionNumBytes);
            }
        }
        else if (indexDimensionCount == 0)
        {
            throw new ArgumentException("when dimensionCount is > 0, indexDimensionCount must be > 0; got " + indexDimensionCount);
        }
        else if (dimensionNumBytes == 0)
        {
            throw new ArgumentException("when dimensionNumBytes is 0, dimensionCount must be 0; got " + dimensionCount);
        }

        this.dimensionCount = dimensionCount;
        this.indexDimensionCount = indexDimensionCount;
        this.dimensionNumBytes = dimensionNumBytes;
    }

    public virtual int PointDimensionCount()
    {
        return dimensionCount;
    }

    public virtual int PointIndexDimensionCount()
    {
        return indexDimensionCount;
    }

    public virtual int PointNumBytes()
    {
        return dimensionNumBytes;
    }

    /// <summary>
    /// Enable vector indexing, with the specified number of dimensions and distance function.
    /// </summary>
    public virtual void SetVectorAttributes(int numDimensions, VectorEncoding encoding, VectorSimilarityFunction similarity)
    {
        CheckIfFrozen();
        if (numDimensions <= 0)
        {
            throw new ArgumentException("vector numDimensions must be > 0; got " + numDimensions);
        }

        this.vectorDimension = numDimensions;
        this.vectorSimilarityFunction = Objects.RequireNonNull(similarity);
        this.vectorEncoding = Objects.RequireNonNull(encoding);
    }

    public virtual int VectorDimension()
    {
        return vectorDimension;
    }

    public virtual VectorEncoding VectorEncoding()
    {
        return vectorEncoding;
    }

    public virtual VectorSimilarityFunction VectorSimilarityFunction()
    {
        return vectorSimilarityFunction;
    }

    /// <summary>
    /// <para>
    /// Puts an attribute value.
    /// </para>
    /// <para>
    /// This is a key-value mapping for the field that the codec can use to store additional
    /// metadata.
    /// </para>
    /// <para>
    /// If a value already exists for the field, it will be replaced with the new value. This method
    /// is not thread-safe, user must not add attributes while other threads are indexing documents
    /// with this field type.
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual string PutAttribute(string key, string value)
    {
        CheckIfFrozen();
        if (attributes == null)
        {
            attributes = new Dictionary<string, string>();
        }

        return attributes.Put(key, value);
    }

    public virtual Dictionary<string, string> GetAttributes()
    {
        return attributes;
    }

    /// <summary>
    /// Prints a Field for human consumption.
    /// </summary>
    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        if (IsStored)
        {
            result.Append("stored");
        }

        if (indexOptions != IndexOptions.NONE)
        {
            if (result.Length > 0)
                result.Append(",");
            result.Append("indexed");
            if (IsTokenized)
            {
                result.Append(",tokenized");
            }

            if (StoreTermVectors)
            {
                result.Append(",termVector");
            }

            if (StoreTermVectorOffsets())
            {
                result.Append(",termVectorOffsets");
            }

            if (StoreTermVectorPositions)
            {
                result.Append(",termVectorPosition");
            }

            if (StoreTermVectorPayloads())
            {
                result.Append(",termVectorPayloads");
            }

            if (OmitNorms)
            {
                result.Append(",omitNorms");
            }

            if (indexOptions != IndexOptions.DOCS_AND_FREQS_AND_POSITIONS)
            {
                result.Append(",indexOptions=");
                result.Append(indexOptions);
            }
        }

        if (dimensionCount != 0)
        {
            if (result.Length > 0)
            {
                result.Append(",");
            }

            result.Append("pointDimensionCount=");
            result.Append(dimensionCount);
            result.Append(",pointIndexDimensionCount=");
            result.Append(indexDimensionCount);
            result.Append(",pointNumBytes=");
            result.Append(dimensionNumBytes);
        }

        if (docValuesType != Index.DocValuesType.NONE)
        {
            if (result.Length > 0)
            {
                result.Append(",");
            }

            result.Append("docValuesType=");
            result.Append(docValuesType);
        }

        return result.ToString();
    }

    /// <summary>
    /// <para>
    /// <inheritdoc/>
    /// </para>
    /// <para>
    /// The default is <c>null</c> (no docValues)
    /// </para>
    /// </summary>
    /// <seealso cref="SetDocValuesType(DocValuesType)"/>
    public virtual DocValuesType DocValuesType()
    {
        return docValuesType;
    }

    /// <summary>
    /// Sets the field's DocValuesType
    /// </summary>
    /// <param name="type">DocValues type, or null if no DocValues should be stored.</param>
    /// <exception cref="InvalidOperationException">if this FieldType is frozen against future modifications.</exception>
    /// <seealso cref="DocValuesType()"/>
    public virtual void SetDocValuesType(DocValuesType type)
    {
        CheckIfFrozen();
        docValuesType = type;
    }

    public virtual DocValuesSkipIndexType DocValuesSkipIndexType()
    {
        return docValuesSkipIndex;
    }

    /// <summary>
    /// Set whether to enable a skip index for doc values on this field. This is typically useful on
    /// fields that are part of the index sort, or that
    /// correlate with fields that are part of the index sort, so that values can be expected to be
    /// clustered in the doc ID space.
    /// </summary>
    public virtual void SetDocValuesSkipIndexType(DocValuesSkipIndexType docValuesSkipIndex)
    {
        CheckIfFrozen();
        this.docValuesSkipIndex = docValuesSkipIndex;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + dimensionCount;
        result = prime * result + indexDimensionCount;
        result = prime * result + dimensionNumBytes;
        result = prime * result + docValuesType.GetHashCode();
        result = prime * result + docValuesSkipIndex.GetHashCode();
        result = prime * result + indexOptions.GetHashCode();
        result = prime * result + (omitNorms ? 1231 : 1237);
        result = prime * result + (storeTermVectorOffsets ? 1231 : 1237);
        result = prime * result + (storeTermVectorPayloads ? 1231 : 1237);
        result = prime * result + (storeTermVectorPositions ? 1231 : 1237);
        result = prime * result + (storeTermVectors ? 1231 : 1237);
        result = prime * result + (stored ? 1231 : 1237);
        result = prime * result + (tokenized ? 1231 : 1237);
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        FieldType other = (FieldType)obj;
        if (dimensionCount != other.dimensionCount)
            return false;
        if (indexDimensionCount != other.indexDimensionCount)
            return false;
        if (dimensionNumBytes != other.dimensionNumBytes)
            return false;
        if (docValuesType != other.docValuesType)
            return false;
        if (docValuesSkipIndex != other.docValuesSkipIndex)
            return false;
        if (indexOptions != other.indexOptions)
            return false;
        if (omitNorms != other.omitNorms)
            return false;
        if (storeTermVectorOffsets != other.storeTermVectorOffsets)
            return false;
        if (storeTermVectorPayloads != other.storeTermVectorPayloads)
            return false;
        if (storeTermVectorPositions != other.storeTermVectorPositions)
            return false;
        if (storeTermVectors != other.storeTermVectors)
            return false;
        if (stored != other.stored)
            return false;
        if (tokenized != other.tokenized)
            return false;
        return true;
    }
}
