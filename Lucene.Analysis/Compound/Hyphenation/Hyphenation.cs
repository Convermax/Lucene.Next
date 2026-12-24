namespace Lucene.Analysis.Compound.Hyphenation;

public class Hyphenation
{
    private int[] hyphenPoints;
    /// <summary>
    /// rawWord as made of alternating strings and {@link Hyphen Hyphen} instances
    /// </summary>
    internal Hyphenation(int[] points)
    {
        hyphenPoints = points;
    }

    /// <summary>
    /// </summary>
    /// <returns>the number of hyphenation points in the word</returns>
    public virtual int Length()
    {
        return hyphenPoints.Length;
    }

    /// <summary>
    /// </summary>
    /// <returns>the hyphenation points</returns>
    public virtual int[] GetHyphenationPoints()
    {
        return hyphenPoints;
    }
}
