using Lucene.Codecs.Lucene104;
using Lucene.Index;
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
internal class ScorerUtil
{
    private static readonly Type DEFAULT_IMPACTS_ENUM_CLASS = Lucene104PostingsFormat.GetImpactsEnumImpl();
    private static readonly Type DEFAULT_ACCEPT_DOCS_CLASS = new FixedBitSet(1).AsReadOnlyBits().GetType();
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
        PriorityQueue<long> pq = PriorityQueue.UsingComparator(numScorers - minShouldMatch + 1, Comparator.ReverseOrder());
        costs.ForEach(pq.InsertWithOverflow());
        return StreamSupport.Stream(pq.Spliterator(), false).MapToLong(Number.LongValue()).Sum();
    }

    /// <summary>
    /// Optimize a {@link DocIdSetIterator} for the case when it is likely implemented via an {@link
    /// ImpactsEnum}. This return method only has 2 possible return types, which helps make sure that
    /// calls to {@link DocIdSetIterator#nextDoc()} and {@link DocIdSetIterator#advance(int)} are
    /// bimorphic at most and candidate for inlining.
    /// </summary>
    internal static DocIdSetIterator LikelyImpactsEnum(DocIdSetIterator it)
    {
        if (it.GetType() != DEFAULT_IMPACTS_ENUM_CLASS && it.GetType() != typeof(FilterDocIdSetIterator))
        {
            it = new FilterDocIdSetIterator(it);
        }

        return it;
    }

    /// <summary>
    /// Optimize a {@link Scorable} for the case when it is likely implemented via a {@link
    /// TermScorer}. This return method only has 2 possible return types, which helps make sure that
    /// calls to {@link Scorable#score()} are bimorphic at most and candidate for inlining.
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
    /// Optimize {@link Bits} representing the set of accepted documents for the case when it is likely
    /// implemented as live docs. This helps make calls to {@link Bits#get(int)} inlinable, which
    /// in-turn helps speed up query evaluation. This is especially helpful as inlining will sometimes
    /// enable auto-vectorizing shifts and masks that are done in {@link FixedBitSet#get(int)}.
    /// </summary>
    internal static Bits LikelyLiveDocs(Bits acceptDocs)
    {
        if (acceptDocs == null)
        {
            return acceptDocs;
        }
        else if (acceptDocs.GetType() == DEFAULT_ACCEPT_DOCS_CLASS)
        {
            return acceptDocs;
        }
        else if (acceptDocs is org.apache.lucene.util.SparseLiveDocs || acceptDocs is org.apache.lucene.util.DenseLiveDocs)
        {
            return acceptDocs;
        }
        else
        {
            return new FilterBits(acceptDocs);
        }
    }

    private class FilterBits : Bits
    {
        private readonly Bits @in;
        internal FilterBits(Bits @in)
        {
            this.@in = @in;
        }

        public virtual bool Get(int index)
        {
            return @in[index];
        }

        public virtual int Length()
        {
            return @in.Length();
        }
    }

    /// <summary>
    /// Compute a minimum required score, so that (float) MathUtil.sumUpperBound(minRequiredScore +
    /// maxRemainingScore, numScorers) <  =  minCompetitiveScore.  The  computed  value  may  not  be  the  ///greatest  value  that  meets  this  condition , which  means  that  we  may  fail  to  filter  out  some  docs.  ///However , this  doesn ' t  hurt  correctness , it  just  means  that  these  docs  will  be  filtered  out  ///later , and  the  extra  work  required  to  compute  an  optimal  value  would  unlikely  result  in  a  ///speedup. 
    /// </summary>
    internal static double MinRequiredScore(double maxRemainingScore, float minCompetitiveScore, int numScorers)
    {
        double minRequiredScore = minCompetitiveScore - maxRemainingScore;
        // note: we want the float ulp in order to converge faster, not the double ulp
        double subtraction = Math.Ulp(minCompetitiveScore);
        while (minRequiredScore > 0 && (float)(MathUtil.SumUpperBound(minRequiredScore + maxRemainingScore, numScorers)) >= minCompetitiveScore)
        {
            minRequiredScore -= subtraction;
        }

        return minRequiredScore;
    }

    /// <summary>
    /// Filters competitive hits from the provided {@link DocAndScoreAccBuffer}.
    /// 
    /// <p>This method removes documents from the buffer that cannot possibly have a score competitive
    /// enough to exceed the minimum competitive score, given the maximum remaining score and the
    /// number of scorers.
    /// </summary>
    internal static void FilterCompetitiveHits(DocAndScoreAccBuffer buffer, double maxRemainingScore, float minCompetitiveScore, int numScorers)
    {
        double minRequiredScore = MinRequiredScore(maxRemainingScore, minCompetitiveScore, numScorers);
        if (minRequiredScore <= 0)
        {
            return;
        }

        buffer.size = VectorUtil.FilterByScore(buffer.docs, buffer.scores, minRequiredScore, buffer.size);
    }

    /// <summary>
    /// Apply the provided {@link Scorable} as a required clause on the given {@link
    /// DocAndScoreAccBuffer}. This filters out documents from the buffer that do not match, and adds
    /// the scores of this {@link Scorable} to the scores.
    /// 
    /// <p><b>NOTE</b>: The provided buffer must contain doc IDs in sorted order, with no duplicates.
    /// </summary>
    internal static void ApplyRequiredClause(DocAndScoreAccBuffer buffer, DocIdSetIterator iterator, Scorable scorable)
    {
        int intersectionSize = 0;
        int curDoc = iterator.DocID();
        for (int i = 0; i < buffer.size; ++i)
        {
            int targetDoc = buffer.docs[i];
            if (curDoc < targetDoc)
            {
                curDoc = iterator.Advance(targetDoc);
            }

            if (curDoc == targetDoc)
            {
                buffer.docs[intersectionSize] = targetDoc;
                buffer.scores[intersectionSize] = buffer.scores[i] + scorable.Score();
                intersectionSize++;
            }
        }

        buffer.size = intersectionSize;
    }

    /// <summary>
    /// Apply the provided {@link Scorable} as an optional clause on the given {@link
    /// DocAndScoreAccBuffer}. This adds the scores of this {@link Scorer} to the existing scores.
    /// 
    /// <p><b>NOTE</b>: The provided buffer must contain doc IDs in sorted order, with no duplicates.
    /// </summary>
    internal static void ApplyOptionalClause(DocAndScoreAccBuffer buffer, DocIdSetIterator iterator, Scorable scorable)
    {
        int curDoc = iterator.DocID();
        for (int i = 0; i < buffer.size; ++i)
        {
            int targetDoc = buffer.docs[i];
            if (curDoc < targetDoc)
            {
                curDoc = iterator.Advance(targetDoc);
            }

            if (curDoc == targetDoc)
            {
                buffer.scores[i] += scorable.Score();
            }
        }
    }
}