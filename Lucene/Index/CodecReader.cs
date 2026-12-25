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
    public abstract StoredFieldsReader FieldsReader { get; }
    /// <summary>
    /// Expert: retrieve underlying TermVectorsReader
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract TermVectorsReader TermVectorsReader { get; }
    /// <summary>
    /// Expert: retrieve underlying NormsProducer
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract NormsProducer NormsReader { get; }
    /// <summary>
    /// Expert: retrieve underlying DocValuesProducer
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract DocValuesProducer DocValuesReader { get; }
    /// <summary>
    /// Expert: retrieve underlying FieldsProducer
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract FieldsProducer PostingsReader { get; }
    /// <summary>
    /// Expert: retrieve underlying PointsReader
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract PointsReader PointsReader { get; }
    /// <summary>
    /// Expert: retrieve underlying VectorReader
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public abstract KnnVectorsReader VectorReader { get; }
    public sealed override StoredFields GetStoredFields()
    {
        StoredFields reader = FieldsReader;
        return new AnonymousStoredFields(this, reader);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Prefetch(int docID)
        {
            // Don't trust the codec to do proper checks
            Objects.CheckIndex(docID, this.pclass.MaxDoc);
            reader.Prefetch(docID);
        }

        public override void VisitDocument(int docID, StoredFieldVisitor visitor)
        {
            // Don't trust the codec to do proper checks
            Objects.CheckIndex(docID, this.pclass.MaxDoc);
            reader.VisitDocument(docID, visitor);
        }

        private readonly CodecReader pclass;
        private readonly StoredFields reader;
        public AnonymousStoredFields(CodecReader pclass, StoredFields reader)
        {
            this.pclass = pclass;
            this.reader = reader;
        }
    }

    public sealed override TermVectors GetTermVectors()
    {
        TermVectorsReader reader = TermVectorsReader;
        if (reader == null)
        {
            return Index.TermVectors.Empty;
        }
        else
        {
            return reader;
        }
    }

    public sealed override Terms GetTerms(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.IndexOptions == IndexOptions.None)
        {
            // Field does not exist or does not index postings
            return null;
        }

        return PostingsReader.GetTerms(field);
    }

    // returns the FieldInfo that corresponds to the given field and type, or
    // null if the field does not exist, or not indexed as the requested
    // DovDocValuesType.
    private FieldInfo GetDVField(string field, DocValuesType type)
    {
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.DocValuesType == DocValuesType.None)
        {
            // Field was not indexed with doc values
            return null;
        }

        if (fi.DocValuesType != type)
        {
            // Field DocValues are different than requested type
            return null;
        }

        return fi;
    }

    public sealed override NumericDocValues GetNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.Numeric);
        if (fi == null)
        {
            return null;
        }

        return DocValuesReader.GetNumeric(fi);
    }

    public sealed override BinaryDocValues GetBinaryDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.Binary);
        if (fi == null)
        {
            return null;
        }

        return DocValuesReader.GetBinary(fi);
    }

    public sealed override SortedDocValues GetSortedDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.Sorted);
        if (fi == null)
        {
            return null;
        }

        return DocValuesReader.GetSorted(fi);
    }

    public sealed override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.SortedNumeric);
        if (fi == null)
        {
            return null;
        }

        return DocValuesReader.GetSortedNumeric(fi);
    }

    public sealed override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetDVField(field, DocValuesType.SortedSet);
        if (fi == null)
        {
            return null;
        }

        return DocValuesReader.GetSortedSet(fi);
    }

    public sealed override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.DocValuesSkipIndexType == DocValuesSkipIndexType.None)
        {
            return null;
        }

        return DocValuesReader.GetSkipper(fi);
    }

    public sealed override NumericDocValues GetNormValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.HasNorms == false)
        {
            // Field does not exist or does not index norms
            return null;
        }

        return NormsReader.GetNorms(fi);
    }

    public sealed override PointValues GetPointValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.PointDimensionCount == 0)
        {
            // Field does not exist or does not index points
            return null;
        }

        return PointsReader.GetValues(field);
    }

    public sealed override FloatVectorValues GetFloatVectorValues(string field)
    {
        return HasFloatVectors(field) ? VectorReader.GetFloatVectorValues(field) : null;
    }

    public sealed override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
    {
        return HasFloatVectors(field) ? VectorReader.GetFloatVectorValues(field, access) : null;
    }

    private bool HasFloatVectors(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        // false if the field does not exist or does not index float vectors
        return fi != null && fi.VectorDimension != 0 && fi.VectorEncoding == VectorEncoding.Float32;
    }

    public sealed override ByteVectorValues GetByteVectorValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.VectorDimension == 0 || fi.VectorEncoding != VectorEncoding.Byte)
        {
            // Field does not exist or does not index vectors
            return null;
        }

        return VectorReader.GetByteVectorValues(field);
    }

    public sealed override Float16VectorValues GetFloat16VectorValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.VectorDimension == 0 || fi.VectorEncoding != VectorEncoding.Float16)
        {
            // Field does not exist or does not index vectors
            return null;
        }

        return VectorReader.GetFloat16VectorValues(field);
    }

    public sealed override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.VectorDimension == 0 || (fi.VectorEncoding != VectorEncoding.Float32))
        {
            // Field does not exist or does not index vectors
            return;
        }

        VectorReader.Search(field, target, knnCollector, acceptDocs);
    }

    public sealed override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.VectorDimension == 0 || fi.VectorEncoding != VectorEncoding.Float16)
        {
            // Field does not exist or does not index vectors
            return;
        }

        VectorReader.Search(field, target, knnCollector, acceptDocs);
    }

    public sealed override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || fi.VectorDimension == 0 || fi.VectorEncoding != VectorEncoding.Byte)
        {
            // Field does not exist or does not index vectors
            return;
        }

        VectorReader.Search(field, target, knnCollector, acceptDocs);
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
        if (PostingsReader != null)
        {
            PostingsReader.CheckIntegrity(merge);
        }

        // norms
        if (NormsReader != null)
        {
            NormsReader.CheckIntegrity(merge);
        }

        // docvalues
        if (DocValuesReader != null)
        {
            DocValuesReader.CheckIntegrity(merge);
        }

        // stored fields
        if (FieldsReader != null)
        {
            FieldsReader.CheckIntegrity(merge);
        }

        // term vectors
        if (TermVectorsReader != null)
        {
            TermVectorsReader.CheckIntegrity(merge);
        }

        // points
        if (PointsReader != null)
        {
            PointsReader.CheckIntegrity(merge);
        }

        // vectors
        if (VectorReader != null)
        {
            VectorReader.CheckIntegrity(merge);
        }
    }
}
