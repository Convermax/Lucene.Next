using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.Similarities.Similarity;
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
public sealed class ExactPhraseMatcher : PhraseMatcher
{
    private class PostingsAndPosition
    {
        private readonly PostingsEnum postings;
        private readonly int offset;
        private int freq, upTo, pos;
        public PostingsAndPosition(PostingsEnum postings, int offset)
        {
            this.postings = postings;
            this.offset = offset;
        }
    }

    private readonly PostingsAndPosition[] postings;
    private readonly DocIdSetIterator approximation;
    private readonly ImpactsDISI impactsApproximation;
    /// <summary>
    /// Expert: Creates ExactPhraseMatcher instance
    /// </summary>
    public ExactPhraseMatcher(PhraseQuery.PostingsAndFreq[] postings, ScoreMode scoreMode, Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer scorer, float matchCost) : base(matchCost)
    {
        DocIdSetIterator approximation = ConjunctionUtils.IntersectIterators(Arrays.Stream(postings).Map(((p) => p.postings)).ToList());
        ImpactsSource impactsSource = MergeImpacts(Arrays.Stream(postings).Map(((p) => p.impacts)).ToArray<ImpactsEnum[]>());
        this.impactsApproximation = new ImpactsDISI(approximation, new MaxScoreCache(impactsSource, scorer));
        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            // TODO: only do this when this is the top-level scoring clause
            // (ScorerSupplier#setTopLevelScoringClause) to save the overhead of wrapping with ImpactsDISI
            // when it would not help
            this.approximation = impactsApproximation;
        }
        else
        {
            this.approximation = approximation;
        }

        IList<PostingsAndPosition> postingsAndPositions = new List();
        foreach (PhraseQuery.PostingsAndFreq posting in postings)
        {
            postingsAndPositions.Add(new PostingsAndPosition(posting.postings, posting.position));
        }

