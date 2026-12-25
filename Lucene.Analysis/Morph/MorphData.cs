namespace Lucene.Analysis.Morph;

/// <summary>
/// High-level interface that represents morphological information in a dictionary
/// </summary>
public interface IMorphData
{
    /// <summary>
    /// Get left id of specified word
    /// </summary>
    /// <returns>left id</returns>
    int GetLeftId(int morphId);
    /// <summary>
    /// Get right id of specified word
    /// </summary>
    /// <returns>right id</returns>
    int GetRightId(int morphId);
    /// <summary>
    /// Get word cost of specified word
    /// </summary>
    /// <returns>word's cost</returns>
    int GetWordCost(int morphId);
}
