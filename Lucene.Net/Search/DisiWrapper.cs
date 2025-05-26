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

namespace Org.Apache.Lucene.Search;
public class DisiWrapper
{
    public readonly DocIdSetIterator iterator;
    public readonly Scorer scorer;
    public readonly long cost;
    // the match cost for two-phase iterators, 0 otherwise
    public readonly float matchCost;
    // the current doc, used for comparison
    public int doc;
    // reference to a next element, see #topList
    public DisiWrapper next;
    // An approximation of the iterator, or the iterator itself if it does not
    // support two-phase iteration
    public readonly DocIdSetIterator approximation;
    // A two-phase view of the iterator, or null if the iterator does not support
    // two-phase iteration
    public readonly TwoPhaseIterator twoPhaseView;
    // For WANDScorer
    internal long scaledMaxScore;
    // for MaxScoreBulkScorer
    internal float maxWindowScore;
    public DisiWrapper(Scorer scorer)
    {
        this.scorer = scorer;
        this.iterator = scorer.GetEnumerator();
        this.cost = iterator.Cost();
        this.doc = -1;
        this.twoPhaseView = scorer.TwoPhaseIterator();
        if (twoPhaseView != null)
        {
            approximation = twoPhaseView.Approximation();
            matchCost = twoPhaseView.MatchCost();
        }
        else
        {
            approximation = iterator;
            matchCost = 0F;
        }
    }
}