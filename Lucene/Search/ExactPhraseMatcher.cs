using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using BlockPostingsEnum = Lucene.Codecs.Lucene104.Lucene104PostingsReader.BlockPostingsEnum;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Expert: Find exact phrases
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class ExactPhraseMatcher : PhraseMatcher
{
    private class PostingsAndPosition
    {
        internal readonly PostingsEnum postings;
        internal readonly int offset;
        internal int freq, upTo, pos;
        public PostingsAndPosition(PostingsEnum postings, int offset)
        {
            this.postings = postings;
            this.offset = offset;
        }
    }

    private readonly PostingsAndPosition[] postings;
    // The postings, if they give their positions all at once. Then those are compared many at a time, where Java takes one step in one list after the other
    private readonly BlockPostingsEnum[] blocks;
    // where the first word of each match is
    private int[] matches = [], positions = [];
    private int matchCount, match;
    private readonly DocIdSetIterator approximation;
    private readonly ImpactsDISI impactsApproximation;
    private bool freqsLoaded;
    /// <summary>
    /// Expert: Creates ExactPhraseMatcher instance
    /// </summary>
    public ExactPhraseMatcher(PhraseQuery.PostingsAndFreq[] postings, ScoreMode scoreMode, Similarity.SimScorer scorer, float matchCost) : base(matchCost)
    {
        DocIdSetIterator approximation = ConjunctionUtils.IntersectIterators(Arrays.Stream(postings).Map((p) => (DocIdSetIterator)p.postings).ToList());
        IImpactsSource impactsSource = MergeImpacts(Arrays.Stream(postings).Map((p) => p.impacts).ToArray());
        this.impactsApproximation = new ImpactsDISI(approximation, new MaxScoreCache(impactsSource, scorer));
        if (scoreMode == ScoreMode.TopScores)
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

        IList<PostingsAndPosition> postingsAndPositions = new List<PostingsAndPosition>();
        foreach (PhraseQuery.PostingsAndFreq posting in postings)
        {
            postingsAndPositions.Add(new PostingsAndPosition(posting.postings, posting.position));
        }

        this.postings = postingsAndPositions.ToArray();
        if (Array.TrueForAll(this.postings, posting => posting.postings is BlockPostingsEnum { HasPositionsOnly: true }))
        {
            blocks = Array.ConvertAll(this.postings, posting => (BlockPostingsEnum)posting.postings);
        }
    }

    internal override DocIdSetIterator Approximation => approximation;

    internal override ImpactsDISI ImpactsApproximation()
    {
        return impactsApproximation;
    }

    internal override float MaxFreq()
    {
        // Load freqs eagerly so maxFreq() can be called before resetPositions() in TopScores
        // mode. PhraseScorer uses this to short-circuit non-competitive documents
        // before paying the cost of resetPositions() + nextMatch().
        if (blocks != null)
        {
            int min = int.MaxValue;
            foreach (BlockPostingsEnum block in blocks)
            {
                min = Math.Min(min, block.Freq);
            }

            return min;
        }

        int minFreq = postings[0].postings.Freq;
        postings[0].freq = minFreq;
        for (int i = 1; i < postings.Length; i++)
        {
            int f = postings[i].postings.Freq;
            postings[i].freq = f;
            minFreq = Math.Min(minFreq, f);
        }

        freqsLoaded = true;
        return minFreq;
    }

    public override void ResetPositions()
    {
        if (blocks != null)
        {
            match = -1;
            FindMatches();
        }
        else if (freqsLoaded)
        {
            // Freqs already loaded by maxFreq(). Only reset position state.
            freqsLoaded = false;
            foreach (PostingsAndPosition posting in postings)
            {
                posting.pos = -1;
                posting.upTo = 0;
            }
        }
        else
        {
            // Freqs not yet loaded. Original single-loop path.
            foreach (PostingsAndPosition posting in postings)
            {
                posting.freq = posting.postings.Freq;
                posting.pos = -1;
                posting.upTo = 0;
            }
        }
    }

    private void FindMatches()
    {
        int count = blocks[0].AllPositions(ref matches);
        for (int i = 1; i < blocks.Length && count > 0; i++)
        {
            blocks[i].AllPositions(ref positions);
            count = Keep(matches.AsSpan(0, count), positions, postings[i].offset - postings[0].offset);
        }

        matchCount = count;
    }

    /// <summary>
    /// Keeps those matches at whose distance there is a position.
    /// </summary>
    private static int Keep(Span<int> matches, int[] positions, int distance)
    {
        ref int all = ref MemoryMarshal.GetArrayDataReference(positions);
        nint at = 0;
        int kept = 0;
        foreach (int match in matches)
        {
            // behind the last position there is a vector of int.MaxValue
            int expected = match + distance;
            while (Unsafe.Add(ref all, at + Vector128<int>.Count - 1) < expected)
            {
                at += Vector128<int>.Count;
            }

            // What the processor cannot foresee is no branch
            bool found = Vector128.EqualsAny(Vector128.LoadUnsafe(ref Unsafe.Add(ref all, at)), Vector128.Create(expected)) & expected != int.MaxValue;
            matches[kept] = match;
            kept += found ? 1 : 0;
        }

        return kept;
    }

    /// <summary>
    /// Advance the given pos enum to the first position on or after <c>target</c>. Return <c>false</c> if the enum was exhausted before reaching <c>target</c> and <c>true</c> otherwise.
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

    public override bool NextMatch()
    {
        if (blocks != null)
        {
            return ++match < matchCount;
        }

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
                    goto breakAdvanceHead;
                }

                if (posting.pos != expectedPos)
                {
                    // we advanced too far
                    if (AdvancePosition(lead, posting.pos - posting.offset + lead.offset))
                    {
                        goto continueAdvanceHead;
                    }
                    else
                    {
                        goto breakAdvanceHead;
                    }
                }
            }

            return true;
        continueAdvanceHead:;
        }

    breakAdvanceHead:;
        return false;
    }

    internal override float SloppyWeight()
    {
        return 1;
    }

    internal override int StartPosition => blocks != null ? matches[match] : postings[0].pos;

    internal override int EndPosition => blocks != null ? matches[match] + postings[^1].offset - postings[0].offset : postings[postings.Length - 1].pos;

    internal override int StartOffset => postings[0].postings.StartOffset;

    internal override int EndOffset => postings[postings.Length - 1].postings.EndOffset;

    /// <summary>
    /// Merge impacts for multiple terms of an exact phrase.
    /// </summary>
    internal static IImpactsSource MergeImpacts(ImpactsEnum[] impactsEnums)
    {
        // Iteration of block boundaries uses the impacts enum with the lower cost.
        // This is consistent with BlockMaxConjunctionScorer.
        int tmpLeadIndex = -1;
        for (int i = 0; i < impactsEnums.Length; ++i)
        {
            if (tmpLeadIndex == -1 || impactsEnums[i].Cost < impactsEnums[tmpLeadIndex].Cost)
            {
                tmpLeadIndex = i;
            }
        }

        int leadIndex = tmpLeadIndex;
        return new AnonymousImpactsSource(impactsEnums, leadIndex);
    }

    private sealed class AnonymousImpacts : Impacts
    {
        private readonly FreqAndNormBuffer mergedImpacts = new FreqAndNormBuffer();
        private readonly Impacts[] impacts;
        private readonly Impacts lead;

        public AnonymousImpacts(Impacts[] impacts, Impacts lead)
        {
            mergedImpacts.GrowNoCopy(1);
            this.impacts = impacts;
            this.lead = lead;
        }

        public override int NumLevels
        {
            get
            {
                // Delegate to the lead
                return lead.NumLevels;
            }
        }

        public override int GetDocIdUpTo(int level)
        {
            // Delegate to the lead
            return lead.GetDocIdUpTo(level);
        }

        /// <summary>
        /// Return the minimum level whose impacts are valid up to <c>docIdUpTo</c>, or <c>-1</c>
        /// if there is no such level.
        /// </summary>
        private int GetLevel(Impacts impacts, int docIdUpTo)
        {
            for (int level = 0, numLevels = impacts.NumLevels; level < numLevels; ++level)
            {
                if (impacts.GetDocIdUpTo(level) >= docIdUpTo)
                {
                    return level;
                }
            }

            return -1;
        }

        public override FreqAndNormBuffer GetImpacts(int level)
        {
            int docIdUpTo = GetDocIdUpTo(level);
            PriorityQueue<SubIterator> pq = PriorityQueue<SubIterator>.UsingComparator(impacts.Length, Comparator.ComparingInt<SubIterator>((si) => si.freq));
            bool hasImpacts = false;
            FreqAndNormBuffer onlyImpactList = null;
            IList<SubIterator> subIterators = new List<SubIterator>(impacts.Length);
            for (int i = 0; i < impacts.Length; ++i)
            {
                int impactsLevel = GetLevel(impacts[i], docIdUpTo);
                if (impactsLevel == -1)
                {
                    // This instance doesn't have useful impacts, ignore it: this is safe.
                    continue;
                }

                FreqAndNormBuffer impactList = impacts[i].GetImpacts(impactsLevel);
                if (impactList.Freqs[0] == int.MaxValue && impactList.Norms[0] == 1L)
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
                mergedImpacts.Freqs[0] = int.MaxValue;
                mergedImpacts.Norms[0] = 1L;
                mergedImpacts.Size = 1;
                return mergedImpacts;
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
            mergedImpacts.Size = 0;
            SubIterator top = pq.Top;
            int currentFreq = top.freq;
            long currentNorm = 0;
            foreach (SubIterator it in pq)
            {
                if (LongUtils.CompareUnsigned(it.norm, currentNorm) > 0)
                {
                    currentNorm = it.norm;
                }
            }

            while (true)
            {
                if (mergedImpacts.Size > 0 && mergedImpacts.Norms[mergedImpacts.Size - 1] == currentNorm)
                {
                    mergedImpacts.Freqs[mergedImpacts.Size - 1] = currentFreq;
                }
                else
                {
                    mergedImpacts.Add(currentFreq, currentNorm);
                }

                do
                {
                    top.Next();
                    if (top.exhausted)
                    {
                        // At least one clause doesn't have any more documents below the current norm,
                        // so we can safely ignore further clauses. The only reason why they have more
                        // impacts is because they cover more documents that we are not interested in.
                        goto outer;
                    }

                    if (LongUtils.CompareUnsigned(top.norm, currentNorm) > 0)
                    {
                        currentNorm = top.norm;
                    }

                    top = pq.UpdateTop();
                }
                while (top.freq == currentFreq);
                currentFreq = top.freq;
            }

        outer:
            return mergedImpacts;
        }
    }

    internal class SubIterator
    {
        internal readonly FreqAndNormBuffer buffer;
        internal int index;
        internal int freq;
        internal long norm;
        internal bool exhausted;
        internal SubIterator(FreqAndNormBuffer buffer)
        {
            this.buffer = buffer;
            this.index = 0;
            Next();
        }

        internal virtual void Next()
        {
            if (index >= buffer.Size)
            {
                exhausted = true;
            }
            else
            {
                freq = buffer.Freqs[index];
                norm = buffer.Norms[index];
                index++;
            }
        }
    }

    private sealed class AnonymousImpactsSource : IImpactsSource
    {
        public Impacts GetImpacts()
        {
            Impacts[] impacts = new Impacts[impactsEnums.Length];
            for (int i = 0; i < impactsEnums.Length; ++i)
            {
                impacts[i] = impactsEnums[i].GetImpacts();
            }

            Impacts lead = impacts[leadIndex];
            return new AnonymousImpacts(impacts, lead);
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
