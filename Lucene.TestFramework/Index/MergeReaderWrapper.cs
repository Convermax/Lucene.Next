using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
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
        FieldsProducer fields = @in.GetPostingsReader();
        if (fields != null)
        {
            fields = fields.GetMergeInstance();
        }

        this.fields = fields;
        NormsProducer norms = @in.GetNormsReader();
        if (norms != null)
        {
            norms = norms.GetMergeInstance();
        }

        this.norms = norms;
        DocValuesProducer docValues = @in.GetDocValuesReader();
        if (docValues != null)
        {
            docValues = docValues.GetMergeInstance();
        }

        this.docValues = docValues;
        StoredFieldsReader store = @in.GetFieldsReader();
        if (store != null)
        {
            store = store.GetMergeInstance();
        }

        this.store = store;
        TermVectorsReader vectors = @in.GetTermVectorsReader();
        if (vectors != null)
        {
            vectors = vectors.GetMergeInstance();
        }

        this.vectors = vectors;
    }

    public override Terms Terms(string field)
    {
        EnsureOpen();
        // We could check the FieldInfo IndexOptions but there's no point since
        //   PostingsReader will simply return null for fields that don't exist or that have no terms
        // index.
        if (fields == null)
        {
            return null;
        }

        return fields.Terms(field);
    }

    public override NumericDocValues GetNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.GetDocValuesType() != DocValuesType.NUMERIC)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetNumeric(fi);
    }

    public override BinaryDocValues GetBinaryDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.GetDocValuesType() != DocValuesType.BINARY)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetBinary(fi);
    }

    public override SortedDocValues GetSortedDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.GetDocValuesType() != DocValuesType.SORTED)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetSorted(fi);
    }

    public override SortedNumericDocValues GetSortedNumericDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.GetDocValuesType() != DocValuesType.SORTED_NUMERIC)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetSortedNumeric(fi);
    }

    public override SortedSetDocValues GetSortedSetDocValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        if (fi.GetDocValuesType() != DocValuesType.SORTED_SET)
        {
            // Field was not indexed with doc values
            return null;
        }

        return docValues.GetSortedSet(fi);
    }

    public override NumericDocValues GetNormValues(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null || !fi.HasNorms())
        {
            // Field does not exist or does not index norms
            return null;
        }

        return norms.GetNorms(fi);
    }

    public override DocValuesSkipper GetDocValuesSkipper(string field)
    {
        EnsureOpen();
        FieldInfo fi = GetFieldInfos().FieldInfo(field);
        if (fi == null)
        {
            // Field does not exist
            return null;
        }

        return docValues.GetSkipper(fi);
    }

    public override FieldInfos GetFieldInfos()
    {
        return @in.GetFieldInfos();
    }

    public override Bits GetLiveDocs()
    {
        return @in.GetLiveDocs();
    }

    public override void CheckIntegrity()
    {
        @in.CheckIntegrity();
    }

    public override TermVectors TermVectors()
    {
        EnsureOpen();
        if (vectors == null)
        {
            return Lucene.Index.TermVectors.EMPTY;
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

    public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
    {
        @in.SearchNearestVectors(field, target, knnCollector, acceptDocs);
    }

    public override int NumDocs()
    {
        return @in.NumDocs();
    }

    public override int MaxDoc()
    {
        return @in.MaxDoc();
    }

    public override StoredFields StoredFields()
    {
        EnsureOpen();
        return store;
    }

    public override void DoClose()
    {
        @in.Dispose();
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return @in.GetCoreCacheHelper();
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }

    public override string ToString()
    {
        return "MergeReaderWrapper(" + @in + ")";
    }

    public override LeafMetaData GetMetaData()
    {
        return @in.GetMetaData();
    }
}