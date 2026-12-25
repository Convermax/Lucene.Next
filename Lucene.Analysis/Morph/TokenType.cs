namespace Lucene.Analysis.Morph;

/// <summary>
/// Token type reflecting the original source of this token
/// </summary>
public enum TokenType
{
    /// <summary>
    /// Known words from the system dictionary.
    /// </summary>
    Known,
    /// <summary>
    /// Unknown words (heuristically segmented).
    /// </summary>
    Unknown,
    /// <summary>
    /// Known words from the user dictionary.
    /// </summary>
    User
}
