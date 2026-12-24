using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

internal sealed class SimpleTextPostingsFormat : PostingsFormat
{
    public SimpleTextPostingsFormat() : base("SimpleText")
    {
    }

    public override FieldsConsumer FieldsConsumer(SegmentWriteState state)
    {
        return new SimpleTextFieldsWriter(state);
    }

    public override FieldsProducer FieldsProducer(SegmentReadState state)
    {
        return new SimpleTextFieldsReader(state);
    }

    /// <summary>
    /// Extension of freq postings file
    /// </summary>
    internal static readonly string POSTINGS_EXTENSION = "pst";
    internal static string GetPostingsFileName(string segment, string segmentSuffix)
    {
        return IndexFileNames.SegmentFileName(segment, segmentSuffix, POSTINGS_EXTENSION);
    }
}
