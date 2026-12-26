using Lucene.Codecs;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <see cref="Lucene.Search.Suggest.Documents.CompletionPostingsFormat"/> for <c>org.apache.lucene.backward_codecs.lucene84.Lucene84PostingsFormat</c>. This format is only used for
/// backward-compatibility of the index format and cannot be used to write data, use <see cref="Completion99PostingsFormat"/> on new indices.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Completion84PostingsFormat : CompletionPostingsFormat
{
    /// <summary>
    /// Creates a <see cref="Completion84PostingsFormat"/>.
    /// </summary>
    public Completion84PostingsFormat() : base("Completion84")
    {
    }

    protected override PostingsFormat DelegatePostingsFormat()
    {
        return PostingsFormat.ForName("Lucene84");
    }
}
