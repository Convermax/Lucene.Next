using Lucene.Search.Suggest;

namespace Lucene.Search.Spell;

/// <summary>
/// A simple interface representing a IDictionary. A IDictionary here is a list of entries, where every
/// entry consists of term, weight and payload.
/// </summary>
public interface IDictionary
{
    /// <summary>
    /// Returns an iterator over all the entries
    /// </summary>
    /// <returns>Iterator</returns>
    IInputIterator GetEntryIterator();
}
