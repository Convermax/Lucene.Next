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
    NONE,
    /// <summary>
    /// Only documents are indexed: term frequencies and positions are omitted. Phrase and other
    /// positional queries on the field will throw an exception, and scoring will behave as if any term
    /// in the document appears only once.
    /// </summary>
    DOCS,
    /// <summary>
    /// Only documents and term frequencies are indexed: positions are omitted. This enables normal
    /// scoring, except <see cref="Lucene.Search.PhraseQuery"/> and other positional queries will throw an exception.
    /// </summary>
    DOCS_AND_FREQS,
    /// <summary>
    /// Indexes documents, frequencies and positions. This is a typical default for full-text search:
    /// full scoring is enabled and positional queries are supported.
    /// </summary>
    DOCS_AND_FREQS_AND_POSITIONS,
    /// <summary>
    /// Indexes documents, frequencies, positions and offsets. Character offsets are encoded alongside
    /// the positions.
    /// </summary>
    DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS,
    /// <summary>
    /// Like DOCS_AND_FREQS except the "custom freqs" are treated as scores and do not represent term
    /// counts. Each term can only occur once per document, so its frequency in that sense is always 1.
    /// </summary>
    DOCS_AND_CUSTOM_FREQS
    // --------------------
    // TODO enum body members
    // /**
    //  * Return true if the index format encoding this IndexOptions includes the bits required for the
    //  * other index format. This function provides a partial ordering of the options. The options can't
    //  * be totally ordered because DOCS_AND_FREQS and DOCS_AND_CUSTOM_FREQS, which are encoded using
    //  * the same bits, are treated as distinct options due to their different interpretations.
    //  */
    // public boolean subsumes(IndexOptions other) {
    //     // treat DOCS_AND_CUSTOM_FREQS and DOCS_AND_FREQS for the purpose of subsumes
    //     if (this == DOCS_AND_CUSTOM_FREQS) {
    //         return DOCS_AND_FREQS.subsumes(other);
    //     }
    //     if (other == DOCS_AND_CUSTOM_FREQS) {
    //         return subsumes(DOCS_AND_FREQS);
    //     }
    //     return compareTo(other) >= 0;
    // }
    // --------------------
}

public static class IndexOptionsExtensions
{
    public static bool Subsumes(this IndexOptions options, IndexOptions other)
    {
        // treat DOCS_AND_CUSTOM_FREQS and DOCS_AND_FREQS for the purpose of subsumes
        if (options == IndexOptions.DOCS_AND_CUSTOM_FREQS)
        {
            return IndexOptions.DOCS_AND_FREQS.Subsumes(other);
        }

        if (other == IndexOptions.DOCS_AND_CUSTOM_FREQS)
        {
            return options.Subsumes(IndexOptions.DOCS_AND_FREQS);
        }

        return options >= other;
    }
}
