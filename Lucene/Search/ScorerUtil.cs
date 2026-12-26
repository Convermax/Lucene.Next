using Lucene.Codecs.Lucene104;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Util class for Scorer related methods
/// </summary>
internal class ScorerUtil
{
    private static readonly Type DefaultImpactsEnumClass = Lucene104PostingsFormat.ImpactsEnumImpl;
    private static readonly Type DefaultAcceptDocsClass = new FixedBitSet(1).AsReadOnlyBits().GetType();
    internal static long CostWithMinShouldMatch(LongStream costs, int numScorers, int minShouldMatch)
    {
        // the idea here is the following: a boolean query c1,c2,...cn with minShouldMatch=m
        // could be rewritten to:
        // (c1 AND (c2..cn|msm=m-1)) OR (!c1 AND (c2..cn|msm=m))
        // if we assume that clauses come in ascending cost, then
        // the cost of the first part is the cost of c1 (because the cost of a conjunction is
        // the cost of the least costly clause)
        // the cost of the second part is the cost of finding m matches among the c2...cn
        // remaining clauses
        // since it is a disjunction overall, the total cost is the sum of the costs of these
        // two parts
        // If we recurse infinitely, we find out that the cost of a msm query is the sum of the
        // costs of the num_scorers - minShouldMatch + 1 least costly scorers
        PriorityQueue<long> pq = PriorityQueue<long>.UsingComparator(numScorers - minShouldMatch + 1, Comparator.ReverseOrder<long>());
        costs.ForEach(v => pq.InsertWithOverflow(v));
        return StreamSupport.Stream(pq.Spliterator(), false).MapToLong(v => v).Sum();
    }

    /// <summary>
    /// Optimize a <see cref="DocIdSetIterator"/> for the case when it is likely implemented via an <see cref="Lucene.Index.ImpactsEnum"/>. This return method only has 2 possible return types, which helps make sure that
    /// calls to <see cref="DocIdSetIterator.NextDoc()"/> and <see cref="DocIdSetIterator.Advance(int)"/> are
    /// bimorphic at most and candidate for inlining.
    /// </summary>
    internal static DocIdSetIterator LikelyImpactsEnum(DocIdSetIterator it)
    {
        if (it.GetType() != DefaultImpactsEnumClass && it.GetType() != typeof(FilterDocIdSetIterator))
        {
            it = new FilterDocIdSetIterator(it);
        }

        return it;
    }

    /// <summary>
    /// Optimize a <see cref="Scorable"/> for the case when it is likely implemented via a <see cref="TermScorer"/>. This return method only has 2 possible return types, which helps make sure that
    /// calls to <see cref="Scorable.Score()"/> are bimorphic at most and candidate for inlining.
    /// </summary>
    internal static Scorable LikelyTermScorer(Scorable scorable)
    {
        if (scorable.GetType() != typeof(TermScorer) && scorable.GetType() != typeof(FilterScorable))
        {
            scorable = new FilterScorable(scorable);
        }

        return scorable;
    }

    /// <summary>
    /// Optimize <see cref="IBits"/> representing the set of accepted documents for the case when it is likely
    /// implemented as live docs. This helps make calls to <c>Bits.Get(int)</c> inlinable, which
    /// in-turn helps speed up query evaluation. This is especially helpful as inlining will sometimes
    /// enable auto-vectorizing shifts and masks that are done in <c>FixedBitSet.Get(int)</c>.
    /// </summary>
    internal static IBits LikelyLiveDocs(IBits acceptDocs)
    {
        if (acceptDocs == null)
        {
            return acceptDocs;
        }
        else if (acceptDocs.GetType() == DefaultAcceptDocsClass)
        {
            return acceptDocs;
        }
        else if (acceptDocs is SparseLiveDocs || acceptDocs is DenseLiveDocs)
        {
            return acceptDocs;
        }
        else
        {
            return new FilterBits(acceptDocs);
        }
    }

    private class FilterBits : IBits
    {
        private readonly IBits @in;
        internal FilterBits(IBits @in)
        {
            this.@in = @in;
        }

        public virtual bool Get(int index)
        {
            return @in[index];
        }

        public virtual int Length => @in.Length;
    }

