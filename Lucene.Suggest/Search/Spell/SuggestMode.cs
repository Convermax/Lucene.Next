namespace Lucene.Search.Spell;

/// <summary>
/// Set of strategies for suggesting related terms
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public enum SuggestMode
{
    /// <summary>
    /// Generate suggestions only for terms not in the index (default)
    /// </summary>
    SuggestWhenNotInIndex, /** Return only suggested words that are as frequent or more frequent than the searched word */ SuggestMorePopular, /**
   * Always attempt to offer suggestions (however, other parameters may limit suggestions. For
   * example, see {@link DirectSpellChecker#setMaxQueryFrequency(float)} ).
   */
    SuggestAlways
}
