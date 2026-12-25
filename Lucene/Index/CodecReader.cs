using Lucene.Codecs;
using Lucene.Search;
using Lucene.Store;

namespace Lucene.Index;

/// <summary>
/// LeafReader implemented by codec APIs.
/// </summary>
public abstract class CodecReader : LeafReader
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected CodecReader()
    {
    }

    /// <summary>
    /// Expert: retrieve underlying StoredFieldsReader
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract StoredFieldsReader GetFieldsReader();
    /// <summary>
    /// Expert: retrieve underlying TermVectorsReader
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract TermVectorsReader GetTermVectorsReader();
    /// <summary>
    /// Expert: retrieve underlying NormsProducer
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract NormsProducer GetNormsReader();
    /// <summary>
    /// Expert: retrieve underlying DocValuesProducer
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract DocValuesProducer GetDocValuesReader();
    /// <summary>
    /// Expert: retrieve underlying FieldsProducer
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract FieldsProducer GetPostingsReader();
    /// <summary>
    /// Expert: retrieve underlying PointsReader
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract PointsReader GetPointsReader();
    /// <summary>
    /// Expert: retrieve underlying VectorReader
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract KnnVectorsReader GetVectorReader();
    public sealed override StoredFields StoredFields()
    {
        StoredFields reader = GetFieldsReader();
        return new AnonymousStoredFields(this, reader);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Prefetch(int docID)
        {
            // Don't trust the codec to do proper checks
            Objects.CheckIndex(docID, this.pclass.MaxDoc());
            reader.Prefetch(docID);
        }

        public override void Document(int docID, StoredFieldVisitor visitor)
        {
            // Don't trust the codec to do proper checks
            Objects.CheckIndex(docID, this.pclass.MaxDoc());
            reader.Document(docID, visitor);
        }

        private readonly CodecReader pclass;
        private readonly StoredFields reader;
        public AnonymousStoredFields(CodecReader pclass, StoredFields reader)
        {
            this.pclass = pclass;
            this.reader = reader;
        }
    }

    public sealed override TermVectors TermVectors()
    {
        TermVectorsReader reader = GetTermVectorsReader();
        if (reader == null)
        {
            return Index.TermVectors.EMPTY;
        }
        else
        {
            return reader;
        }
    }

    public sealed override Terms Terms(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetIndexOptions() == IndexOptions.NONE)
        {
            // Field does not exist or does not index postings
            return null;
        }

        return GetPostingsReader().Terms(field);
    }

    // returns the FieldInfo that corresponds to the given field and type, or
    // null if the field does not exist, or not indexed as the requested
    // DovDocValuesType.
    private FieldInfo GetDVField(string field, DocValuesType type)
    {
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.GetDocValuesType() == DocValuesType.NONE)
        {
            // Field was not indexed with doc values
            return null;
        }

        if (fi.GetDocValuesType() != type)
        {
            // Field DocValues are different than requested type
            return null;
        }

        return fi;
    }

    public sealed override NumericDocValues GetNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.NUMERIC);
        if (fi == null)
        {
            return null;
        }

        return GetDocValuesReader().GetNumeric(fi);
    }

    public sealed override BinaryDocValues GetBinaryDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.BINARY);
        if (fi == null)
        {
            return null;
        }

        return GetDocValuesReader().GetBinary(fi);
    }

    public sealed override SortedDocValues GetSortedDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.SORTED);
        if (fi == null)
        {
            return null;
        }

        return GetDocValuesReader().GetSorted(fi);
    }

    public sealed override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.SORTED_NUMERIC);
        if (fi == null)
        {
            return null;
        }

        return GetDocValuesReader().GetSortedNumeric(fi);
    }

    public sealed override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.SORTED_SET);
        if (fi == null)
        {
            return null;
        }

        return GetDocValuesReader().GetSortedSet(fi);
    }

    public sealed override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.DocValuesSkipIndexType() == DocValuesSkipIndexType.NONE)
        {
            return null;
        }

        return GetDocValuesReader().GetSkipper(fi);
    }

    public sealed override NumericDocValues GetNormValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.HasNorms() == false)
        {
            // Field does not exist or does not index norms
            return null;
        }

        return GetNormsReader().GetNorms(fi);
    }

    public sealed override PointValues GetPointValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetPointDimensionCount() == 0)
        {
            // Field does not exist or does not index points
            return null;
        }

        return GetPointsReader().GetValues(field);
    }

    public sealed override FloatVectorValues GetFloatVectorValues(string field)
    {
        return HasFloatVectors(field) ? GetVectorReader().GetFloatVectorValues(field) : null;
    }

    public sealed override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return HasFloatVectors(field) ? GetVectorReader().GetFloatVectorValues(field, access) : null;
    }

    private bool HasFloatVectors(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        // false if the field does not exist or does not index float vectors
        return fi != null && fi.GetVectorDimension() != 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT32;
    }

    public sealed override ByteVectorValues GetByteVectorValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0 || fi.GetVectorEncoding() != VectorEncoding.BYTE)
        {
            // Field does not exist or does not index vectors
            return null;
        }

        return GetVectorReader().GetByteVectorValues(field);
    }

    public sealed override Float16VectorValues GetFloat16VectorValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0 || fi.GetVectorEncoding() != VectorEncoding.FLOAT16)
        {
            // Field does not exist or does not index vectors
            return null;
        }

        return GetVectorReader().GetFloat16VectorValues(field);
    }

    public sealed override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0 || (fi.GetVectorEncoding() != VectorEncoding.FLOAT32))
        {
            // Field does not exist or does not index vectors
            return;
        }

        GetVectorReader().Search(field, target, knnCollector, acceptDocs);
    }

    public sealed override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0 || fi.GetVectorEncoding() != VectorEncoding.FLOAT16)
        {
            // Field does not exist or does not index vectors
            return;
        }

        GetVectorReader().Search(field, target, knnCollector, acceptDocs);
    }

    public sealed override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0 || fi.GetVectorEncoding() != VectorEncoding.BYTE)
        {
            // Field does not exist or does not index vectors
            return;
        }

        GetVectorReader().Search(field, target, knnCollector, acceptDocs);
    }

    protected internal override void DoClose()
    {
    }

    public override void CheckIntegrity()
    {
        CheckIntegrity(null);
    }

    /// <summary>
    /// <see cref="CheckIntegrity()"/> on behalf of a merge, which is told about so that a long checksum can
    /// notice it has been aborted. Covers exactly what the formats verify for themselves when their
    /// merges begin, and so nothing of the compound file that may contain them.
    /// </summary>
    internal virtual void CheckIntegrity(MergePolicy.OneMerge merge)
    {
        EnsureOpen();
        // terms/postings
        if (GetPostingsReader() != null)
        {
            GetPostingsReader().CheckIntegrity(merge);
        }

        // norms
        if (GetNormsReader() != null)
        {
            GetNormsReader().CheckIntegrity(merge);
        }

        // docvalues
        if (GetDocValuesReader() != null)
        {
            GetDocValuesReader().CheckIntegrity(merge);
        }

        // stored fields
        if (GetFieldsReader() != null)
        {
            GetFieldsReader().CheckIntegrity(merge);
        }

        // term vectors
        if (GetTermVectorsReader() != null)
        {
            GetTermVectorsReader().CheckIntegrity(merge);
        }

        // points
        if (GetPointsReader() != null)
        {
            GetPointsReader().CheckIntegrity(merge);
        }

        // vectors
        if (GetVectorReader() != null)
        {
            GetVectorReader().CheckIntegrity(merge);
        }
    }
}
