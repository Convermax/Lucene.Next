using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A conjunction of DocIdSetIterators. Requires that all of its sub-iterators must be on the same
/// document all the time. This iterates over the doc ids that are present in each given
/// DocIdSetIterator. <br/>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
internal sealed class ConjunctionDISI : FilterDocIdSetIterator
{
    /// <summary>
    /// Adds the scorer, possibly splitting up into two phases or collapsing if it is another
    /// conjunction
    /// </summary>
    internal static void AddScorer(Scorer scorer, IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        TwoPhaseIterator twoPhaseIter = scorer.GetTwoPhaseIterator();
        if (twoPhaseIter != null)
        {
            AddTwoPhaseIterator(twoPhaseIter, allIterators, twoPhaseIterators);
        }
        else
        {
            // no approximation support, use the iterator as-is
            AddIterator(scorer.GetIterator(), allIterators, twoPhaseIterators);
        }
    }

    internal static void AddIterator(DocIdSetIterator disi, IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        TwoPhaseIterator twoPhase = TwoPhaseIterator.Unwrap(disi);
        if (twoPhase != null)
        {
            AddTwoPhaseIterator(twoPhase, allIterators, twoPhaseIterators);
        }
        else if (disi.GetType() == typeof(ConjunctionDISI))
        {
            // Check for exactly this class for collapsing
            ConjunctionDISI conjunction = (ConjunctionDISI)disi;
            // subconjuctions have already split themselves into two phase iterators and others, so we can
            // take those
            // iterators as they are and move them up to this conjunction
            allIterators.Add(conjunction.lead1);
            allIterators.Add(conjunction.lead2);
            Collections.AddAll(allIterators, conjunction.others);
        }
        else if (disi.GetType() == typeof(BitSetConjunctionDISI))
        {
            BitSetConjunctionDISI conjunction = (BitSetConjunctionDISI)disi;
            allIterators.Add(conjunction.lead);
            Collections.AddAll(allIterators, conjunction.bitSetIterators);
        }
        else
        {
            allIterators.Add(disi);
        }
    }

    internal static void AddTwoPhaseIterator(TwoPhaseIterator twoPhaseIter, IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        AddIterator(twoPhaseIter.approximation, allIterators, twoPhaseIterators);
        if (twoPhaseIter.GetType() == typeof(ConjunctionTwoPhaseIterator))
        {
            // Check for exactly this class for collapsing
            Collections.AddAll(twoPhaseIterators, ((ConjunctionTwoPhaseIterator)twoPhaseIter).twoPhaseIterators);
        }
        else
        {
            twoPhaseIterators.Add(twoPhaseIter);
        }
    }

    internal static DocIdSetIterator CreateConjunction(IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        // check that all sub-iterators are on the same doc ID
        int curDoc = allIterators.Count > 0 ? allIterators[0].DocID : twoPhaseIterators[0].approximation.DocID;
        long minCost = long.MaxValue;
        foreach (DocIdSetIterator allIterator in allIterators)
        {
            if (allIterator.DocID != curDoc)
            {
                ThrowSubIteratorsNotOnSameDocument();
            }

            minCost = Math.Min(allIterator.Cost, minCost);
        }

        foreach (TwoPhaseIterator it in twoPhaseIterators)
        {
            if (it.approximation.DocID != curDoc)
            {
                ThrowSubIteratorsNotOnSameDocument();
            }
        }

        IList<BitSetIterator> bitSetIterators = new List<BitSetIterator>();
        IList<DocIdSetIterator> iterators = new List<DocIdSetIterator>();
        foreach (DocIdSetIterator iterator in allIterators)
        {
            if (iterator is BitSetIterator bitSetIterator && bitSetIterator.Cost > minCost)
            {
                // we put all bitset iterators into bitSetIterators
                // except if they have the minimum cost, since we need
                // them to lead the iteration in that case
                bitSetIterators.Add(bitSetIterator);
            }
            else
            {
                iterators.Add(iterator);
            }
        }

        DocIdSetIterator disi;
        if (iterators.Count == 1)
        {
            disi = iterators[0];
        }
        else
        {
            // Sort the list first to allow the sparser iterator to lead the matching.
            CollectionUtil.TimSort(iterators, WrapperUtils.Create<DocIdSetIterator>((o1, o2) => o1.Cost.CompareTo(o2.Cost)));
            disi = new ConjunctionDISI(iterators);
        }

        if (bitSetIterators.Count > 0)
        {
            disi = new BitSetConjunctionDISI(disi, bitSetIterators);
        }

        if (twoPhaseIterators.IsEmpty() == false)
        {
            disi = TwoPhaseIterator.AsDocIdSetIterator(new ConjunctionTwoPhaseIterator(disi, twoPhaseIterators));
        }

        return disi;
    }