        this.postings = postingsAndPositions.ToArray(new PostingsAndPosition[0]);
    }

    internal override DocIdSetIterator Approximation()
    {
        return approximation;
    }

    internal override ImpactsDISI ImpactsApproximation()
    {
        return impactsApproximation;
    }

    internal override float MaxFreq()
    {
        int minFreq = postings[0].freq;
        for (int i = 1; i < postings.Length; i++)
        {
            minFreq = Math.Min(minFreq, postings[i].freq);
        }

        return minFreq;
    }

    /// <summary>
    /// Advance the given pos enum to the first position on or after {@code target}. Return {@code
    /// false} if the enum was exhausted before reaching {@code target} and {@code true} otherwise.
    /// </summary>
    private static bool AdvancePosition(PostingsAndPosition posting, int target)
    {
        while (posting.pos < target)
        {
            if (posting.upTo == posting.freq)
            {
                return false;
            }
            else
            {
                posting.pos = posting.postings.NextPosition();
                posting.upTo += 1;
            }
        }

        return true;
    }

    public override void Reset()
    {
        foreach (PostingsAndPosition posting in postings)
        {
            posting.freq = posting.postings.Freq();
            posting.pos = -1;
            posting.upTo = 0;
        }
    }

    public override bool NextMatch()
    {
        PostingsAndPosition lead = postings[0];
        if (lead.upTo < lead.freq)
        {
            lead.pos = lead.postings.NextPosition();
            lead.upTo += 1;
        }
        else
        {
            return false;
        }

        advanceHead:
            while (true)
            {
                int phrasePos = lead.pos - lead.offset;
                for (int j = 1; j < postings.Length; ++j)
                {
                    PostingsAndPosition posting = postings[j];
                    int expectedPos = phrasePos + posting.offset;
                    // advance up to the same position as the lead
                    if (AdvancePosition(posting, expectedPos) == false)
                    {
                        break;
                    }

                    if (posting.pos != expectedPos)
                    {
                        // we advanced too far
                        if (AdvancePosition(lead, posting.pos - posting.offset + lead.offset))
                        {
                            continue;
                        }
                        else
                        {
                            break;
                        }
                    }
                }

                return true;
            }

        return false;
    }

    internal override float SloppyWeight()
    {
        return 1;
    }

    public override int StartPosition()
    {
        return postings[0].pos;
    }

    public override int EndPosition()
    {
        return postings[postings.Length - 1].pos;
    }

    public override int StartOffset()
    {
        return postings[0].postings.StartOffset();
    }

    public override int EndOffset()
    {
        return postings[postings.Length - 1].postings.EndOffset();
    }

    /// <summary>
    /// Merge impacts for multiple terms of an exact phrase.
    /// </summary>
    internal static ImpactsSource MergeImpacts(ImpactsEnum[] impactsEnums)
    {
        // Iteration of block boundaries uses the impacts enum with the lower cost.
        // This is consistent with BlockMaxConjunctionScorer.
        int tmpLeadIndex = -1;
        for (int i = 0; i < impactsEnums.Length; ++i)
        {
            if (tmpLeadIndex == -1 || impactsEnums[i].Cost() < impactsEnums[tmpLeadIndex].Cost())
            {
                tmpLeadIndex = i;
            }
        }

        int leadIndex = tmpLeadIndex;
        return new AnonymousImpactsSource(impactsEnums, leadIndex);
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue
    {
        protected bool LessThan(SubIterator a, SubIterator b)
        {
            return a.current.freq < b.current.freq;
        }
    }

    private sealed class AnonymousImpacts : Impacts
    {
        public override int NumLevels()
        {
            // Delegate to the lead
            return lead.NumLevels();
        }

        public override int GetDocIdUpTo(int level)
        {
            // Delegate to the lead
            return lead.GetDocIdUpTo(level);
        }

        /// <summary>
        /// Return the minimum level whose impacts are valid up to {@code docIdUpTo}, or {@code -1}
        /// if there is no such level.
        /// </summary>
        private int GetLevel(Impacts impacts, int docIdUpTo)
        {
            for (int level = 0, numLevels = impacts.NumLevels(); level < numLevels; ++level)
            {
                if (impacts.GetDocIdUpTo(level) >= docIdUpTo)
                {
                    return level;
                }
            }

            return -1;
        }

        public override IList<Org.Apache.Lucene.Index.Impact> GetImpacts(int level)
        {
            int docIdUpTo = GetDocIdUpTo(level);
            PriorityQueue<SubIterator> pq = new AnonymousPriorityQueue(impacts.length);
            bool hasImpacts = false;
            IList<Org.Apache.Lucene.Index.Impact> onlyImpactList = null;
            IList<SubIterator> subIterators = new List(impacts.length);
            for (int i = 0; i < impacts.length; ++i)
            {
                int impactsLevel = GetLevel(impacts[i], docIdUpTo);
                if (impactsLevel == -1)
                {
                    // This instance doesn't have useful impacts, ignore it: this is safe.
                    continue;
                }

                IList<Org.Apache.Lucene.Index.Impact> impactList = impacts[i].GetImpacts(impactsLevel);
                Org.Apache.Lucene.Index.Impact firstImpact = impactList[0];
                if (firstImpact.freq == int.MaxValue && firstImpact.norm == 1L)
                {
                    // Dummy impacts, ignore it too.
                    continue;
                }

                SubIterator subIterator = new SubIterator(impactList);
                subIterators.Add(subIterator);
                if (hasImpacts == false)
                {
                    hasImpacts = true;
                    onlyImpactList = impactList;
                }
                else
                {
                    // there are multiple impacts
                    onlyImpactList = null;
                }
            }

            if (hasImpacts == false)
            {
                return Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1L));
            }
            else if (onlyImpactList != null)
            {
                return onlyImpactList;
            }

            // Idea: merge impacts by freq. The tricky thing is that we need to
            // consider freq values that are not in the impacts too. For
            // instance if the list of impacts is [{freq=2,norm=10}, {freq=4,norm=12}],
            // there might well be a document that has a freq of 2 and a length of 11,
            // which was just not added to the list of impacts because {freq=2,norm=10}
            // is more competitive.
            // We walk impacts in parallel through a PQ ordered by freq. At any time,
            // the competitive impact consists of the lowest freq among all entries of
            // the PQ (the top) and the highest norm (tracked separately).
            pq.AddAll(subIterators);
            IList<Org.Apache.Lucene.Index.Impact> mergedImpacts = new List();
            SubIterator top = pq.Top();
            int currentFreq = top.current.freq;
            long currentNorm = 0;
            foreach (SubIterator it in pq)
            {
                if (Long.CompareUnsigned(it.current.norm, currentNorm) > 0)
                {
                    currentNorm = it.current.norm;
                }
            }

            outer:
                while (true)
                {
                    if (mergedImpacts.Count > 0 && mergedImpacts[mergedImpacts.Count - 1].norm == currentNorm)
                    {
                        mergedImpacts[mergedImpacts.Count - 1].freq = currentFreq;
                    }
                    else
                    {
                        mergedImpacts.Add(new Org.Apache.Lucene.Index.Impact(currentFreq, currentNorm));
                    }

                    do
                    {
                        if (top.Next() == false)
                        {
                            // At least one clause doesn't have any more documents below the current norm,
                            // so we can safely ignore further clauses. The only reason why they have more
                            // impacts is because they cover more documents that we are not interested in.
                            break;
                        }

                        if (Long.CompareUnsigned(top.current.norm, currentNorm) > 0)
                        {
                            currentNorm = top.current.norm;
                        }

                        top = pq.UpdateTop();
                    }
                    while (top.current.freq == currentFreq);
                    currentFreq = top.current.freq;
                }

            return mergedImpacts;
        }
    }

    private sealed class AnonymousImpactsSource : ImpactsSource
    {
        internal class SubIterator
        {
            internal readonly IEnumerator<Org.Apache.Lucene.Index.Impact> iterator;
            internal Org.Apache.Lucene.Index.Impact current;
            internal SubIterator(IList<Org.Apache.Lucene.Index.Impact> impacts)
            {
                this.iterator = impacts.GetEnumerator();
                this.current = iterator.Next();
            }

            internal virtual bool Next()
            {
                if (iterator.HasNext() == false)
                {
                    current = null;
                    return false;
                }
                else
                {
                    current = iterator.Next();
                    return true;
                }
            }
        }

        public Impacts GetImpacts()
        {
            Impacts[] impacts = new Impacts[impactsEnums.length];
            for (int i = 0; i < impactsEnums.length; ++i)
            {
                impacts[i] = impactsEnums[i].GetImpacts();
            }

            Impacts lead = impacts[leadIndex];
            return new AnonymousImpacts();
        }

        public void AdvanceShallow(int target)
        {
            foreach (ImpactsEnum impactsEnum in impactsEnums)
            {
                impactsEnum.AdvanceShallow(target);
            }
        }

        private readonly ImpactsEnum[] impactsEnums;
        private readonly int leadIndex;
        public AnonymousImpactsSource(ImpactsEnum[] impactsEnums, int leadIndex)
        {
            this.impactsEnums = impactsEnums;
            this.leadIndex = leadIndex;
        }
    }
}