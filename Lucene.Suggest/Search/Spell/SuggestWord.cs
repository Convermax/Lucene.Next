namespace Lucene.Search.Spell;

/// <summary>
/// <para>
/// SuggestWord, used in suggestSimilar method in SpellChecker class.
/// </para>
/// <para>
/// Default sort is first by score, then by frequency.
/// </para>
/// </summary>
public sealed class SuggestWord
{
    /// <summary>
    /// Creates a new empty suggestion with null text.
    /// </summary>
    public SuggestWord()
    {
    }

    /// <summary>
    /// the score of the word
    /// </summary>
    public float Score;

    /// <summary>
    /// The freq of the word
    /// </summary>
    public int Freq;

    /// <summary>
    /// the suggested word
    /// </summary>
    public string String;

    public override string ToString()
    {
        return "SuggestWord(string=" + String + ", score=" + JavaText.Format(Score) + ", freq=" + Freq + ")";
    }
}
