using Lucene.Codecs;

namespace Lucene.Index;

internal interface DocValuesWriter<out T>
{
    internal abstract void Flush(SegmentWriteState state, Sorter.DocMap sortMap, DocValuesConsumer consumer);
    internal abstract T GetDocValues();
}
