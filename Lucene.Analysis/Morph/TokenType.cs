namespace Lucene.Analysis.Morph;

public enum TokenType
{
    /// <summary>
    /// Known words from the system dictionary.
    /// </summary>
    KNOWN,
    /// <summary>
    /// Unknown words (heuristically segmented).
    /// </summary>
    UNKNOWN,
    /// <summary>
    /// Known words from the user dictionary.
    /// </summary>
    USER
}