    private static void ThrowSubIteratorsNotOnSameDocument()
    {
        throw new ArgumentException("Sub-iterators of ConjunctionDISI are not on the same document!");
    }

    internal readonly DocIdSetIterator lead1, lead2;
    internal readonly DocIdSetIterator[] others;
    // many at a time, if all of them are postings
    private readonly CommonPostings common;
    private ConjunctionDISI(IList<DocIdSetIterator> iterators) : base(iterators[0])
    {
        if (Asserts.Enabled && !(iterators.Count >= 2))
            throw new InvalidOperationException("iterators.Count>=2");
        lead1 = iterators[0];
        lead2 = iterators[1];
        others = iterators.SubList(2, iterators.Count).ToArray();
        common = CommonPostings.Create(iterators);
    }

    private int AdvanceCommon(int target)
    {
        int doc = common.Advance(target);
        if (doc == -1)
        {
            if (target <= common.KnownUpTo)
            {
                target = common.KnownUpTo == NoMoreDocs ? NoMoreDocs : common.KnownUpTo + 1;
            }

            doc = DoNext(lead1.Advance(target));
            common.LookAhead(doc);
        }

        return doc;
    }

    private int DoNext(int doc)
    {
    advanceHead:
        for (; ; )
        {
            if (Asserts.Enabled && !(doc == lead1.DocID))
                throw new InvalidOperationException("doc==lead1.DocID()");
            // find agreement between the two iterators with the lower costs
            // we special case them because they do not need the
            // 'other.docID() < doc' check that the 'others' iterators need
            int next2 = lead2.Advance(doc);
            if (next2 != doc)
            {
                doc = lead1.Advance(next2);
                if (next2 != doc)
                {
                    continue;
                }
            }

            // then find agreement with other iterators
            foreach (DocIdSetIterator other in others)
            {
                // other.doc may already be equal to doc if we "continued advanceHead"
                // on the previous iteration and the advance on the lead scorer exactly matched.
                if (other.DocID < doc)
                {
                    int next = other.Advance(doc);
                    if (next > doc)
                    {
                        // iterator beyond the current doc - advance lead and continue to the new highest doc.
                        doc = lead1.Advance(next);
                        goto advanceHead;
                    }
                }
            }

            // success - all iterators are on the same doc
            return doc;
        }
    }

    public override int Advance(int target)
    {
        if (Asserts.Enabled && !AssertItersOnSameDoc())
            throw new InvalidOperationException("Sub-iterators of ConjunctionDISI are not on the same document!");
        return common != null ? AdvanceCommon(target) : DoNext(lead1.Advance(target));
    }

    public override int NextDoc()
    {
        if (Asserts.Enabled && !AssertItersOnSameDoc())
            throw new InvalidOperationException("Sub-iterators of ConjunctionDISI are not on the same document!");
        return common != null ? AdvanceCommon(DocID + 1) : DoNext(lead1.NextDoc());
    }

    // Returns {@code true} if all sub-iterators are on the same doc ID, {@code false} otherwise
    private bool AssertItersOnSameDoc()
    {
        int curDoc = lead1.DocID;
        bool iteratorsOnTheSameDoc = (lead2.DocID == curDoc);
        for (int i = 0; i < others.Length && iteratorsOnTheSameDoc; i++)
        {
            iteratorsOnTheSameDoc = iteratorsOnTheSameDoc && (others[i].DocID == curDoc);
        }

        return iteratorsOnTheSameDoc;
    }

    /// <summary>
    /// Conjunction between a <see cref="DocIdSetIterator"/> and one or more <see cref="BitSetIterator"/>s.
    /// </summary>
    private class BitSetConjunctionDISI : FilterDocIdSetIterator
    {
        internal readonly DocIdSetIterator lead;
        internal readonly BitSetIterator[] bitSetIterators;
        private readonly BitSet[] bitSets;
        private readonly int minLength;
        private FixedBitSet scratch;
        internal BitSetConjunctionDISI(DocIdSetIterator lead, ICollection<BitSetIterator> bitSetIterators) : base(lead)
        {
            this.lead = lead;
            if (Asserts.Enabled && !(bitSetIterators.Count > 0))
                throw new InvalidOperationException("bitSetIterators.Count>0");
            this.bitSetIterators = bitSetIterators.ToArray();
            // Put the least costly iterators first so that we exit as soon as possible
            ArrayUtil.TimSort(this.bitSetIterators, WrapperUtils.Create<BitSetIterator>((a, b) => a.Cost.CompareTo(b.Cost)));
            this.bitSets = new BitSet[this.bitSetIterators.Length];
            int minLen = int.MaxValue;
            for (int i = 0; i < this.bitSetIterators.Length; ++i)
            {
                BitSet bitSet = this.bitSetIterators[i].BitSet;
                this.bitSets[i] = bitSet;
                minLen = Math.Min(minLen, bitSet.Length);
            }

            this.minLength = minLen;
        }

