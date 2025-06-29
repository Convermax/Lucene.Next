using Lucene.Analysis;
using Lucene.Index;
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
public class FieldType : IndexableFieldType
{
    private bool stored;
    private bool tokenized = true;
    private bool storeTermVectors;
    private bool storeTermVectorOffsets;
    private bool storeTermVectorPositions;
    private bool storeTermVectorPayloads;
    private bool omitNorms;
    private IndexOptions indexOptions = Index.IndexOptions.NONE;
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
    /// Create a new mutable FieldType with all of the properties from <code>ref</code>
    /// </summary>
    public FieldType(IndexableFieldType @ref)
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
            this.attributes = new Dictionary<string,string>(@ref.GetAttributes());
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
    /// <returns><code>true</code> if this FieldType is frozen against future modifications.</returns>
    public virtual bool IsFrozen()
    {
        return frozen;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>false</code>.
    /// </summary>
    /// <remarks>@see#setStored(boolean)</remarks>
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
    /// Set to <code>true</code> to store this field.
    /// </summary>
    /// <param name = "value">true if this field should be stored.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#stored()</remarks>
    public virtual void SetStored(bool value)
    {
        CheckIfFrozen();
        this.stored = value;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>true</code>.
    /// </summary>
    /// <remarks>@see#setTokenized(boolean)</remarks>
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
    /// Set to <code>true</code> to tokenize this field's contents via the configured {@link Analyzer}.
    /// </summary>
    /// <param name = "value">true if this field should be tokenized.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#tokenized()</remarks>
    public virtual void SetTokenized(bool value)
    {
        CheckIfFrozen();
        this.tokenized = value;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>false</code>.
    /// </summary>
    /// <remarks>@see#setStoreTermVectors(boolean)</remarks>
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
    /// Set to <code>true</code> if this field's indexed form should be also stored into term vectors.
    /// </summary>
    /// <param name = "value">true if this field should store term vectors.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#storeTermVectors()</remarks>
    public virtual void SetStoreTermVectors(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectors = value;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>false</code>.
    /// </summary>
    /// <remarks>@see#setStoreTermVectorOffsets(boolean)</remarks>
    public virtual bool StoreTermVectorOffsets()
    {
        return this.storeTermVectorOffsets;
    }

    /// <summary>
    /// Set to <code>true</code> to also store token character offsets into the term vector for this
    /// field.
    /// </summary>
    /// <param name = "value">true if this field should store term vector offsets.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#storeTermVectorOffsets()</remarks>
    public virtual void SetStoreTermVectorOffsets(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectorOffsets = value;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>false</code>.
    /// </summary>
    /// <remarks>@see#setStoreTermVectorPositions(boolean)</remarks>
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
    /// Set to <code>true</code> to also store token positions into the term vector for this field.
    /// </summary>
    /// <param name = "value">true if this field should store term vector positions.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#storeTermVectorPositions()</remarks>
    public virtual void SetStoreTermVectorPositions(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectorPositions = value;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>false</code>.
    /// </summary>
    /// <remarks>@see#setStoreTermVectorPayloads(boolean)</remarks>
    public virtual bool StoreTermVectorPayloads()
    {
        return this.storeTermVectorPayloads;
    }

    /// <summary>
    /// Set to <code>true</code> to also store token payloads into the term vector for this field.
    /// </summary>
    /// <param name = "value">true if this field should store term vector payloads.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#storeTermVectorPayloads()</remarks>
    public virtual void SetStoreTermVectorPayloads(bool value)
    {
        CheckIfFrozen();
        this.storeTermVectorPayloads = value;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>false</code>.
    /// </summary>
    /// <remarks>@see#setOmitNorms(boolean)</remarks>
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
    /// Set to <code>true</code> to omit normalization values for the field.
    /// </summary>
    /// <param name = "value">true if this field should omit norms.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#omitNorms()</remarks>
    public virtual void SetOmitNorms(bool value)
    {
        CheckIfFrozen();
        this.omitNorms = value;
    }

    /// <summary>
    /// {@inheritDoc}
    /// 
    /// <p>The default is {@link IndexOptions#DOCS_AND_FREQS_AND_POSITIONS}.
    /// </summary>
    /// <remarks>@see#setIndexOptions(IndexOptions)</remarks>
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
    /// <param name = "value">indexing options</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#indexOptions()</remarks>
    public virtual void SetIndexOptions(IndexOptions value)
    {
        CheckIfFrozen();
        if (value == null)
        {
            throw new NullReferenceException("IndexOptions must not be null");
        }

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
    /// Puts an attribute value.
    /// 
    /// <p>This is a key-value mapping for the field that the codec can use to store additional
    /// metadata.
    /// 
    /// <p>If a value already exists for the field, it will be replaced with the new value. This method
    /// is not thread-safe, user must not add attributes while other threads are indexing documents
    /// with this field type.
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public virtual string PutAttribute(string key, string value)
    {
        CheckIfFrozen();
        if (attributes == null)
        {
            attributes = new Dictionary<string,string>();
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

        if (indexOptions != Index.IndexOptions.NONE)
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

            if (indexOptions != Index.IndexOptions.DOCS_AND_FREQS_AND_POSITIONS)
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
    /// {@inheritDoc}
    /// 
    /// <p>The default is <code>null</code> (no docValues)
    /// </summary>
    /// <remarks>@see#setDocValuesType(DocValuesType)</remarks>
    public virtual DocValuesType DocValuesType()
    {
        return docValuesType;
    }

    /// <summary>
    /// Sets the field's DocValuesType
    /// </summary>
    /// <param name = "type">DocValues type, or null if no DocValues should be stored.</param>
    /// <exception cref = "IllegalStateException">if this FieldType is frozen against future modifications.</exception>
    /// <remarks>@see#docValuesType()</remarks>
    public virtual void SetDocValuesType(DocValuesType type)
    {
        CheckIfFrozen();
        if (type == null)
        {
            throw new NullReferenceException("DocValuesType must not be null");
        }

        docValuesType = type;
    }

    public virtual DocValuesSkipIndexType DocValuesSkipIndexType()
    {
        return docValuesSkipIndex;
    }

    /// <summary>
    /// Set whether to enable a skip index for doc values on this field. This is typically useful on
    /// fields that are part of the {@link IndexWriterConfig#setIndexSort index sort}, or that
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
        result = prime * result + ((docValuesType == null) ? 0 : docValuesType.GetHashCode());
        result = prime * result + (docValuesSkipIndex == null ? 0 : docValuesSkipIndex.GetHashCode());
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
        FieldType other = (FieldType)(obj);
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