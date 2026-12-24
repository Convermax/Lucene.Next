namespace Lucene.Analysis.Hunspell;

public interface DictEntries : IReadOnlyList<DictEntry>
{
    /// <summary>
    /// </summary>
    /// <returns>a positive number of dictionary entries with the same word. Most often it's 1 (unless
    ///     there are homonyms). Entries are indexed from 0 to {@code size() - 1} and these indices can
    ///     be passed into other methods of this class.</returns>
    int Size();
    /// <summary>
    /// Same as {@code get(entryIndex).getMorphologicalData()}
    /// </summary>
    string GetMorphologicalData(int entryIndex)
    {
        return this[entryIndex].GetMorphologicalData();
    }

    /// <summary>
    /// Same as {@code get(entryIndex).getMorphologicalValues(key)}
    /// </summary>
    IList<string> GetMorphologicalValues(int entryIndex, string key)
    {
        return this[entryIndex].GetMorphologicalValues(key);
    }
}
