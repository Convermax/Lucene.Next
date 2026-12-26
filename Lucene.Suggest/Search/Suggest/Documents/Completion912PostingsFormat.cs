using Lucene.Codecs;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <see cref="Lucene.Search.Suggest.Documents.CompletionPostingsFormat"/> for <c>org.apache.lucene.backward_codecs.lucene912.Lucene912PostingsFormat</c>. This format is only used
/// for backward-compatibility of the index format and cannot be used to write data, use <see cref="Completion101PostingsFormat"/> on new indices.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Completion912PostingsFormat : CompletionPostingsFormat
{
    /// <summary>
    /// Creates a <see cref="Completion912PostingsFormat"/>.
    /// </summary>
    public Completion912PostingsFormat() : base("Completion912")
    {
    }

    protected override PostingsFormat DelegatePostingsFormat()
    {
        return PostingsFormat.ForName("Lucene912");
    }
}
