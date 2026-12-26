using Lucene.Codecs;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <see cref="CompletionPostingsFormat"/> for <c>org.apache.lucene.backward_codecs.lucene103.Lucene103PostingsFormat</c>. This format is only used
/// for backward-compatibility of the index format and cannot be used to write data, use <see cref="Completion104PostingsFormat"/> on new indices.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Completion101PostingsFormat : CompletionPostingsFormat
{
    /// <summary>
    /// Creates a <see cref="Completion101PostingsFormat"/>.
    /// </summary>
    public Completion101PostingsFormat() : base("Completion101")
    {
    }

    protected override PostingsFormat DelegatePostingsFormat()
    {
        return PostingsFormat.ForName("Lucene103");
    }
}
