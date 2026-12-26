namespace Lucene.Search.UHighlight;

/// <summary>
/// Creates a formatted snippet from the top passages.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class PassageFormatter
{
    /// <summary>
    /// Formats the top <c>passages</c> from <c>content</c> into a human-readable text
    /// snippet.
    /// </summary>
    /// <param name="passages">top-N passages for the field. Note these are sorted in the order that they
    ///     appear in the document for convenience.</param>
    /// <param name="content">content for the field.</param>
    /// <returns>formatted highlight. Note that for the non-expert APIs in <see cref="UnifiedHighlighter"/>
    ///     that return String, the toString method on the Object returned by this method is used to
    ///     compute the string.</returns>
    public abstract object Format(Passage[] passages, string content);
}
