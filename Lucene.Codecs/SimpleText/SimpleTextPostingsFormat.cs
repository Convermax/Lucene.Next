using Lucene.Index;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// For debugging, curiosity, transparency only!! Do not use this codec in production.
/// </para>
/// <para>
/// This codec stores all postings data in a single human-readable text file (_N.pst). You can
/// view this in any text editor, and even edit it to alter your index.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class SimpleTextPostingsFormat : PostingsFormat
{
    public SimpleTextPostingsFormat() : base("SimpleText")
    {
    }

    public override FieldsConsumer GetFieldsConsumer(SegmentWriteState state)
    {
        return new SimpleTextFieldsWriter(state);
    }

    public override FieldsProducer GetFieldsProducer(SegmentReadState state)
    {
        return new SimpleTextFieldsReader(state);
    }

    /// <summary>
    /// Extension of freq postings file
    /// </summary>
    internal static readonly string PostingsExtension = "pst";
    internal static string GetPostingsFileName(string segment, string segmentSuffix)
    {
        return IndexFileNames.SegmentFileName(segment, segmentSuffix, PostingsExtension);
    }
}
