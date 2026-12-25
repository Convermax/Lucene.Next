using Lucene.Store;
using System.Globalization;
using Lucene.Index;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// Writes vector-valued fields in a plain text format
/// </summary>
public class SimpleTextKnnVectorsWriter : BufferingKnnVectorsWriter
{
    internal static readonly BytesRef FieldNumber = new BytesRef("field-number ");
    internal static readonly BytesRef FieldName = new BytesRef("field-name ");
    internal static readonly BytesRef VectorDataOffset = new BytesRef("vector-data-offset ");
    internal static readonly BytesRef VectorDataLength = new BytesRef("vector-data-length ");
    internal static readonly BytesRef VectorDimension = new BytesRef("vector-dimension ");
    internal static readonly BytesRef Size = new BytesRef("size ");
    private readonly IndexOutput meta, vectorData;
    private readonly BytesRefBuilder scratch = new BytesRefBuilder();
    internal SimpleTextKnnVectorsWriter(SegmentWriteState state)
    {
        // exception handling to pass TestSimpleTextKnnVectorsFormat#testRandomExceptions
        try
        {
            string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SimpleTextKnnVectorsFormat.MetaExtension);
            meta = state.directory.CreateOutput(metaFileName, state.context);
            string vectorDataFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, SimpleTextKnnVectorsFormat.VectorExtension);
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
        for (int docId = iter.NextDoc(); docId != NoMoreDocs; docId = iter.NextDoc())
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
        Write(vectorData, Arrays.ToString(value));
        Newline(vectorData);
    }

    protected override void WriteField(FieldInfo fieldInfo, Float16VectorValues float16VectorValues, int maxDoc)
    {
        long vectorDataOffset = vectorData.GetFilePointer();
        IList<int> docIds = new List<int>();
        KnnVectorValues.DocIndexIterator iter = float16VectorValues.GetEnumerator();
        for (int docV = iter.NextDoc(); docV != NoMoreDocs; docV = iter.NextDoc())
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
        Write(vectorData, Arrays.ToString(value));
        Newline(vectorData);
    }

    protected override void WriteField(FieldInfo fieldInfo, ByteVectorValues byteVectorValues, int maxDoc)
    {
        long vectorDataOffset = vectorData.GetFilePointer();
        IList<int> docIds = new List<int>();
        KnnVectorValues.DocIndexIterator it = byteVectorValues.GetEnumerator();
        for (int docV = it.NextDoc(); docV != NoMoreDocs; docV = it.NextDoc())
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
        Write(vectorData, Arrays.ToString(value));
        Newline(vectorData);
    }

    private void WriteMeta(FieldInfo field, long vectorDataOffset, long vectorDataLength, IList<int> docIds)
    {
        WriteField(meta, FieldNumber, field.number);
        WriteField(meta, FieldName, field.name);
        WriteField(meta, VectorDataOffset, vectorDataOffset);
        WriteField(meta, VectorDataLength, vectorDataLength);
        WriteField(meta, VectorDimension, field.GetVectorDimension());
        WriteField(meta, Size, docIds.Count);
        foreach (int docId in docIds)
        {
            WriteInt(meta, docId);
            Newline(meta);
        }
    }

    public override void Finish()
    {
        WriteField(meta, FieldNumber, -1);
        SimpleTextUtil.WriteChecksum(meta, scratch);
        SimpleTextUtil.WriteChecksum(vectorData, scratch);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(vectorData, meta);
    }

    private void WriteField(IndexOutput @out, BytesRef fieldName, int value)
    {
        Write(@out, fieldName);
        WriteInt(@out, value);
        Newline(@out);
    }

    private void WriteField(IndexOutput @out, BytesRef fieldName, long value)
    {
        Write(@out, fieldName);
        WriteLong(@out, value);
        Newline(@out);
    }

    private void WriteField(IndexOutput @out, BytesRef fieldName, string value)
    {
        Write(@out, fieldName);
        Write(@out, value);
        Newline(@out);
    }

    private void Write(IndexOutput @out, string s)
    {
        SimpleTextUtil.Write(@out, s, scratch);
    }

    private void WriteInt(IndexOutput @out, int x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x, CultureInfo.InvariantCulture), scratch);
    }

    private void WriteLong(IndexOutput @out, long x)
    {
        SimpleTextUtil.Write(@out, Convert.ToString(x, CultureInfo.InvariantCulture), scratch);
    }

    private void Write(IndexOutput @out, BytesRef b)
    {
        SimpleTextUtil.Write(@out, b);
    }

    private void Newline(IndexOutput @out)
    {
        SimpleTextUtil.WriteNewline(@out);
    }
}
