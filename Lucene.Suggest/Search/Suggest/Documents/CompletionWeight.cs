using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Expert: the Weight for CompletionQuery, used to score and explain these queries.
/// </para>
/// <para>
/// Subclasses can override <see cref="SetNextMatch(IntsRef)"/>, <see cref="Boost()"/> and <see cref="Context"/> to calculate the boost and extract the context of a matched path prefix.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class CompletionWeight : Weight
{
    private readonly CompletionQuery completionQuery;
    private readonly Automaton automaton;

    /// <summary>
    /// Creates a weight for <c>query</c> with an <c>automaton</c>, using the <c>reader</c> for index stats
    /// </summary>
    public CompletionWeight(CompletionQuery query, Automaton automaton) : base(query)
    {
        this.completionQuery = query;
        this.automaton = automaton;
    }

    /// <summary>
    /// Returns the automaton specified by the <see cref="CompletionQuery"/>
    /// </summary>
    /// <returns>query automaton</returns>
    public virtual Automaton Automaton => automaton;

    /// <summary>
    /// <para>
    /// Set for every partial path in the index that matched the query automaton.
    /// </para>
    /// <para>
    /// Subclasses should override <see cref="Boost()"/> and <see cref="Context"/> to return an appropriate
    /// value with respect to the current pathPrefix.
    /// </para>
    /// </summary>
    /// <param name="pathPrefix">the prefix of a matched path</param>
    protected internal virtual void SetNextMatch(IntsRef pathPrefix)
    {
    }

    /// <summary>
    /// Returns the boost of the partial path set by <see cref="SetNextMatch(IntsRef)"/>
    /// </summary>
    /// <returns>suggestion query-time boost</returns>
    protected internal virtual float Boost()
    {
        return 0;
    }

    /// <summary>
    /// Returns the context of the partial path set by <see cref="SetNextMatch(IntsRef)"/>
    /// </summary>
    /// <returns>suggestion context</returns>
    protected internal virtual string Context()
    {
        return null;
    }

    public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
    {
        CompletionWeight weight = this;
        return new AnonymousScorerSupplier(this, context, weight);
    }

    private sealed class AnonymousScorerSupplier(CompletionWeight pclass, LeafReaderContext context, CompletionWeight weight) : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            throw new NotSupportedException();
        }

        public override BulkScorer GetBulkScorer()
        {
            LeafReader reader = context.Reader;
            Terms terms;
            NRTSuggester suggester;
            if ((terms = reader.GetTerms(pclass.completionQuery.Field)) == null)
            {
                return null;
            }

            if (terms is CompletionTerms completionTerms)
            {
                if ((suggester = completionTerms.Suggester()) == null)
                {
                    // a segment can have a null suggester
                    // i.e. no FST was built
                    return null;
                }
            }
            else
            {
                throw new ArgumentException(pclass.completionQuery.Field + " is not a SuggestField");
            }

            BitsProducer filter = pclass.completionQuery.Filter;
            IBits filteredDocs = null;
            if (filter != null)
            {
                filteredDocs = filter.GetBits(context);
                if (filteredDocs.GetType() == typeof(IBits.MatchNoBits))
                {
                    return null;
                }
            }

            return new CompletionScorer(weight, suggester, reader, filteredDocs, filter != null, pclass.automaton);
        }

        public override long Cost
        {
            get
            {
                throw new NotSupportedException();
            }
        }
    }

    /// <summary>
    /// This object can be cached
    /// </summary>
    /// <seealso cref="Weight.IsCacheable(LeafReaderContext)"/>
    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return true;
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        // TODO
        return null;
    }
}
