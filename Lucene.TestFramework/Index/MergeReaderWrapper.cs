using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Tests.Index;

internal class MergeReaderWrapper : LeafReader
{
    internal readonly CodecReader @in;
    internal readonly FieldsProducer fields;
    internal readonly NormsProducer norms;
    internal readonly DocValuesProducer docValues;
    internal readonly StoredFieldsReader store;
    internal readonly TermVectorsReader vectors;
    internal MergeReaderWrapper(CodecReader @in)
    {
        this.@in = @in;
        FieldsProducer fields = @in.PostingsReader;
        if (fields != null)
        {
            fields = fields.GetMergeInstance();
        }

        this.fields = fields;
        NormsProducer norms = @in.NormsReader;
        if (norms != null)
        {
            norms = norms.GetMergeInstance();
        }

        this.norms = norms;
        DocValuesProducer docValues = @in.DocValuesReader;
        if (docValues != null)
        {
            docValues = docValues.GetMergeInstance();
        }

        this.docValues = docValues;
        StoredFieldsReader store = @in.FieldsReader;
        if (store != null)
        {
            store = store.GetMergeInstance();
        }

        this.store = store;
        TermVectorsReader vectors = @in.TermVectorsReader;
        if (vectors != null)
        {
            vectors = vectors.GetMergeInstance();
        }

        this.vectors = vectors;
    }

    public override Terms GetTerms(string field)
    {
        EnsureOpen();
        // We could check the FieldInfo IndexOptions but there's no point since
        //   PostingsReader will simply return null for fields that don't exist or that have no terms
        // index.
        if (fields == null)
        {
            return null;
        }

        return fields.GetTerms(field);
    }

    public override NumericDocValues GetNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.DocValuesType != DocValuesType.Numeric)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetNumeric(fi);
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.DocValuesType != DocValuesType.Binary)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetBinary(fi);
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.DocValuesType != DocValuesType.Sorted)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetSorted(fi);
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.DocValuesType != DocValuesType.SortedNumeric)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetSortedNumeric(fi);
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.DocValuesType != DocValuesType.SortedSet)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetSortedSet(fi);
    }

    public override NumericDocValues GetNormValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null || !fi.HasNorms)
        {
            // Field does not exist or does not index norms
            return null;
        }

        return norms.GetNorms(fi);
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        EnsureOpen();
        FieldInfo fi = FieldInfos.GetFieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        return docValues.GetSkipper(fi);
    }

    public override FieldInfos FieldInfos => @in.FieldInfos;

    public override IBits LiveDocs => @in.LiveDocs;

    public override void CheckIntegrity()
    {
        @in.CheckIntegrity();
    }

    public override TermVectors GetTermVectors()
    {
        EnsureOpen();
        if (vectors == null)
        {
            return Lucene.Index.TermVectors.Empty;
        }
        else
        {
            return vectors;
        }
    }

    public override PointValues GetPointValues(string fieldName)
    {
        return @in.GetPointValues(fieldName);
    }

    public override FloatVectorValues GetFloatVectorValues(string fieldName)
    {
        return @in.GetFloatVectorValues(fieldName);
    }

    public override Float16VectorValues GetFloat16VectorValues(string field)
    {
        return @in.GetFloat16VectorValues(field);
    }

    public override ByteVectorValues GetByteVectorValues(string fieldName)
    {
        return @in.GetByteVectorValues(fieldName);
    }

    public override void SearchNearestVectors(string field, float[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, short[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, byte[] target, IKnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override int NumDocs => @in.NumDocs;

    public override int MaxDoc => @in.MaxDoc;

    public override StoredFields GetStoredFields()
    {
        EnsureOpen();
        return store;
    }

    protected internal override void DoClose()
    {
        @in.Dispose();
    }

    public override ICacheHelper CoreCacheHelper => @in.CoreCacheHelper;

    public override ICacheHelper ReaderCacheHelper => @in.ReaderCacheHelper;

    public override string ToString()
    {
        return "MergeReaderWrapper(" + @in + ")";
    }

    public override LeafMetaData MetaData => @in.MetaData;
}
