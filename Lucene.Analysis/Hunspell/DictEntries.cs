namespace Lucene.Analysis.Hunspell;

/// <summary>
/// An object representing homonym dictionary entries. Note that the order of entries here may differ
/// from the order in the *.dic file!
/// </summary>
/// <remarks>See <c>Dictionary{TKey, TValue}.LookupEntries</c></remarks>
public interface IDictEntries : IReadOnlyList<DictEntry>
{
    /// <summary>
    /// Same as <c>get(entryIndex).MorphologicalData</c>
    /// </summary>
    string GetMorphologicalData(int entryIndex)
    {
        return this[entryIndex].MorphologicalData;
    }

    /// <summary>
    /// Same as <c>get(entryIndex).getMorphologicalValues(key)</c>
    /// </summary>
    IList<string> GetMorphologicalValues(int entryIndex, string key)
    {
        return this[entryIndex].GetMorphologicalValues(key);
    }
}
