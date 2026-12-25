namespace Lucene.Search;

/// <summary>
/// <para>
/// Expert: comparator that gets instantiated on each leaf from a top-level <c>FieldComparator</c>
/// instance.
/// </para>
/// <para>
/// A leaf comparator must define these functions:
/// </para>
/// <list type="bullet">
/// <item><description><c>SetBottom</c> This method is called by <c>FieldValueHitQueue</c> to notify the
///       FieldComparator of the current weakest ("bottom") slot. Note that this slot may not hold
///       the weakest value according to your comparator, in cases where your comparator is not the
///       primary one (ie, is only used to break ties from the comparators before it).</description></item>
/// <item><description><c>CompareBottom</c> Compare a new hit (docID) against the "weakest" (bottom) entry in
///       the queue.</description></item>
/// <item><description><c>CompareTop</c> Compare a new hit (docID) against the top value previously set by a
///       call to <c>FieldComparator.SetTopValue</c>.</description></item>
/// <item><description><c>Copy</c> Installs a new hit into the priority queue. The <c>FieldValueHitQueue</c>
///       calls this method when a new hit is competitive.</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>See <c>FieldComparator</c></para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public interface ILeafFieldComparator
{
    /// <summary>
    /// Set the bottom slot, ie the "weakest" (sorted last) entry in the queue. When <c>CompareBottom</c> is called, you should compare against this slot. This will always be called
    /// before <c>CompareBottom</c>.
    /// </summary>
    /// <param name="slot">the currently weakest (sorted last) slot in the queue</param>
    void SetBottom(int slot);
    /// <summary>
    /// <para>
    /// Compare the bottom of the queue with this doc. This will only invoked after setBottom has been
    /// called. This should return the same result as <c>FieldComparator.Compare(int, int)</c>} as if
    /// bottom were slot1 and the new document were slot 2.
    /// </para>
    /// <para>
    /// For a search that hits many results, this method will be the hotspot (invoked by far the
    /// most frequently).
    /// </para>
    /// </summary>
    /// <param name="doc">that was hit</param>
    /// <returns>any <c>N &lt; 0</c> if the doc's value is sorted after the bottom entry (not
    ///     competitive), any <c>N &gt; 0</c> if the doc's value is sorted before the bottom entry and
    ///     <c>0</c> if they are equal.</returns>
    int CompareBottom(int doc);
    /// <summary>
    /// Compare the top value with this doc. This will only invoked after setTopValue has been called.
    /// This should return the same result as <c>FieldComparator.Compare(int, int)</c>} as if topValue
    /// were slot1 and the new document were slot 2. This is only called for searches that use
    /// searchAfter (deep paging).
    /// </summary>
    /// <param name="doc">that was hit</param>
    /// <returns>any <c>N &lt; 0</c> if the doc's value is sorted after the top entry (not competitive),
    ///     any <c>N &gt; 0</c> if the doc's value is sorted before the top entry and <c>0</c> if they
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
    ///     <c>null</c> if such an iterator is not available for the current comparator or segment.</returns>
    DocIdSetIterator GetCompetitiveIterator()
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
}