    /// <summary>
    /// Compute a minimum required score, so that (float) MathUtil.sumUpperBound(minRequiredScore +
    /// maxRemainingScore, numScorers) &lt;= minCompetitiveScore. The computed value may not be the
    /// greatest value that meets this condition, which means that we may fail to filter out some docs.
    /// However, this doesn't hurt correctness, it just means that these docs will be filtered out
    /// later, and the extra work required to compute an optimal value would unlikely result in a
    /// speedup.
    /// </summary>
    internal static double MinRequiredScore(double maxRemainingScore, float minCompetitiveScore, int numScorers)
    {
        double minRequiredScore = minCompetitiveScore - maxRemainingScore;
        // note: we want the float ulp in order to converge faster, not the double ulp
        double subtraction = MathUtils.Ulp(minCompetitiveScore);
        while (minRequiredScore > 0 && (float)MathUtil.SumUpperBound(minRequiredScore + maxRemainingScore, numScorers) >= minCompetitiveScore)
        {
            minRequiredScore -= subtraction;
        }

        return minRequiredScore;
    }

    /// <summary>
    /// <para>
    /// Filters competitive hits from the provided <see cref="DocAndScoreAccBuffer"/>.
    /// </para>
    /// <para>
    /// This method removes documents from the buffer that cannot possibly have a score competitive
    /// enough to exceed the minimum competitive score, given the maximum remaining score and the
    /// number of scorers.
    /// </para>
    /// </summary>
    internal static void FilterCompetitiveHits(DocAndScoreAccBuffer buffer, double maxRemainingScore, float minCompetitiveScore, int numScorers)
    {
        double minRequiredScore = MinRequiredScore(maxRemainingScore, minCompetitiveScore, numScorers);
        if (minRequiredScore <= 0)
        {
            return;
        }

        buffer.Size = VectorUtil.FilterByScore(buffer.Docs, buffer.Scores, minRequiredScore, buffer.Size);
    }

    /// <summary>
    /// <para>
    /// Apply the provided <see cref="Scorable"/> as a required clause on the given <see cref="DocAndScoreAccBuffer"/>. This filters out documents from the buffer that do not match, and adds
    /// the scores of this <see cref="Scorable"/> to the scores.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The provided buffer must contain doc IDs in sorted order, with no duplicates.
    /// </para>
    /// </summary>
    internal static void ApplyRequiredClause(DocAndScoreAccBuffer buffer, DocIdSetIterator iterator, Scorable scorable)
    {
        if (scorable is TermScorer term && term.CanAddScores(iterator))
        {
            term.AddScores(buffer, true);
            return;
        }

        int intersectionSize = 0;
        int curDoc = iterator.DocID;
        for (int i = 0; i < buffer.Size; ++i)
        {
            int targetDoc = buffer.Docs[i];
            if (curDoc < targetDoc)
            {
                curDoc = iterator.Advance(targetDoc);
            }

            if (curDoc == targetDoc)
            {
                buffer.Docs[intersectionSize] = targetDoc;
                buffer.Scores[intersectionSize] = buffer.Scores[i] + scorable.Score();
                intersectionSize++;
            }
        }

        buffer.Size = intersectionSize;
    }

    /// <summary>
    /// <para>
    /// Apply the provided <see cref="Scorable"/> as an optional clause on the given <see cref="DocAndScoreAccBuffer"/>. This adds the scores of this <see cref="Scorer"/> to the existing scores.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The provided buffer must contain doc IDs in sorted order, with no duplicates.
    /// </para>
    /// </summary>
    internal static void ApplyOptionalClause(DocAndScoreAccBuffer buffer, DocIdSetIterator iterator, Scorable scorable)
    {
        if (scorable is TermScorer term && term.CanAddScores(iterator))
        {
            term.AddScores(buffer, false);
            return;
        }

        int curDoc = iterator.DocID;
        for (int i = 0; i < buffer.Size; ++i)
        {
            int targetDoc = buffer.Docs[i];
            if (curDoc < targetDoc)
            {
                curDoc = iterator.Advance(targetDoc);
            }

            if (curDoc == targetDoc)
            {
                buffer.Scores[i] += scorable.Score();
            }
        }
    }
}
