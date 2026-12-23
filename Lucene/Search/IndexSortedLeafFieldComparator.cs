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
/// <summary>
/// A {@link LeafFieldComparator} for segments whose index sort starts with the search sort, so docs
/// are visited in sort order. Once the hits threshold is reached and a doc is not competitive
/// against the bottom of the queue, no later doc can be either, and collection of the segment is
/// terminated.
/// </summary>
internal sealed class IndexSortedLeafFieldComparator : LeafFieldComparator
{
    private readonly LeafFieldComparator @delegate;
    private readonly int reverseMul;
    // When paging, docs before the top value never fill the queue, so only the delegate can skip
    // them. Otherwise collection terminates anyway and the delegate's skipping, e.g. building
    // iterators from points, is redundant work: it measurably slows down index-sorted searches.
    private readonly bool paging;
    private bool hitsThresholdReached;
    // Set once a doc is not competitive. Not needed for correctness, since the delegate would say the
    // same for every later doc, but until the hits threshold is reached those docs are still visited,
    // and this saves a doc values read and comparison for each of them.
    private bool exhausted;

    /// <param name = "delegate">the comparator for this segment</param>
    /// <param name = "reverseMul">the multiplier that the collector applies to {@code delegate}'s comparisons</param>
    /// <param name = "paging">whether a top value is set, in which case {@link #setHitsThresholdReached()} and
    /// the delegate's competitive iterator are passed through</param>
    internal IndexSortedLeafFieldComparator(LeafFieldComparator @delegate, int reverseMul, bool paging)
    {
        this.@delegate = @delegate;
        this.reverseMul = reverseMul;
        this.paging = paging;
    }

    public void SetBottom(int slot)
    {
        @delegate.SetBottom(slot);
    }

    public int CompareBottom(int doc)
    {
        int cmp = exhausted ? 0 : @delegate.CompareBottom(doc);
        if (reverseMul * cmp <= 0)
        {
            // docs are visited in sort order, so nothing after this can be competitive
            exhausted = true;
            if (hitsThresholdReached)
            {
                throw new CollectionTerminatedException();
            }
        }

        return cmp;
    }

    public int CompareTop(int doc)
    {
        return @delegate.CompareTop(doc);
    }

    public void Copy(int slot, int doc)
    {
        @delegate.Copy(slot, doc);
    }

    public void SetScorer(Scorable scorer)
    {
        @delegate.SetScorer(scorer);
    }

    public DocIdSetIterator CompetitiveIterator()
    {
        return paging ? @delegate.CompetitiveIterator() : null;
    }

    public void SetHitsThresholdReached()
    {
        hitsThresholdReached = true;
        if (paging)
        {
            @delegate.SetHitsThresholdReached();
        }
    }
}
