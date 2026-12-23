using Lucene.Util;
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
internal sealed class ConjunctionBulkScorer : BulkScorer
{
    private readonly Scorable[] scoringScorers;
    private readonly DocIdSetIterator lead1, lead2;
    private readonly IList<DocIdSetIterator> others;
    private readonly Scorable scorable;
    internal ConjunctionBulkScorer(ICollection<Scorer> requiredScoring, IList<Scorer> requiredNoScoring)
    {
        int numClauses = requiredScoring.Count + requiredNoScoring.Count;
        if (numClauses <= 1)
        {
            throw new ArgumentException("Expected 2 or more clauses, got " + numClauses);
        }

        IList<Scorer> allScorers = new List<Scorer>();
        allScorers.AddAll(requiredScoring);
        allScorers.AddAll(requiredNoScoring);
        this.scoringScorers = requiredScoring.Stream().Map(ScorerUtil.LikelyTermScorer).ToArray();
        IList<DocIdSetIterator> iterators = new List<DocIdSetIterator>();
        foreach (Scorer scorer in allScorers)
        {
            iterators.Add(scorer.GetEnumerator());
        }

        Collections.Sort(iterators, Comparator.ComparingLong< DocIdSetIterator>(v=>v.Cost()));
        lead1 = iterators[0];
        lead2 = iterators[1];
        others = ListUtils.CopyOf(iterators.SubList(2, iterators.Count));
        scorable = new AnonymousScorable(this, allScorers);
    }

    private sealed class AnonymousScorable : Scorable
    {
        public override float Score()
        {
            double score = 0;
            foreach (Scorable scorer in this.pclass.scoringScorers)
            {
                score += scorer.Score();
            }

            return (float)(score);
        }

        public override ICollection<ChildScorable> GetChildren()
        {
            List<ChildScorable> children = new List<ChildScorable>();
            foreach (Scorer scorer in allScorers)
            {
                children.Add(new ChildScorable(scorer, "MUST"));
            }

            return children;
        }

        private readonly ConjunctionBulkScorer pclass;
        private readonly IList<Scorer> allScorers;
        public AnonymousScorable(ConjunctionBulkScorer pclass, IList<Scorer> allScorers)
        {
            this.pclass = pclass;
            this.allScorers = allScorers;
        }
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        if (Asserts.Enabled && !(lead1.DocID() >= lead2.DocID()))
            throw new InvalidOperationException("lead1.DocID()>=lead2.DocID()");
        if (lead1.DocID() < min)
        {
            lead1.Advance(min);
        }

        if (lead1.DocID() >= max)
        {
            return lead1.DocID();
        }

        collector.SetScorer(scorable);
        IList<DocIdSetIterator> otherIterators = this.others;
        DocIdSetIterator collectorIterator = collector.CompetitiveIterator();
        if (collectorIterator != null)
        {
            otherIterators = new List<DocIdSetIterator>(otherIterators);
            otherIterators.Add(collectorIterator);
        }

        DocIdSetIterator[] others = otherIterators.ToArray();
        // In the main for loop, we want to be able to rely on the invariant that lead1.docID() >
        // lead2.doc(). However it's possible that these two are equal on the first document in a
        // scoring window. So we treat this case separately here.
        if (lead1.DocID() == lead2.DocID())
        {
            int doc = lead1.DocID();
            if (acceptDocs == null || acceptDocs[doc])
            {
                bool match = true;
                foreach (DocIdSetIterator it in others)
                {
                    if (it.DocID() < doc)
                    {
                        int next = it.Advance(doc);
                        if (next != doc)
                        {
                            lead1.Advance(next);
                            match = false;
                            break;
                        }
                    }

                    if (Asserts.Enabled && !(it.DocID() == doc))
                        throw new InvalidOperationException("it.DocID()==doc");
                }

                if (match)
                {
                    collector.Collect(doc);
                    lead1.NextDoc();
                }
            }
            else
            {
                lead1.NextDoc();
            }
        }

            for (int doc = lead1.DocID(); doc < max;)
            {
                if (Asserts.Enabled && !(lead2.DocID() < doc))
                    throw new InvalidOperationException("lead2.DocID()<doc");
                if (acceptDocs != null && acceptDocs[doc] == false)
                {
                    doc = lead1.NextDoc();
                    continue;
                }

                // We maintain the invariant that lead2.docID() < lead1.docID() so that we don't need to check
                // if lead2 is already on the same doc as lead1 here.
                int next2 = lead2.Advance(doc);
                if (next2 != doc)
                {
                    doc = lead1.Advance(next2);
                    if (doc != next2)
                    {
                        continue;
                    }
                    else if (doc >= max)
                    {
                        break;
                    }
                    else if (acceptDocs != null && acceptDocs[doc] == false)
                    {
                        doc = lead1.NextDoc();
                        continue;
                    }
                }

                if (Asserts.Enabled && !(lead2.DocID() == doc))
                    throw new InvalidOperationException("lead2.DocID()==doc");
                foreach (DocIdSetIterator it in others)
                {
                    if (it.DocID() < doc)
                    {
                        int next = it.Advance(doc);
                        if (next != doc)
                        {
                            doc = lead1.Advance(next);
                            goto continueAdvanceHead;
                        }
                    }

                    if (Asserts.Enabled && !(it.DocID() == doc))
                        throw new InvalidOperationException("it.DocID()==doc");
                }

                collector.Collect(doc);
                doc = lead1.NextDoc();
                continueAdvanceHead:;
            }

        return lead1.DocID();
    }

    public override long Cost()
    {
        return lead1.Cost();
    }
}