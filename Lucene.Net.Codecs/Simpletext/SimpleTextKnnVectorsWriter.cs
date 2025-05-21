using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Codecs.Simpletext;
public class SimpleTextKnnVectorsWriter : BufferingKnnVectorsWriter
{
    internal static readonly BytesRef FIELD_NUMBER = new BytesRef("field-number ");
    internal static readonly BytesRef FIELD_NAME = new BytesRef("field-name ");
    internal static readonly BytesRef VECTOR_DATA_OFFSET = new BytesRef("vector-data-offset ");
    internal static readonly BytesRef VECTOR_DATA_LENGTH = new BytesRef("vector-data-length ");
    internal static readonly BytesRef VECTOR_DIMENSION = new BytesRef("vector-dimension ");
    internal static readonly BytesRef SIZE = new BytesRef("size ");
    private readonly Org.Apache.Lucene.Store.IndexOutput meta, vectorData;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal SimpleTextKnnVectorsWriter(SegmentWriteState state)
    {
        bool success = false;
        // exception handling to pass TestSimpleTextKnnVectorsFormat#testRandomExceptions
        try
        {
            string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SimpleTextKnnVectorsFormat.META_EXTENSION);
            meta = state.directory.CreateOutput(metaFileName, state.context);
            string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SimpleTextKnnVectorsFormat.VECTOR_EXTENSION);
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context);
            success = true;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    public override void WriteField(FieldInfo fieldInfo, FloatVectorValues floatVectorValues, int maxDoc)
    {
        long vectorDataOffset = vectorData.GetFilePointer();
        IList<int> docIds = new List();
        KnnVectorValues.DocIndexIterator iter = floatVectorValues.GetEnumerator();
        for (int docId = iter.NextDoc(); docId != NO_MORE_DOCS; docId = iter.NextDoc())
        {
            WriteFloatVectorValue(floatVectorValues, iter.Index());
            docIds.Add(docId);
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, vectorDataOffset, vectorDataLength, docIds);
    }

    private void WriteFloatVectorValue(FloatVectorValues vectors, int ord)
    {
        // write vector value
        float[] value = vectors.VectorValue(ord);
        if (!(value.Length == vectors.Dimension()))
            Debug.Fail("value.length==vectors.Dimension()");
        Write(vectorData, DummyArrays.ToString(value));
        Newline(vectorData);
    }

    public override void WriteField(FieldInfo fieldInfo, ByteVectorValues byteVectorValues, int maxDoc)
    {
        long vectorDataOffset = vectorData.GetFilePointer();
        IList<int> docIds = new List();
        KnnVectorValues.DocIndexIterator it = byteVectorValues.GetEnumerator();
        for (int docV = it.NextDoc(); docV != NO_MORE_DOCS; docV = it.NextDoc())
        {
            WriteByteVectorValue(byteVectorValues, it.Index());
            docIds.Add(docV);
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, vectorDataOffset, vectorDataLength, docIds);
    }

    private void WriteByteVectorValue(ByteVectorValues vectors, int ord)
    {
        // write vector value
        byte[] value = vectors.VectorValue(ord);
        if (!(value.Length == vectors.Dimension()))
            Debug.Fail("value.length==vectors.Dimension()");
        Write(vectorData, DummyArrays.ToString(value));
        Newline(vectorData);
    }

    private void WriteMeta(FieldInfo field, long vectorDataOffset, long vectorDataLength, IList<int> docIds)
    {
        WriteField(meta, FIELD_NUMBER, field.number);
        WriteField(meta, FIELD_NAME, field.name);
        WriteField(meta, VECTOR_DATA_OFFSET, vectorDataOffset);
        WriteField(meta, VECTOR_DATA_LENGTH, vectorDataLength);
        WriteField(meta, VECTOR_DIMENSION, field.GetVectorDimension());
        WriteField(meta, SIZE, docIds.Count);
        foreach (int docId in docIds)
        {
            WriteInt(meta, docId);
            Newline(meta);
        }
    }

    public override void Finish()
    {
        WriteField(meta, FIELD_NUMBER, -1);
        SimpleTextUtil.WriteChecksum(meta, scratch);
        SimpleTextUtil.WriteChecksum(vectorData, scratch);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(vectorData, meta);
    }

    private void WriteField(Org.Apache.Lucene.Store.IndexOutput @out, BytesRef fieldName, int value)
    {
        Write(@out, fieldName);
        WriteInt(@out, value);
        Newline(@out);
    }

    private void WriteField(Org.Apache.Lucene.Store.IndexOutput @out, BytesRef fieldName, long value)
    {
        Write(@out, fieldName);
        WriteLong(@out, value);
        Newline(@out);
    }

    private void WriteField(Org.Apache.Lucene.Store.IndexOutput @out, BytesRef fieldName, string value)
    {
        Write(@out, fieldName);
        Write(@out, value);
        Newline(@out);
    }

    private void Write(Org.Apache.Lucene.Store.IndexOutput @out, string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void WriteInt(Org.Apache.Lucene.Store.IndexOutput @out, int x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x), scratch);
    }

    private void WriteLong(Org.Apache.Lucene.Store.IndexOutput @out, long x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x), scratch);
    }

    private void Write(Org.Apache.Lucene.Store.IndexOutput @out, BytesRef b)
    {
        SimpleTextUtil.Write(@out, b);
    }

    private void Newline(Org.Apache.Lucene.Store.IndexOutput @out)
    {
        SimpleTextUtil.WriteNewline(@out);
    }
}