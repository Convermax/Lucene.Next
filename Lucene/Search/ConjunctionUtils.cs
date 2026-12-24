using static Lucene.Search.ConjunctionDISI;

namespace Lucene.Search;

/// <summary>
/// Helper methods for building conjunction iterators
/// </summary>
public sealed class ConjunctionUtils
{
    /// <summary>
    /// Create a conjunction over the provided <see cref="Scorer"/>s. Note that the returned <see cref="DocIdSetIterator"/> might leverage two-phase iteration in which case it is possible to retrieve
    /// the <see cref="TwoPhaseIterator"/> using <see cref="TwoPhaseIterator.Unwrap"/>.
    /// </summary>
    public static DocIdSetIterator IntersectScorers(ICollection<Scorer> scorers)
    {
        if (scorers.Count < 2)
        {
            throw new ArgumentException("Cannot make a ConjunctionDISI of less than 2 iterators");
        }

        IList<DocIdSetIterator> allIterators = new List<DocIdSetIterator>();
        IList<TwoPhaseIterator> twoPhaseIterators = new List<TwoPhaseIterator>();
        foreach (Scorer scorer in scorers)
        {
            AddScorer(scorer, allIterators, twoPhaseIterators);
        }

        return ConjunctionDISI.CreateConjunction(allIterators, twoPhaseIterators);
    }

    /// <summary>
    /// Create a conjunction over the provided DocIdSetIterators. Note that the returned <see cref="DocIdSetIterator"/> might leverage two-phase iteration in which case it is possible to retrieve
    /// the <see cref="TwoPhaseIterator"/> using <see cref="TwoPhaseIterator.Unwrap"/>.
    /// </summary>
    public static DocIdSetIterator IntersectIterators(IReadOnlyCollection<DocIdSetIterator> iterators)
    {
        if (iterators.Count < 2)
        {
            throw new ArgumentException("Cannot make a ConjunctionDISI of less than 2 iterators");
        }

        IList<DocIdSetIterator> allIterators = new List<DocIdSetIterator>();
        IList<TwoPhaseIterator> twoPhaseIterators = new List<TwoPhaseIterator>();
        foreach (DocIdSetIterator iterator in iterators)
        {
            AddIterator(iterator, allIterators, twoPhaseIterators);
        }

        return ConjunctionDISI.CreateConjunction(allIterators, twoPhaseIterators);
    }

    /// <summary>
    /// Create a conjunction over the provided set of DocIdSetIterators and TwoPhaseIterators, using
    /// two-phase iterator where possible. Note that the returned <see cref="DocIdSetIterator"/> might
    /// leverage two-phase iteration in which case it is possible to retrieve the <see cref="TwoPhaseIterator"/> using <see cref="TwoPhaseIterator.Unwrap"/>.
    /// </summary>
    /// <param name="allIterators">a list of DocIdSetIterators to combine</param>
    /// <param name="twoPhaseIterators">a list of TwoPhaseIterators to combine</param>
    public static DocIdSetIterator CreateConjunction(IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        return ConjunctionDISI.CreateConjunction(allIterators, twoPhaseIterators);
    }

    /// <summary>
    /// Given a two-phase iterator, find any sub-iterators and add them to the provided
    /// DocIdSetIterator and TwoPhaseIterator lists
    /// </summary>
    public static void AddTwoPhaseIterator(TwoPhaseIterator twoPhaseIter, IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        ConjunctionDISI.AddTwoPhaseIterator(twoPhaseIter, allIterators, twoPhaseIterators);
    }

    /// <summary>
    /// Given a DocIdSetIterator, find any sub-iterators or two-phase iterators and add them to the
    /// provided DocIdSetIterator and TwoPhaseIterator lists
    /// </summary>
    public static void AddIterator(DocIdSetIterator disi, IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        ConjunctionDISI.AddIterator(disi, allIterators, twoPhaseIterators);
    }
}
