namespace Lucene.Analysis.Hunspell;

/// <summary>
/// An object representing homonym dictionary entries. Note that the order of entries here may differ
/// from the order in the *.dic file!
/// </summary>
/// <remarks>See <c>Dictionary{TKey, TValue}.LookupEntries</c></remarks>
public interface IDictEntries : IReadOnlyList<DictEntry>
{
    /// <returns>a positive number of dictionary entries with the same word. Most often it's 1 (unless
    ///     there are homonyms). Entries are indexed from 0 to <c>size() - 1</c> and these indices can
    ///     be passed into other methods of this class.</returns>
    int Size();
    /// <summary>
    /// Same as <c>get(entryIndex).getMorphologicalData()</c>
    /// </summary>
    string GetMorphologicalData(int entryIndex)
    {
        return this[entryIndex].GetMorphologicalData();
    }

    /// <summary>
    /// Same as <c>get(entryIndex).getMorphologicalValues(key)</c>
    /// </summary>
    IList<string> GetMorphologicalValues(int entryIndex, string key)
    {
        return this[entryIndex].GetMorphologicalValues(key);
    }
}
