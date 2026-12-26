using Lucene.Codecs;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <see cref="Lucene.Search.Suggest.Documents.CompletionPostingsFormat"/> for <c>org.apache.lucene.backward_codecs.lucene90.Lucene90PostingsFormat</c>. This format is only used for
/// backward-compatibility of the index format and cannot be used to write data, use <see cref="Completion90PostingsFormat"/> on new indices.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Completion90PostingsFormat : CompletionPostingsFormat
{
    /// <summary>
    /// Creates a <see cref="Completion90PostingsFormat"/>.
    /// </summary>
    public Completion90PostingsFormat() : base("Completion90")
    {
    }

    protected override PostingsFormat DelegatePostingsFormat()
    {
        return PostingsFormat.ForName("Lucene90");
    }
}
