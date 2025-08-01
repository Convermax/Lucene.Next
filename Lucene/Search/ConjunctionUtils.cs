using static Lucene.Search.ConjunctionDISI;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public sealed class ConjunctionUtils
{
    /// <summary>
    /// Create a conjunction over the provided {@link Scorer}s. Note that the returned {@link
    /// DocIdSetIterator} might leverage two-phase iteration in which case it is possible to retrieve
    /// the {@link TwoPhaseIterator} using {@link TwoPhaseIterator#unwrap}.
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
    /// Create a conjunction over the provided DocIdSetIterators. Note that the returned {@link
    /// DocIdSetIterator} might leverage two-phase iteration in which case it is possible to retrieve
    /// the {@link TwoPhaseIterator} using {@link TwoPhaseIterator#unwrap}.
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
    /// two-phase iterator where possible. Note that the returned {@link DocIdSetIterator} might
    /// leverage two-phase iteration in which case it is possible to retrieve the {@link
    /// TwoPhaseIterator} using {@link TwoPhaseIterator#unwrap}.
    /// </summary>
    /// <param name = "allIterators">a list of DocIdSetIterators to combine</param>
    /// <param name = "twoPhaseIterators">a list of TwoPhaseIterators to combine</param>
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