using System.Collections.Generic;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// Generates suggestions by traversing dictionary entries.
/// </summary>
/// <param name="hunspell">spell checker configured for suggestion generation</param>
/// <param name="suggestibleEntryCache">optional cache from <see cref="Suggester.WithSuggestibleEntryCache"/> or <c>null</c></param>
/// <param name="lowerCase">the lower-case misspelled word</param>
/// <param name="wordCase">case of the misspelled word before lower-casing</param>
/// <param name="suggestions">suggestions already found by earlier phases</param>
/// <returns>raw suggestions to add</returns>
public delegate IList<string> DictionarySuggester(
    Hunspell hunspell,
    SuggestibleEntryCache suggestibleEntryCache,
    string lowerCase,
    WordCase wordCase,
    HashSet<Suggestion> suggestions);
