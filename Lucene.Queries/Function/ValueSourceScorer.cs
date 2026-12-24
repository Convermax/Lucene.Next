using Lucene.Index;
using Lucene.Search;

namespace Lucene.Queries.Function;

/// <summary>
/// <para>
/// <see cref="Scorer"/> which returns the result of <see cref="FunctionValues.FloatVal(int)"/> as the score for
/// a document, and which filters out documents that don't match <c>Matches(int)</c>. This Scorer
/// has a <see cref="TwoPhaseIterator"/>. This is similar to <see cref="FunctionQuery"/>, with an added filter.
/// </para>
/// <para>
/// Note: If the scores are needed, then the underlying value will probably be fetched/computed
/// twice -- once to filter and next to return the score. If that's non-trivial then consider
/// wrapping it in an implementation that will cache the current value.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="FunctionQuery"/>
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
    /// Override to decide if this document matches. It's called by <see cref="Lucene.Search.TwoPhaseIterator.Matches()"/>.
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
    /// class This method should be overridden for specifying custom cost methods. Used by <see cref="Lucene.Search.TwoPhaseIterator.MatchCost()"/> for the instance owned by this class
    /// </summary>
    /// <returns>cost of access</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected virtual float MatchCost()
    {
        // Cost of iteration is fixed cost + cost exposed by delegated FunctionValues instance
        return DEF_COST + values.Cost();
    }
}
