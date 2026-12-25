using Lucene.Codecs;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Streams vector values for indexing to the given codec's vectors writer. The codec's vectors
/// writer is responsible for buffering and processing vectors.
/// </summary>
internal class VectorValuesConsumer
{
    private readonly Codec codec;
    private readonly Directory directory;
    private readonly SegmentInfo segmentInfo;
    private readonly InfoStream infoStream;
    private IAccountable accountable = IAccountable.NULL_ACCOUNTABLE;
    private KnnVectorsWriter writer;
    internal VectorValuesConsumer(Codec codec, Directory directory, SegmentInfo segmentInfo, InfoStream infoStream)
    {
        this.codec = codec;
        this.directory = directory;
        this.segmentInfo = segmentInfo;
        this.infoStream = infoStream;
    }

    private void InitKnnVectorsWriter(string fieldName)
    {
        if (writer == null)
        {
            KnnVectorsFormat fmt = codec.KnnVectorsFormat();
            if (fmt == null)
            {
                throw new InvalidOperationException("field=\"" + fieldName + "\" was indexed as vectors but codec does not support vectors");
            }

            SegmentWriteState initialWriteState = new SegmentWriteState(infoStream, directory, segmentInfo, null, null, IOContext.DEFAULT);
            writer = fmt.FieldsWriter(initialWriteState);
            accountable = writer;
        }
    }

    public virtual IKnnFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        InitKnnVectorsWriter(fieldInfo.name);
        return writer.AddField(fieldInfo);
    }

    internal virtual void Flush(SegmentWriteState state, Sorter.DocMap sortMap)
    {
        if (writer == null)
            return;
        try
        {
            writer.Flush(state.segmentInfo.MaxDoc(), sortMap);
            writer.Finish();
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

    public virtual IAccountable GetAccountable()
    {
        return accountable;
    }
}
