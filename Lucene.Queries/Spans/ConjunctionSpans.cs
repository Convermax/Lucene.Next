using Lucene.Search;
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

namespace Lucene.Queries.Spans;
public abstract class ConjunctionSpans : Spans
{
    // in query order
    internal readonly Spans[] subSpans;
    // use to move to next doc with all clauses
    internal readonly DocIdSetIterator conjunction;
    // a first start position is available in current doc for
    internal bool atFirstInCurrentDoc;
    // nextStartPosition
    // one subspans exhausted in current doc
    internal bool oneExhaustedInCurrentDoc;
    internal ConjunctionSpans(IList<Spans> subSpans)
    {
        if (subSpans.Count < 2)
        {
            throw new ArgumentException("Less than 2 subSpans.size():" + subSpans.Count);
        }

        this.subSpans = subSpans.ToArray<Spans[]>();
        this.conjunction = IntersectSpans(subSpans);
        // ensure for doc -1 that start/end positions are -1
        this.atFirstInCurrentDoc = true;
    }

    public override int DocID()
    {
        return conjunction.DocID();
    }

    public override long Cost()
    {
        return conjunction.Cost();
    }

    public override int NextDoc()
    {
        return (conjunction.NextDoc() == NO_MORE_DOCS) ? NO_MORE_DOCS : ToMatchDoc();
    }

    public override int Advance(int target)
    {
        return (conjunction.Advance(target) == NO_MORE_DOCS) ? NO_MORE_DOCS : ToMatchDoc();
    }

    internal virtual int ToMatchDoc()
    {
        oneExhaustedInCurrentDoc = false;
        while (true)
        {
            if (TwoPhaseCurrentDocMatches())
            {
                return DocID();
            }

            if (conjunction.NextDoc() == NO_MORE_DOCS)
            {
                return NO_MORE_DOCS;
            }
        }
    }

    internal abstract bool TwoPhaseCurrentDocMatches();
    /// <summary>
    /// Return a {@link TwoPhaseIterator} view of this ConjunctionSpans.
    /// </summary>
    public override TwoPhaseIterator AsTwoPhaseIterator()
    {
        float totalMatchCost = 0;
        // Compute the matchCost as the total matchCost/positionsCostant of the sub spans.
        foreach (Spans spans in subSpans)
        {
            TwoPhaseIterator tpi = spans.AsTwoPhaseIterator();
            if (tpi != null)
            {
                totalMatchCost += tpi.MatchCost();
            }
            else
            {
                totalMatchCost += spans.PositionsCost();
            }
        }

        float matchCost = totalMatchCost;
        return new AnonymousTwoPhaseIterator(conjunction, this, matchCost);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.pclass.TwoPhaseCurrentDocMatches();
        }

        public override float MatchCost()
        {
            return matchCost;
        }

        private readonly Lucene.Search.DocIdSetIterator conjunction;
        private readonly ConjunctionSpans pclass;
        private readonly float matchCost;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator conjunction, ConjunctionSpans pclass, float matchCost) : base(conjunction)
        {
            this.conjunction = conjunction;
            this.pclass = pclass;
            this.matchCost = matchCost;
        }
    }

    public override float PositionsCost()
    {
        // asTwoPhaseIterator never returns null here.
        throw new NotSupportedException();
    }

    public virtual Spans[] GetSubSpans()
    {
        return subSpans;
    }

    private static DocIdSetIterator IntersectSpans(IList<Spans> spanList)
    {
        if (spanList.Count < 2)
        {
            throw new ArgumentException("Cannot make a ConjunctionDISI of less than 2 iterators");
        }

        IList<DocIdSetIterator> allIterators = new List<DocIdSetIterator>();
        IList<TwoPhaseIterator> twoPhaseIterators = new List<TwoPhaseIterator>();
        foreach (Spans spans in spanList)
        {
            AddSpans(spans, allIterators, twoPhaseIterators);
        }

        return ConjunctionUtils.CreateConjunction(allIterators, twoPhaseIterators);
    }

    private static void AddSpans(Spans spans, IList<DocIdSetIterator> allIterators, IList<TwoPhaseIterator> twoPhaseIterators)
    {
        TwoPhaseIterator twoPhaseIter = spans.AsTwoPhaseIterator();
        if (twoPhaseIter != null)
        {
            ConjunctionUtils.AddTwoPhaseIterator(twoPhaseIter, allIterators, twoPhaseIterators);
        }
        else
        {
            // no approximation support, use the iterator as-is
            ConjunctionUtils.AddIterator(spans, allIterators, twoPhaseIterators);
        }
    }
}