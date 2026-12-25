using Lucene.Codecs;

namespace Lucene.Index;

internal interface IDocValuesWriter<out T>
{
    internal abstract void Flush(SegmentWriteState state, Sorter.DocMap sortMap, DocValuesConsumer consumer);
    internal abstract T GetDocValues();
}
