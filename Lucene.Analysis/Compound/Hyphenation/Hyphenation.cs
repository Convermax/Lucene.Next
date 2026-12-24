namespace Lucene.Analysis.Compound.Hyphenation;

/// <summary>
/// <para>
/// This class represents a hyphenated word.
/// </para>
/// <para>
/// This class has been taken from the Apache FOP project (http://xmlgraphics.apache.org/fop/).
/// They have been slightly modified.
/// </para>
/// </summary>
public class Hyphenation
{
    private int[] hyphenPoints;
    /// <summary>
    /// rawWord as made of alternating strings and <see cref="Hyphen">Hyphen</see> instances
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
