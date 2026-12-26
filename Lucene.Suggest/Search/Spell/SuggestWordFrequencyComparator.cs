namespace Lucene.Search.Spell;

/// <summary>
/// Frequency first, then score.
/// </summary>
public class SuggestWordFrequencyComparator : IComparer<SuggestWord>
{
    /// <summary>
    /// Creates a new comparator that will compare by <see cref="SuggestWord.Freq"/>, then by <see cref="SuggestWord.Score"/>, then by <see cref="SuggestWord.String"/>.
    /// </summary>
    public SuggestWordFrequencyComparator()
    {
    }

    public virtual int Compare(SuggestWord first, SuggestWord second)
    {
        // first criteria: the frequency
        if (first.Freq > second.Freq)
        {
            return 1;
        }

        if (first.Freq < second.Freq)
        {
            return -1;
        }

        // second criteria (if first criteria is equal): the score
        if (first.Score > second.Score)
        {
            return 1;
        }

        if (first.Score < second.Score)
        {
            return -1;
        }
        // third criteria: term text
        return string.CompareOrdinal(second.String, first.String);
    }
}
