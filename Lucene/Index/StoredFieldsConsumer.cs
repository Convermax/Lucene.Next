using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

internal class StoredFieldsConsumer
{
    internal readonly Codec codec;
    internal readonly Directory directory;
    internal readonly SegmentInfo info;
    internal StoredFieldsWriter writer;
    // this accountable either holds the writer or one that returns null.
    // it's cleaner than checking if the writer is null all over the place
    internal IAccountable accountable = IAccountable.NullAccountable;
    private int lastDoc;
    internal StoredFieldsConsumer(Codec codec, Directory directory, SegmentInfo info)
    {
        this.codec = codec;
        this.directory = directory;
        this.info = info;
        this.lastDoc = -1;
    }

    protected virtual void InitStoredFieldsWriter()
    {
        if (writer == null)
        {
            // TODO can we allocate this in the ctor? we call start document for every doc
            // anyway
            this.writer = codec.StoredFieldsFormat.GetFieldsWriter(directory, info, IOContext.Default);
            accountable = writer;
        }
    }

    internal virtual void StartDocument(int docID)
    {
        if (Asserts.Enabled && !(lastDoc < docID))
            throw new InvalidOperationException("lastDoc<docID");
        InitStoredFieldsWriter();
        while (++lastDoc < docID)
        {
            writer.StartDocument();
            writer.FinishDocument();
        }

        writer.StartDocument();
    }

    internal virtual void WriteField(FieldInfo info, StoredValue value)
    {
        switch (value.GetType())
        {
            case StoredValueType.Integer:
                writer.WriteField(info, value.IntValue);
                break;
            case StoredValueType.Long:
                writer.WriteField(info, value.LongValue);
                break;
            case StoredValueType.Float:
                writer.WriteField(info, value.FloatValue);
                break;
            case StoredValueType.Double:
                writer.WriteField(info, value.DoubleValue);
                break;
            case StoredValueType.Binary:
                writer.WriteField(info, value.BinaryValue);
                break;
            case StoredValueType.DataInput:
                writer.WriteField(info, value.DataInputValue);
                break;
            case StoredValueType.String:
                writer.WriteField(info, value.StringValue);
                break;
            default:
                throw new InvalidOperationException();
        }
    }

    internal virtual void FinishDocument()
    {
        writer.FinishDocument();
    }

    internal virtual void Finish(int maxDoc)
    {
        while (lastDoc < maxDoc - 1)
        {
            StartDocument(lastDoc + 1);
            FinishDocument();
        }
    }

    internal virtual void Flush(SegmentWriteState state, Sorter.DocMap sortMap)
    {
        try
        {
            writer.Finish(state.SegmentInfo.MaxDoc);
        }
        finally
        {
            IOUtils.Dispose(writer);
        }
    }

    internal virtual void Abort()
    {
        IOUtils.CloseWhileHandlingException(writer);
    }
}
