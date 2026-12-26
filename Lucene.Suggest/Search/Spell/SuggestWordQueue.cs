using Lucene.Util;

namespace Lucene.Search.Spell;

/// <summary>
/// Sorts SuggestWord instances
/// </summary>
/// <seealso cref="Lucene.Search.Spell.SuggestWordScoreComparator"/>
/// <seealso cref="Lucene.Search.Spell.SuggestWordFrequencyComparator"/>
public sealed class SuggestWordQueue : PriorityQueue<SuggestWord>
{
    /// <summary>
    /// Default comparator: score then frequency.
    /// </summary>
    /// <seealso cref="SuggestWordScoreComparator"/>
    public static readonly IComparer<SuggestWord> DefaultComparator = new SuggestWordScoreComparator();

    /// <summary>
    /// Use the <see cref="DefaultComparator"/>
    /// </summary>
    /// <param name="size">The size of the queue</param>
    public SuggestWordQueue(int size) : this(size, DefaultComparator)
    {
    }

    /// <summary>
    /// Specify the size of the queue and the comparator to use for sorting.
    /// </summary>
    /// <param name="size">The size</param>
    /// <param name="comparator">The comparator.</param>
    public SuggestWordQueue(int size, IComparer<SuggestWord> comparator) : base(size, (a, b) => comparator.Compare(a, b) < 0)
    {
    }
}
