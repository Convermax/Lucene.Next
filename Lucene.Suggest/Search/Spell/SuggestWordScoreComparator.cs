namespace Lucene.Search.Spell;

/// <summary>
/// Score first, then frequency
/// </summary>
public class SuggestWordScoreComparator : IComparer<SuggestWord>
{
    /// <summary>
    /// Creates a new comparator that will compare by <see cref="SuggestWord.Score"/>, then by <see cref="SuggestWord.Freq"/>, then by <see cref="SuggestWord.String"/>.
    /// </summary>
    public SuggestWordScoreComparator()
    {
    }

    public virtual int Compare(SuggestWord first, SuggestWord second)
    {
        // first criteria: the distance
        if (first.Score > second.Score)
        {
            return 1;
        }

        if (first.Score < second.Score)
        {
            return -1;
        }

        // second criteria (if first criteria is equal): the popularity
        if (first.Freq > second.Freq)
        {
            return 1;
        }

        if (first.Freq < second.Freq)
        {
            return -1;
        }
        // third criteria: term text
        return string.CompareOrdinal(second.String, first.String);
    }
}
