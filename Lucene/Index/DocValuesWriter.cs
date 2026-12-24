using Lucene.Codecs;

namespace Lucene.Index;

internal interface DocValuesWriter<out T>
{
    internal abstract void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, DocValuesConsumer consumer);
    internal abstract T GetDocValues();
}
