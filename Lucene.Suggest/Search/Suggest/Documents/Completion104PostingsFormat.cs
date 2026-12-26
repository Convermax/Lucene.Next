using Lucene.Codecs;
using Lucene.Codecs.Lucene104;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <see cref="CompletionPostingsFormat"/> for <see cref="Lucene104PostingsFormat"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Completion104PostingsFormat : CompletionPostingsFormat
{
    /// <summary>
    /// Creates a <see cref="Completion104PostingsFormat"/>.
    /// </summary>
    public Completion104PostingsFormat() : base("Completion104")
    {
    }

    protected override PostingsFormat DelegatePostingsFormat()
    {
        return PostingsFormat.ForName("Lucene104");
    }
}