        public override int NextDoc()
        {
            if (Asserts.Enabled && !AssertItersOnSameDoc())
                throw new InvalidOperationException("Sub-iterators of ConjunctionDISI are not on the same document!");
            return DoNext(lead.NextDoc());
        }

        public override int Advance(int target)
        {
            if (Asserts.Enabled && !AssertItersOnSameDoc())
                throw new InvalidOperationException("Sub-iterators of ConjunctionDISI are not on the same document!");
            return DoNext(lead.Advance(target));
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset <= DocID))
                throw new InvalidOperationException("offset=" + offset + " docID()=" + DocID + " upTo=" + upTo);
            int doc = DocID;
            if (doc >= upTo)
            {
                return;
            }

            // Bulk masking has fixed per-window cost; sparse leads are cheaper to advance per doc.
            if (lead.Cost < bitSet.Length)
            {
                base.IntoBitSet(upTo, bitSet, offset);
                return;
            }

            int bulkUpTo = Math.Min(upTo, minLength);
            long destinationEnd = (long)offset + bitSet.Length;
            if (destinationEnd < bulkUpTo)
            {
                bulkUpTo = (int)destinationEnd;
            }

            if (doc < bulkUpTo)
            {
                if (scratch == null || scratch.Length != bitSet.Length)
                {
                    scratch = new FixedBitSet(bitSet.Length);
                }
                else
                {
                    scratch.Clear();
                }

                lead.IntoBitSet(bulkUpTo, scratch, offset);
                foreach (BitSet bitSetMask in bitSets)
                {
                    ((IBits)bitSetMask).ApplyMask(scratch, offset);
                }

                bitSet.Or(scratch);
                DoNext(lead.DocID);
            }

            if (DocID < upTo)
            {
                base.IntoBitSet(upTo, bitSet, offset);
            }
        }

        private int DoNext(int doc)
        {
            for (; ; doc = lead.NextDoc())
            {
                if (doc >= minLength)
                {
                    if (doc != NoMoreDocs)
                    {
                        lead.Advance(NoMoreDocs);
                    }

                    foreach (BitSetIterator iterator in bitSetIterators)
                    {
                        iterator.SetDocId(NoMoreDocs);
                    }

                    return NoMoreDocs;
                }

                foreach (BitSet bitSet in bitSets)
                {
                    if (bitSet[doc] == false)
                    {
                        goto continueAdvanceLead;
                    }
                }

                foreach (BitSetIterator iterator in bitSetIterators)
                {
                    iterator.SetDocId(doc);
                }

                return doc;
            continueAdvanceLead:;
            }
        }

        // Returns {@code true} if all sub-iterators are on the same doc ID, {@code false} otherwise
        private bool AssertItersOnSameDoc()
        {
            int curDoc = lead.DocID;
            bool iteratorsOnTheSameDoc = true;
            for (int i = 0; i < bitSetIterators.Length && iteratorsOnTheSameDoc; i++)
            {
                iteratorsOnTheSameDoc = iteratorsOnTheSameDoc && (bitSetIterators[i].DocID == curDoc);
            }

            return iteratorsOnTheSameDoc;
        }
    }

    /// <summary>
    /// <see cref="TwoPhaseIterator"/> implementing a conjunction.
    /// </summary>
    private sealed class ConjunctionTwoPhaseIterator : TwoPhaseIterator
    {
        internal readonly TwoPhaseIterator[] twoPhaseIterators;
        private readonly float matchCost;
        internal ConjunctionTwoPhaseIterator(DocIdSetIterator approximation, IList<TwoPhaseIterator> twoPhaseIterators) : base(approximation)
        {
            if (Asserts.Enabled && !(twoPhaseIterators.Count > 0))
                throw new InvalidOperationException("twoPhaseIterators.Count>0");
            CollectionUtil.TimSort(twoPhaseIterators, WrapperUtils.Create<TwoPhaseIterator>((o1, o2) => FloatUtils.Compare(o1.MatchCost, o2.MatchCost)));
            this.twoPhaseIterators = twoPhaseIterators.ToArray();
            // Compute the matchCost as the total matchCost of the sub iterators.
            // TODO: This could be too high because the matching is done cheapest first: give the lower
            // matchCosts a higher weight.
            float totalMatchCost = 0;
            foreach (TwoPhaseIterator tpi in twoPhaseIterators)
            {
                totalMatchCost += tpi.MatchCost;
            }

            matchCost = totalMatchCost;
        }

        public override bool Matches()
        {
            foreach (TwoPhaseIterator twoPhaseIterator in twoPhaseIterators)
            {
                // match cheapest first
                if (twoPhaseIterator.Matches() == false)
                {
                    return false;
                }
            }

            return true;
        }

        public override float MatchCost => matchCost;
    }
}
