using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
public class SimpleTextKnnVectorsWriter : BufferingKnnVectorsWriter
{
    internal static readonly BytesRef FIELD_NUMBER = new BytesRef("field-number ");
    internal static readonly BytesRef FIELD_NAME = new BytesRef("field-name ");
    internal static readonly BytesRef VECTOR_DATA_OFFSET = new BytesRef("vector-data-offset ");
    internal static readonly BytesRef VECTOR_DATA_LENGTH = new BytesRef("vector-data-length ");
    internal static readonly BytesRef VECTOR_DIMENSION = new BytesRef("vector-dimension ");
    internal static readonly BytesRef SIZE = new BytesRef("size ");
    private readonly Lucene.Store.IndexOutput meta, vectorData;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal SimpleTextKnnVectorsWriter(SegmentWriteState state)
    {
        // exception handling to pass TestSimpleTextKnnVectorsFormat#testRandomExceptions
        try
        {
            string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SimpleTextKnnVectorsFormat.META_EXTENSION);
            meta = state.directory.CreateOutput(metaFileName, state.context);
            string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SimpleTextKnnVectorsFormat.VECTOR_EXTENSION);
            vectorData = state.directory.CreateOutput(vectorDataFileName, state.context);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, this);
            throw;
        }
    }

    protected override void WriteField(FieldInfo fieldInfo, FloatVectorValues floatVectorValues, int maxDoc)
    {
        long vectorDataOffset = vectorData.GetFilePointer();
        IList<int> docIds = new List<int>();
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
        if (Asserts.Enabled && !(value.Length == vectors.Dimension()))
            throw new InvalidOperationException("value.Length==vectors.Dimension()");
        Write(vectorData, DummyArrays.ToString(value));
        Newline(vectorData);
    }

    protected override void WriteField(FieldInfo fieldInfo, Float16VectorValues float16VectorValues, int maxDoc)
    {
        long vectorDataOffset = vectorData.GetFilePointer();
        IList<int> docIds = new List<int>();
        KnnVectorValues.DocIndexIterator iter = float16VectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NO_MORE_DOCS; docV = iter.NextDoc())
        {
            WriteFloat16VectorValue(float16VectorValues, iter.Index());
            docIds.Add(docV);
        }

        long vectorDataLength = vectorData.GetFilePointer() - vectorDataOffset;
        WriteMeta(fieldInfo, vectorDataOffset, vectorDataLength, docIds);
    }

    private void WriteFloat16VectorValue(Float16VectorValues vectors, int ord)
    {
        // write vector value
        short[] value = vectors.VectorValue(ord);
        if (Asserts.Enabled && !(value.Length == vectors.Dimension()))
            throw new InvalidOperationException("value.length==vectors.Dimension()");
        Write(vectorData, DummyArrays.ToString(value));
        Newline(vectorData);
    }

    protected override void WriteField(FieldInfo fieldInfo, ByteVectorValues byteVectorValues, int maxDoc)
    {
        long vectorDataOffset = vectorData.GetFilePointer();
        IList<int> docIds = new List<int>();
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
        if (Asserts.Enabled && !(value.Length == vectors.Dimension()))
            throw new InvalidOperationException("value.length==vectors.Dimension()");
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

    private void WriteField(Lucene.Store.IndexOutput @out, BytesRef fieldName, int value)
    {
        Write(@out, fieldName);
        WriteInt(@out, value);
        Newline(@out);
    }

    private void WriteField(Lucene.Store.IndexOutput @out, BytesRef fieldName, long value)
    {
        Write(@out, fieldName);
        WriteLong(@out, value);
        Newline(@out);
    }

    private void WriteField(Lucene.Store.IndexOutput @out, BytesRef fieldName, string value)
    {
        Write(@out, fieldName);
        Write(@out, value);
        Newline(@out);
    }

    private void Write(Lucene.Store.IndexOutput @out, string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void WriteInt(Lucene.Store.IndexOutput @out, int x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x, CultureInfo.InvariantCulture), scratch);
    }

    private void WriteLong(Lucene.Store.IndexOutput @out, long x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x, CultureInfo.InvariantCulture), scratch);
    }

    private void Write(Lucene.Store.IndexOutput @out, BytesRef b)
    {
        SimpleTextUtil.Write(@out, b);
    }

    private void Newline(Lucene.Store.IndexOutput @out)
    {
        SimpleTextUtil.WriteNewline(@out);
    }
}