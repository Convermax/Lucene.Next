using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

internal class SimpleTextDocValuesFormat : DocValuesFormat
{
    public SimpleTextDocValuesFormat() : base("SimpleText")
    {
    }

    public override DocValuesConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new SimpleTextDocValuesWriter(state, "dat");
    }

    public override DocValuesProducer FieldsProducer(SegmentReadState state)
    {
        return new SimpleTextDocValuesReader(state, "dat");
    }
}
