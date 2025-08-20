using Lucene.Index;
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

namespace Lucene.Queries.Function;
public abstract class ValueSourceScorer : Scorer
{
    // Fixed cost for a single iteration of the TwoPhaseIterator instance
    private static readonly int DEF_COST = 5;
    protected readonly FunctionValues values;
    private readonly TwoPhaseIterator twoPhaseIterator;
    private readonly DocIdSetIterator disi;
    protected ValueSourceScorer(LeafReaderContext readerContext, FunctionValues values)
    {
        this.values = values;
        DocIdSetIterator approximation = DocIdSetIterator.All(readerContext.Reader().MaxDoc()); // no approximation!
        this.twoPhaseIterator = new AnonymousTwoPhaseIterator(this, approximation);
        this.disi = Search.TwoPhaseIterator.AsDocIdSetIterator(twoPhaseIterator);
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public AnonymousTwoPhaseIterator(ValueSourceScorer pclass, DocIdSetIterator approximation) : base(approximation)
        {
            this.pclass = pclass;
        }

        public override bool Matches()
        {
            return this.pclass.Matches(approximation.DocID());
        }

        public override float MatchCost()
        {
            return pclass.MatchCost();
        }
        private readonly ValueSourceScorer pclass;
    }

    /// <summary>
    /// Override to decide if this document matches. It's called by {@link TwoPhaseIterator#matches()}.
    /// </summary>
    public abstract bool Matches(int doc);
    public override DocIdSetIterator GetEnumerator()
    {
        return disi;
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return twoPhaseIterator;
    }

    public override int DocID()
    {
        return disi.DocID();
    }

    public override float Score()
    {
        // (same as FunctionQuery, but no qWeight)  TODO consider adding configurable qWeight
        float score = values.FloatVal(disi.DocID());
        // Current Lucene priority queues can't handle NaN and -Infinity, so
        // map to -float.MaxValue. This conditional handles both -infinity
        // and NaN since comparisons with NaN are always false.
        return score > float.NegativeInfinity ? score : -float.MaxValue;
    }

    public override float GetMaxScore(int upTo)
    {
        return float.PositiveInfinity;
    }

    /// <summary>
    /// Cost evaluation function which defines the cost of access for the TwoPhaseIterator for this
    /// class This method should be overridden for specifying custom cost methods. Used by {@link
    /// TwoPhaseIterator#matchCost()} for the instance owned by this class
    /// </summary>
    /// <returns>cost of access</returns>
    /// <remarks>@lucene.experimental</remarks>
    protected virtual float MatchCost()
    {
        // Cost of iteration is fixed cost + cost exposed by delegated FunctionValues instance
        return DEF_COST + values.Cost();
    }
}