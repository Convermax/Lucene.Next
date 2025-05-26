using Org.Apache.Lucene.Util;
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
internal sealed class ConjunctionDISI : DocIdSetIterator
{
    /// <summary>
    /// Adds the scorer, possibly splitting up into two phases or collapsing if it is another
    /// conjunction
    /// </summary>
    internal static void AddScorer(Scorer scorer, IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        TwoPhaseIterator twoPhaseIter = scorer.TwoPhaseIterator();
        if (twoPhaseIter != null)
        {
            AddTwoPhaseIterator(twoPhaseIter, allIterators, twoPhaseIterators);
        }
        else
        {
            // no approximation support, use the iterator as-is
            AddIterator(scorer.GetEnumerator(), allIterators, twoPhaseIterators);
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
            ConjunctionDISI conjunction = (ConjunctionDISI)(disi);
            // subconjuctions have already split themselves into two phase iterators and others, so we can
            // take those
            // iterators as they are and move them up to this conjunction
            allIterators.Add(conjunction.lead1);
            allIterators.Add(conjunction.lead2);
            Collections.AddAll(allIterators, conjunction.others);
        }
        else if (disi.GetType() == typeof(BitSetConjunctionDISI))
        {
            BitSetConjunctionDISI conjunction = (BitSetConjunctionDISI)(disi);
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
        AddIterator(twoPhaseIter.Approximation(), allIterators, twoPhaseIterators);
        if (twoPhaseIter.GetType() == typeof(ConjunctionTwoPhaseIterator))
        {
            // Check for exactly this class for collapsing
            Collections.AddAll(twoPhaseIterators, ((ConjunctionTwoPhaseIterator)(twoPhaseIter)).twoPhaseIterators);
        }
        else
        {
            twoPhaseIterators.Add(twoPhaseIter);
        }
    }

    internal static DocIdSetIterator CreateConjunction(IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        // check that all sub-iterators are on the same doc ID
        int curDoc = allIterators.Count > 0 ? allIterators[0].DocID() : twoPhaseIterators[0].approximation.DocID();
        long minCost = long.MaxValue;
        foreach (DocIdSetIterator allIterator in allIterators)
        {
            if (allIterator.DocID() != curDoc)
            {
                ThrowSubIteratorsNotOnSameDocument();
            }

            minCost = Math.Min(allIterator.Cost(), minCost);
        }

        foreach (TwoPhaseIterator it in twoPhaseIterators)
        {
            if (it.Approximation().DocID() != curDoc)
            {
                ThrowSubIteratorsNotOnSameDocument();
            }
        }

        IList<BitSetIterator> bitSetIterators = new List();
        IList<DocIdSetIterator> iterators = new List();
        foreach (DocIdSetIterator iterator in allIterators)
        {
            if (iterator is BitSetIterator bitSetIterator && bitSetIterator.Cost() > minCost)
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
    private ConjunctionDISI(IList<DocIdSetIterator> iterators)
    {
        if (!(iterators.Count >= 2))
            Debug.Fail("iterators.Count>=2");
        // Sort the array the first time to allow the least frequent DocsEnum to
        // lead the matching.
        CollectionUtil.TimSort(iterators, ((o1, o2) => Long.Compare(o1.Cost(), o2.Cost())));
        lead1 = iterators[0];
        lead2 = iterators[1];
        others = iterators.SubList(2, iterators.Count).ToArray(new DocIdSetIterator[0]);
    }

    private int DoNext(int doc)
    {
        advanceHead:
            for (;;)
            {
                if (!(doc == lead1.DocID()))
                    Debug.Fail("doc==lead1.DocID()");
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
                    if (other.DocID() < doc)
                    {
                        int next = other.Advance(doc);
                        if (next > doc)
                        {
                            // iterator beyond the current doc - advance lead and continue to the new highest doc.
                            doc = lead1.Advance(next);
                            continue;
                        }
                    }
                }

                // success - all iterators are on the same doc
                return doc;
            }
    }

    public override int Advance(int target)
    {
        if (!(AssertItersOnSameDoc()))
            Debug.Fail("Sub-iterators of ConjunctionDISI are not one the same document!");
        return DoNext(lead1.Advance(target));
    }

    public override int DocID()
    {
        return lead1.DocID();
    }

    public override int NextDoc()
    {
        if (!(AssertItersOnSameDoc()))
            Debug.Fail("Sub-iterators of ConjunctionDISI are not on the same document!");
        return DoNext(lead1.NextDoc());
    }

    public override long Cost()
    {
        // overestimate
        return lead1.Cost();
    }

    // Returns {@code true} if all sub-iterators are on the same doc ID, {@code false} otherwise
    private bool AssertItersOnSameDoc()
    {
        int curDoc = lead1.DocID();
        bool iteratorsOnTheSameDoc = (lead2.DocID() == curDoc);
        for (int i = 0; (i < others.Length && iteratorsOnTheSameDoc); i++)
        {
            iteratorsOnTheSameDoc = iteratorsOnTheSameDoc && (others[i].DocID() == curDoc);
        }

        return iteratorsOnTheSameDoc;
    }

    /// <summary>
    /// Conjunction between a {@link DocIdSetIterator} and one or more {@link BitSetIterator}s.
    /// </summary>
    private class BitSetConjunctionDISI : DocIdSetIterator
    {
        private readonly DocIdSetIterator lead;
        private readonly BitSetIterator[] bitSetIterators;
        private readonly Org.Apache.Lucene.Util.BitSet[] bitSets;
        private readonly int minLength;
        internal BitSetConjunctionDISI(DocIdSetIterator lead, Collection<BitSetIterator> bitSetIterators)
        {
            this.lead = lead;
            if (!(bitSetIterators.Count > 0))
                Debug.Fail("bitSetIterators.Count>0");
            this.bitSetIterators = bitSetIterators.ToArray(new BitSetIterator[0]);
            // Put the least costly iterators first so that we exit as soon as possible
            ArrayUtil.TimSort(this.bitSetIterators, ((a, b) => Long.Compare(a.Cost(), b.Cost())));
            this.bitSets = new Org.Apache.Lucene.Util.BitSet[this.bitSetIterators.Length];
            int minLen = int.MaxValue;
            for (int i = 0; i < this.bitSetIterators.Length; ++i)
            {
                Org.Apache.Lucene.Util.BitSet bitSet = this.bitSetIterators[i].GetBitSet();
                this.bitSets[i] = bitSet;
                minLen = Math.Min(minLen, bitSet.length());
            }

            this.minLength = minLen;
        }

        public override int DocID()
        {
            return lead.DocID();
        }

        public override int NextDoc()
        {
            if (!(AssertItersOnSameDoc()))
                Debug.Fail("Sub-iterators of ConjunctionDISI are not on the same document!");
            return DoNext(lead.NextDoc());
        }

        public override int Advance(int target)
        {
            if (!(AssertItersOnSameDoc()))
                Debug.Fail("Sub-iterators of ConjunctionDISI are not on the same document!");
            return DoNext(lead.Advance(target));
        }

        private int DoNext(int doc)
        {
            advanceLead:
                for (;; doc = lead.NextDoc())
                {
                    if (doc >= minLength)
                    {
                        if (doc != NO_MORE_DOCS)
                        {
                            lead.Advance(NO_MORE_DOCS);
                        }

                        return NO_MORE_DOCS;
                    }

                    foreach (Org.Apache.Lucene.Util.BitSet bitSet in bitSets)
                    {
                        if (bitSet[doc] == false)
                        {
                            continue;
                        }
                    }

                    foreach (BitSetIterator iterator in bitSetIterators)
                    {
                        iterator.SetDocId(doc);
                    }

                    return doc;
                }
        }

        public override long Cost()
        {
            return lead.Cost();
        }

        // Returns {@code true} if all sub-iterators are on the same doc ID, {@code false} otherwise
        private bool AssertItersOnSameDoc()
        {
            int curDoc = lead.DocID();
            bool iteratorsOnTheSameDoc = true;
            for (int i = 0; (i < bitSetIterators.Length && iteratorsOnTheSameDoc); i++)
            {
                iteratorsOnTheSameDoc = iteratorsOnTheSameDoc && (bitSetIterators[i].DocID() == curDoc);
            }

            return iteratorsOnTheSameDoc;
        }
    }

    /// <summary>
    /// {@link TwoPhaseIterator} implementing a conjunction.
    /// </summary>
    private sealed class ConjunctionTwoPhaseIterator : TwoPhaseIterator
    {
        private readonly TwoPhaseIterator[] twoPhaseIterators;
        private readonly float matchCost;
        private ConjunctionTwoPhaseIterator(DocIdSetIterator approximation, IList<TwoPhaseIterator> twoPhaseIterators) : base(approximation)
        {
            if (!(twoPhaseIterators.Count > 0))
                Debug.Fail("twoPhaseIterators.Count>0");
            CollectionUtil.TimSort(twoPhaseIterators, ((o1, o2) => Float.Compare(o1.MatchCost(), o2.MatchCost())));
            this.twoPhaseIterators = twoPhaseIterators.ToArray(new TwoPhaseIterator[twoPhaseIterators.Count]);
            // Compute the matchCost as the total matchCost of the sub iterators.
            // TODO: This could be too high because the matching is done cheapest first: give the lower
            // matchCosts a higher weight.
            float totalMatchCost = 0;
            foreach (TwoPhaseIterator tpi in twoPhaseIterators)
            {
                totalMatchCost += tpi.MatchCost();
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

        public override float MatchCost()
        {
            return matchCost;
        }
    }
}