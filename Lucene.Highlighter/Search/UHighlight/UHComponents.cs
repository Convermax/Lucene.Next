using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// A parameter object to hold the components a <see cref="FieldOffsetStrategy"/> needs.
/// </summary>
/// <param name="Terms">Query: all terms we extracted (some may be position sensitive)</param>
/// <param name="PhraseHelper">Query: position-sensitive information</param>
/// <param name="Automata">Query: wildcards (i.e. multi-term query), not position sensitive</param>
/// <param name="HasUnrecognizedQueryPart">Query: if part of the query (other than the extracted terms /
///     automata) is a leaf we don't know</param>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public record UHComponents(string Field, Predicate<string> FieldMatcher, Query Query, BytesRef[] Terms, PhraseHelper PhraseHelper, ILabelledCharArrayMatcher[] Automata, bool HasUnrecognizedQueryPart, HashSet<UnifiedHighlighter.HighlightFlag> HighlightFlags)
{
}
