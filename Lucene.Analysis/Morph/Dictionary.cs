namespace Lucene.Analysis.Morph;

/// <summary>
/// High-level dictionary interface for morphological analyzers.
/// </summary>
public interface IDictionary<T>
    where T : IMorphData
{
    /// <summary>
    /// Get left id of specified word
    /// </summary>
    /// <returns>left id</returns>
    int GetLeftId(int morphId)
    {
        return GetMorphAttributes().GetLeftId(morphId);
    }

    /// <summary>
    /// Get right id of specified word
    /// </summary>
    /// <returns>right id</returns>
    int GetRightId(int morphId)
    {
        return GetMorphAttributes().GetRightId(morphId);
    }

    /// <summary>
    /// Get word cost of specified word
    /// </summary>
    /// <returns>word's cost</returns>
    int GetWordCost(int morphId)
    {
        return GetMorphAttributes().GetWordCost(morphId);
    }

    T GetMorphAttributes();
}
