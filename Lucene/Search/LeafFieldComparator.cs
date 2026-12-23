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
public interface LeafFieldComparator
{
    /// <summary>
    /// Set the bottom slot, ie the "weakest" (sorted last) entry in the queue. When {@link
    /// #compareBottom} is called, you should compare against this slot. This will always be called
    /// before {@link #compareBottom}.
    /// </summary>
    /// <param name = "slot">the currently weakest (sorted last) slot in the queue</param>
    void SetBottom(int slot);
    /// <summary>
    /// Compare the bottom of the queue with this doc. This will only invoked after setBottom has been
    /// called. This should return the same result as {@link FieldComparator#compare(int,int)}} as if
    /// bottom were slot1 and the new document were slot 2.
    /// 
    /// <p>For a search that hits many results, this method will be the hotspot (invoked by far the
    /// most frequently).
    /// </summary>
    /// <param name = "doc">that was hit</param>
    /// <returns>any {@code N < 0 } if  the  doc ' s  value  is  sorted  after  the  bottom  entry ( not  ///competitive ) , any { @ code  N> 0} if the doc's value is sorted before the bottom entry and
    ///     {@code 0} if they are equal.</returns>
    int CompareBottom(int doc);
    /// <summary>
    /// Compare the top value with this doc. This will only invoked after setTopValue has been called.
    /// This should return the same result as {@link FieldComparator#compare(int,int)}} as if topValue
    /// were slot1 and the new document were slot 2. This is only called for searches that use
    /// searchAfter (deep paging).
    /// </summary>
    /// <param name = "doc">that was hit</param>
    /// <returns>any {@code N < 0 } if  the  doc ' s  value  is  sorted  after  the  top  entry ( not  competitive ) , ///any { @ code  N> 0} if the doc's value is sorted before the top entry and {@code 0} if they
    ///     are equal.</returns>
    int CompareTop(int doc);
    /// <summary>
    /// This method is called when a new hit is competitive. You should copy any state associated with
    /// this document that will be required for future comparisons, into the specified slot.
    /// </summary>
    /// <param name = "slot">which slot to copy the hit to</param>
    /// <param name = "doc">docID relative to current reader</param>
    void Copy(int slot, int doc);
    /// <summary>
    /// Sets the Scorer to use in case a document's score is needed.
    /// </summary>
    /// <param name = "scorer">Scorer instance that you should use to obtain the current hit's score, if
    ///     necessary.</param>
    void SetScorer(Scorable scorer);
    /// <summary>
    /// Returns a competitive iterator
    /// </summary>
    /// <returns>an iterator over competitive docs that are stronger than already collected docs or
    ///     {@code null} if such an iterator is not available for the current comparator or segment.</returns>
    DocIdSetIterator CompetitiveIterator()
    {
        return null;
    }

    /// <summary>
    /// Informs this leaf comparator that hits threshold is reached. This method is called from a
    /// collector when hits threshold is reached.
    /// </summary>
    void SetHitsThresholdReached()
    {
    }

    /// <summary>
    /// Informs this leaf comparator that document skipping should be disabled for this segment. Called
    /// by {@link TopFieldCollector} when the search sort is a prefix of <em>this segment's</em> index
    /// sort, so the collector can already terminate early and any extra skipping work in the
    /// comparator is redundant. This is a per-segment decision: a {@link
    /// org.apache.lucene.index.MultiReader} may combine segments with different index sorts.
    /// </summary>
    void DisableSkipping()
    {
    }
}