namespace Lucene.Index;

/// <summary>
/// Controls how much information is stored in the postings lists.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public enum IndexOptions
{
    // NOTE: order is important here; enum ordinals can be used to compare options.
    /// <summary>
    /// Not indexed
    /// </summary>
    None,
    /// <summary>
    /// Only documents are indexed: term frequencies and positions are omitted. Phrase and other
    /// positional queries on the field will throw an exception, and scoring will behave as if any term
    /// in the document appears only once.
    /// </summary>
    Docs,
    /// <summary>
    /// Only documents and term frequencies are indexed: positions are omitted. This enables normal
    /// scoring, except <see cref="Lucene.Search.PhraseQuery"/> and other positional queries will throw an exception.
    /// </summary>
    DocsAndFreqs,
    /// <summary>
    /// Indexes documents, frequencies and positions. This is a typical default for full-text search:
    /// full scoring is enabled and positional queries are supported.
    /// </summary>
    DocsAndFreqsAndPositions,
    /// <summary>
    /// Indexes documents, frequencies, positions and offsets. Character offsets are encoded alongside
    /// the positions.
    /// </summary>
    DocsAndFreqsAndPositionsAndOffsets,
    /// <summary>
    /// Like DocsAndFreqs except the "custom freqs" are treated as scores and do not represent term
    /// counts. Each term can only occur once per document, so its frequency in that sense is always 1.
    /// </summary>
    DocsAndCustomFreqs
}

public static class IndexOptionsExtensions
{
    public static bool Subsumes(this IndexOptions options, IndexOptions other)
    {
        // treat DocsAndCustomFreqs and DocsAndFreqs for the purpose of subsumes
        if (options == IndexOptions.DocsAndCustomFreqs)
        {
            return IndexOptions.DocsAndFreqs.Subsumes(other);
        }

        if (other == IndexOptions.DocsAndCustomFreqs)
        {
            return options.Subsumes(IndexOptions.DocsAndFreqs);
        }

        return options >= other;
    }
}
