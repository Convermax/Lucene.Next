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
internal sealed class MultiLeafFieldComparator : LeafFieldComparator
{
    private readonly LeafFieldComparator[] comparators;
    private readonly int[] reverseMul;
    // we extract the first comparator to avoid array access in the common case
    // that the first comparator compares worse than the bottom entry in the queue
    private readonly LeafFieldComparator firstComparator;
    private readonly int firstReverseMul;
    internal MultiLeafFieldComparator(LeafFieldComparator[] comparators, int[] reverseMul)
    {
        if (comparators.Length != reverseMul.Length)
        {
            throw new ArgumentException("Must have the same number of comparators and reverseMul, got " + comparators.Length + " and " + reverseMul.Length);
        }

        this.comparators = comparators;
        this.reverseMul = reverseMul;
        this.firstComparator = comparators[0];
        this.firstReverseMul = reverseMul[0];
    }

    public void SetBottom(int slot)
    {
        foreach (LeafFieldComparator comparator in comparators)
        {
            comparator.SetBottom(slot);
        }
    }

    public int CompareBottom(int doc)
    {
        int cmp = firstReverseMul * firstComparator.CompareBottom(doc);
        if (cmp != 0)
        {
            return cmp;
        }

        for (int i = 1; i < comparators.Length; ++i)
        {
            cmp = reverseMul[i] * comparators[i].CompareBottom(doc);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return 0;
    }

    public int CompareTop(int doc)
    {
        int cmp = firstReverseMul * firstComparator.CompareTop(doc);
        if (cmp != 0)
        {
            return cmp;
        }

        for (int i = 1; i < comparators.Length; ++i)
        {
            cmp = reverseMul[i] * comparators[i].CompareTop(doc);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return 0;
    }

    public void Copy(int slot, int doc)
    {
        foreach (LeafFieldComparator comparator in comparators)
        {
            comparator.Copy(slot, doc);
        }
    }

    public void SetScorer(Scorable scorer)
    {
        foreach (LeafFieldComparator comparator in comparators)
        {
            comparator.SetScorer(scorer);
        }
    }

    public void SetHitsThresholdReached()
    {
        // this is needed for skipping functionality that is only relevant for the 1st comparator
        firstComparator.SetHitsThresholdReached();
    }

    public DocIdSetIterator CompetitiveIterator()
    {
        // this is needed for skipping functionality that is only relevant for the 1st comparator
        return firstComparator.CompetitiveIterator();
    }
}