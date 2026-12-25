using Lucene.Search.Similarities;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Find all slop-valid position-combinations (matches) encountered while traversing/hopping the
/// PhrasePositions. <br/>
/// The sloppy frequency contribution of a match depends on the distance: <br/>
/// - highest freq for distance=0 (exact match). <br/>
/// - freq gets lower as distance gets higher. <br/>
/// Example: for query "a b"~2, a document "x a b a y" can be matched twice: once for "a b"
/// (distance=0), and once for "b a" (distance=2). <br/>
/// Possibly not all valid combinations are encountered, because for efficiency we always propagate
/// the least PhrasePosition. This allows to base on PriorityQueue and move forward faster. As
/// result, for example, document "a b c b a" would score differently for queries "a b c"~4 and "c b
/// a"~4, although they really are equivalent. Similarly, for doc "a b c b a f g", query "c b"~2
/// would get same score as "g f"~2, although "c b"~2 could be matched twice. We may want to fix this
/// in the future (currently not, for performance reasons).
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class SloppyPhraseMatcher : PhraseMatcher
{
    private readonly PhrasePositions[] phrasePositions;
    private readonly int slop;
    private readonly int numPostings;
    // for advancing min position
    private readonly PriorityQueue<PhrasePositions> pq;
    private readonly bool captureLeadMatch;
    private readonly DocIdSetIterator approximation;
    private readonly ImpactsDISI impactsApproximation;
    // current largest phrase position
    private int end;
    private int leadPosition;
    private int leadOffset;
    private int leadEndOffset;
    private int leadOrd;
    private bool hasRpts; // flag indicating that there are repetitions (as checked in first candidate doc)
    // flag to only check for repetitions in first candidate doc
    private bool checkedRpts;
    //
    private bool hasMultiTermRpts;
    private PhrasePositions[][] rptGroups; // in each group are PPs that repeats each other (i.e. same term), sorted by
    // (query) offset
    // temporary stack for switching colliding repeating pps
    private PhrasePositions[] rptStack;
    private bool positioned;
    private int matchLength;
    private bool freqsLoaded;
    public SloppyPhraseMatcher(PhraseQuery.PostingsAndFreq[] postings, int slop, ScoreMode scoreMode, Similarity.SimScorer scorer, float matchCost, bool captureLeadMatch) : base(matchCost)
    {
        this.slop = slop;
        this.numPostings = postings.Length;
        this.captureLeadMatch = captureLeadMatch;
        pq = PriorityQueue<PhrasePositions>.UsingLessThan<PhrasePositions>(postings.Length, (pp1, pp2) =>
        {
            if (pp1.position == pp2.position)
                // same doc and pp.position, so decide by actual term positions.
                // rely on: pp.position == tp.position - offset.
                if (pp1.offset == pp2.offset)
                {
                    return pp1.ord < pp2.ord;
                }
                else
                {
                    return pp1.offset < pp2.offset;
                }
            else
            {
                return pp1.position < pp2.position;
            }
        });
        phrasePositions = new PhrasePositions[postings.Length];
        for (int i = 0; i < postings.Length; ++i)
        {
            phrasePositions[i] = new PhrasePositions(postings[i].postings, postings[i].position, i, postings[i].terms);
        }

        approximation = ConjunctionUtils.IntersectIterators(Arrays.Stream(postings).Map((p) => (DocIdSetIterator)p.postings).ToList());
        // What would be a good upper bound of the sloppy frequency? A sum of the
        // sub frequencies would be correct, but it is usually so much higher than
        // the actual sloppy frequency that it doesn't help skip irrelevant
        // documents. As a consequence for now, sloppy phrase queries use dummy
        // impacts:
        IImpactsSource impactsSource = new AnonymousImpactsSource();
        impactsApproximation = new ImpactsDISI(approximation, new MaxScoreCache(impactsSource, scorer));
    }

    private sealed class AnonymousImpacts : Impacts
    {
        private readonly FreqAndNormBuffer impactBuffer = new FreqAndNormBuffer();
        internal AnonymousImpacts()
        {
            impactBuffer.Add(int.MaxValue, 1);
        }

        public override int NumLevels => 1;

        public override FreqAndNormBuffer GetImpacts(int level)
        {
            return impactBuffer;
        }

        public override int GetDocIdUpTo(int level)
        {
            return DocIdSetIterator.NoMoreDocs;
        }
    }

    private sealed class AnonymousImpactsSource : IImpactsSource
    {
        public Impacts GetImpacts()
        {
            return new AnonymousImpacts();
        }

        public void AdvanceShallow(int target)
        {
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
        // before paying the cost of resetPositions() + initPhrasePositions().
        float maxFreq = 0;
        foreach (PhrasePositions phrasePosition in phrasePositions)
        {
            phrasePosition.freq = phrasePosition.postings.Freq;
            maxFreq += phrasePosition.freq;
        }

        freqsLoaded = true;
        return maxFreq;
    }

    public override void ResetPositions()
    {
        if (freqsLoaded)
        {
            // Freqs already loaded by maxFreq().
            freqsLoaded = false;
        }
        else
        {
            // Freqs not yet loaded. Load them now.
            foreach (PhrasePositions phrasePosition in phrasePositions)
            {
                phrasePosition.freq = phrasePosition.postings.Freq;
            }
        }

        this.positioned = InitPhrasePositions();
        this.matchLength = int.MaxValue;
        this.leadPosition = int.MaxValue;
    }

    internal override float SloppyWeight()
    {
        return 1F / (1F + matchLength);
    }

    public override bool NextMatch()
    {
        if (!positioned)
        {
            return false;
        }

        PhrasePositions pp = pq.Pop();
        // if the pq is not full, then positioned == false
        if (Asserts.Enabled && !(pp != null))
            throw new InvalidOperationException("pp!=null");
        CaptureLead(pp);
        matchLength = end - pp.position;
        int next = pq.Top.position;
        while (AdvancePP(pp))
        {
            if (hasRpts && !AdvanceRpts(pp))
            {
                // pps exhausted
                break;
            }

            if (pp.position > next)
            {
                // done minimizing current match-length
                pq.Add(pp);
                if (matchLength <= slop)
                {
                    return true;
                }

                pp = pq.Pop();
                next = pq.Top.position;
                // if the pq is not full, then positioned == false
                if (Asserts.Enabled && !(pp != null))
                    throw new InvalidOperationException("pp!=null");
                matchLength = end - pp.position;
            }
            else
            {
                int matchLength2 = end - pp.position;
                if (matchLength2 < matchLength)
                {
                    matchLength = matchLength2;
                }
            }

            CaptureLead(pp);
        }

        positioned = false;
        return matchLength <= slop;
    }

    private void CaptureLead(PhrasePositions pp)
    {
        if (captureLeadMatch == false)
        {
            return;
        }

        leadOrd = pp.ord;
        leadPosition = pp.position + pp.offset;
        leadOffset = pp.postings.StartOffset;
        leadEndOffset = pp.postings.EndOffset;
    }

    internal override int StartPosition
    {
        get
        {
            // when a match is detected, the top postings is advanced until it has moved
            // beyond its successor, to ensure that the match is of minimal width.  This
            // means that we need to record the lead position before it is advanced.
            // However, the priority queue doesn't guarantee that the top postings is in fact the
            // earliest in the list, so we need to cycle through all terms to check.
            // this is slow, but Matches is slow anyway...
            int leadPosition = this.leadPosition;
            foreach (PhrasePositions pp in phrasePositions)
            {
                leadPosition = Math.Min(leadPosition, pp.position + pp.offset);
            }

            return leadPosition;
        }
    }

    internal override int EndPosition
    {
        get
        {
            int endPosition = leadPosition;
            foreach (PhrasePositions pp in phrasePositions)
            {
                if (pp.ord != leadOrd)
                {
                    endPosition = Math.Max(endPosition, pp.position + pp.offset);
                }
            }

            return endPosition;
        }
    }

    internal override int StartOffset
    {
        get
        {
            // when a match is detected, the top postings is advanced until it has moved
            // beyond its successor, to ensure that the match is of minimal width.  This
            // means that we need to record the lead offset before it is advanced.
            // However, the priority queue doesn't guarantee that the top postings is in fact the
            // earliest in the list, so we need to cycle through all terms to check
            // this is slow, but Matches is slow anyway...
            int leadOffset = this.leadOffset;
            foreach (PhrasePositions pp in phrasePositions)
            {
                leadOffset = Math.Min(leadOffset, pp.postings.StartOffset);
            }

            return leadOffset;
        }
    }

    internal override int EndOffset
    {
        get
        {
            int endOffset = leadEndOffset;
            foreach (PhrasePositions pp in phrasePositions)
            {
                if (pp.ord != leadOrd)
                {
                    endOffset = Math.Max(endOffset, pp.postings.EndOffset);
                }
            }

            return endOffset;
        }
    }

    /// <summary>
    /// advance a PhrasePosition and update 'end', return false if exhausted
    /// </summary>
    private bool AdvancePP(PhrasePositions pp)
    {
        if (!pp.NextPosition())
        {
            return false;
        }

        if (pp.position > end)
        {
            end = pp.position;
        }

        return true;
    }

    /// <summary>
    /// pp was just advanced. If that caused a repeater collision, resolve by advancing the lesser of
    /// the two colliding pps. Note that there can only be one collision, as by the initialization
    /// there were no collisions before pp was advanced.
    /// </summary>
    private bool AdvanceRpts(PhrasePositions pp)
    {
        if (pp.rptGroup < 0)
        {
            // not a repeater
            return true;
        }

        PhrasePositions[] rg = rptGroups[pp.rptGroup];
        // for re-queuing after collisions are resolved
        FixedBitSet bits = new FixedBitSet(rg.Length);
        int k0 = pp.rptInd;
        int k;
        while ((k = Collide(pp)) >= 0)
        {
            // always advance the lesser of the (only) two colliding pps
            pp = Lesser(pp, rg[k]);
            if (!AdvancePP(pp))
            {
                // exhausted
                return false;
            }

            if (k != k0)
            {
                // careful: mark only those currently in the queue
                bits = FixedBitSet.EnsureCapacity(bits, k);
                // mark that pp2 need to be re-queued
                bits.Set(k);
            }
        }

        // collisions resolved, now re-queue
        // empty (partially) the queue until seeing all pps advanced for resolving collisions
        int n = 0;
        // TODO would be good if we can avoid calling cardinality() in each iteration!
        // largest bit we set
        int numBits = bits.Length;
        while (bits.Cardinality() > 0)
        {
            PhrasePositions pp2 = pq.Pop();
            rptStack[n++] = pp2;
            // Ahead of Java: #13520, only of the same group: another one has the same indexes, and the one that
            // was advanced would stay in the queue in a wrong place
            if (pp2.rptGroup == pp.rptGroup && pp2.rptInd < numBits && bits[pp2.rptInd])
            {
                bits.Clear(pp2.rptInd);
            }
        }

        // add back to queue
        for (int i = n - 1; i >= 0; i--)
        {
            pq.Add(rptStack[i]);
        }

        return true;
    }

    /// <summary>
    /// compare two pps, but only by position and offset
    /// </summary>
    private PhrasePositions Lesser(PhrasePositions pp, PhrasePositions pp2)
    {
        if (pp.position < pp2.position || (pp.position == pp2.position && pp.offset < pp2.offset))
        {
            return pp;
        }

        return pp2;
    }

    /// <summary>
    /// index of a pp2 colliding with pp, or -1 if none
    /// </summary>
    private int Collide(PhrasePositions pp)
    {
        int tpPos = TpPos(pp);
        PhrasePositions[] rg = rptGroups[pp.rptGroup];
        foreach (PhrasePositions pp2 in rg)
        {
            if (pp2 != pp && TpPos(pp2) == tpPos)
            {
                return pp2.rptInd;
            }
        }

        return -1;
    }

    /// <summary>
    /// Initialize PhrasePositions in place. A one time initialization for this scorer (on first doc
    /// matching all terms):
    ///
    /// <list type="bullet">
    /// <item><description>Check if there are repetitions</description></item>
    /// <item><description>If there are, find groups of repetitions.</description></item>
    /// </list>
    ///
    /// Examples:
    ///
    /// <list type="number">
    /// <item><description>no repetitions: <b>"ho my"~2</b></description></item>
    /// <item><description>repetitions: <b>"ho my my"~2</b></description></item>
    /// <item><description>repetitions: <b>"my ho my"~2</b></description></item>
    /// </list>
    /// </summary>
    /// <returns>false if PPs are exhausted (and so current doc will not be a match)</returns>
    private bool InitPhrasePositions()
    {
        end = int.MinValue;
        if (!checkedRpts)
        {
            return InitFirstTime();
        }

        if (!hasRpts)
        {
            InitSimple();
            // PPs available
            return true;
        }

        return InitComplex();
    }

    /// <summary>
    /// no repeats: simplest case, and most common. It is important to keep this piece of the code
    /// simple and efficient
    /// </summary>
    private void InitSimple()
    {
        // System.err.println("initSimple: doc: "+min.doc);
        pq.Clear();
        // position pps and build queue from list
        foreach (PhrasePositions pp in phrasePositions)
        {
            pp.FirstPosition();
            if (pp.position > end)
            {
                end = pp.position;
            }

            pq.Add(pp);
        }
    }

    /// <summary>
    /// with repeats: not so simple.
    /// </summary>
    private bool InitComplex()
    {
        // System.err.println("initComplex: doc: "+min.doc);
        PlaceFirstPositions();
        if (!AdvanceRepeatGroups())
        {
            // PPs exhausted
            return false;
        }

        FillQueue();
        // PPs available
        return true;
    }

    /// <summary>
    /// move all PPs to their first position
    /// </summary>
    private void PlaceFirstPositions()
    {
        foreach (PhrasePositions pp in phrasePositions)
        {
            pp.FirstPosition();
        }
    }

    /// <summary>
    /// Fill the queue (all pps are already placed
    /// </summary>
    private void FillQueue()
    {
        pq.Clear();
        foreach (PhrasePositions pp in phrasePositions)
        {
            // iterate cyclic list: done once handled max
            if (pp.position > end)
            {
                end = pp.position;
            }

            pq.Add(pp);
        }
    }

    /// <summary>
    /// <para>
    /// At initialization (each doc), each repetition group is sorted by (query) offset. This provides
    /// the start condition: no collisions.
    /// </para>
    /// <para>
    /// Case 1: no multi-term repeats<br/>
    /// It is sufficient to advance each pp in the group by one less than its group index. So lesser pp
    /// is not advanced, 2nd one advance once, 3rd one advanced twice, etc.
    /// </para>
    /// <para>
    /// Case 2: multi-term repeats<br/>
    /// </para>
    /// </summary>
    /// <returns>false if PPs are exhausted.</returns>
    private bool AdvanceRepeatGroups()
    {
        foreach (PhrasePositions[] rg in rptGroups)
        {
            if (hasMultiTermRpts)
            {
                // more involved, some may not collide
                int incr;
                for (int i = 0; i < rg.Length; i += incr)
                {
                    incr = 1;
                    PhrasePositions pp = rg[i];
                    int k;
                    while ((k = Collide(pp)) >= 0)
                    {
                        PhrasePositions pp2 = Lesser(pp, rg[k]);
                        if (!AdvancePP(pp2))
                        {
                            // at initialization always advance pp with higher offset
                            // exhausted
                            return false;
                        }

                        if (pp2.rptInd < i)
                        {
                            // should not happen?
                            incr = 0;
                            break;
                        }
                    }
                }
            }
            else
            {
                // simpler, we know exactly how much to advance
                for (int j = 1; j < rg.Length; j++)
                {
                    for (int k = 0; k < j; k++)
                    {
                        if (!rg[j].NextPosition())
                        {
                            // PPs exhausted
                            return false;
                        }
                    }
                }
            }
        }

        // PPs available
        return true;
    }

    /// <summary>
    /// <para>
    /// initialize with checking for repeats. Heavy work, but done only for the first candidate doc.
    /// </para>
    /// <para>
    /// If there are repetitions, check if multi-term postings (MTP) are involved.
    /// </para>
    /// <para>
    /// Without MTP, once PPs are placed in the first candidate doc, repeats (and groups) are
    /// visible.<br/>
    /// With MTP, a more complex check is needed, up-front, as there may be "hidden collisions".<br/>
    /// For example P1 has {A,B}, P1 has {B,C}, and the first doc is: "A C B". At start, P1 would point
    /// to "A", p2 to "C", and it will not be identified that P1 and P2 are repetitions of each other.
    /// </para>
    /// <para>
    /// The more complex initialization has two parts:<br/>
    /// (1) identification of repetition groups.<br/>
    /// (2) advancing repeat groups at the start of the doc.<br/>
    /// For (1), a possible solution is to just create a single repetition group, made of all repeating
    /// pps. But this would slow down the check for collisions, as all pps would need to be checked.
    /// Instead, we compute "connected regions" on the bipartite graph of postings and terms.
    /// </para>
    /// </summary>
    private bool InitFirstTime()
    {
        // System.err.println("initFirstTime: doc: "+min.doc);
        checkedRpts = true;
        PlaceFirstPositions();
        LinkedHashMap<Term, int> rptTerms = RepeatingTerms();
        hasRpts = !rptTerms.IsEmpty();
        if (hasRpts)
        {
            // needed with repetitions
            rptStack = new PhrasePositions[numPostings];
            List<List<PhrasePositions>> rgs = GatherRptGroups(rptTerms);
            SortRptGroups(rgs);
            if (!AdvanceRepeatGroups())
            {
                // PPs exhausted
                return false;
            }
        }

        FillQueue();
        // PPs available
        return true;
    }

    /// <summary>
    /// sort each repetition group by (query) offset. Done only once (at first doc) and allows to
    /// initialize faster for each doc.
    /// </summary>
    private void SortRptGroups(List<List<PhrasePositions>> rgs)
    {
        rptGroups = new PhrasePositions[rgs.Count][];
        IComparer<PhrasePositions> cmprtr = Comparator.ComparingInt<PhrasePositions>((pp) => pp.offset);
        for (int i = 0; i < rptGroups.Length; i++)
        {
            PhrasePositions[] rg = rgs[i].ToArray();
            Arrays.Sort(rg, cmprtr);
            rptGroups[i] = rg;
            for (int j = 0; j < rg.Length; j++)
            {
                // we use this index for efficient re-queuing
                rg[j].rptInd = j;
            }
        }
    }

    /// <summary>
    /// Detect repetition groups. Done once - for first doc
    /// </summary>
    private List<List<PhrasePositions>> GatherRptGroups(LinkedHashMap<Term, int> rptTerms)
    {
        PhrasePositions[] rpp = RepeatingPPs(rptTerms);
        List<List<PhrasePositions>> res = new List<List<PhrasePositions>>();
        if (!hasMultiTermRpts)
        {
            // simpler - no multi-terms - can base on positions in first doc
            for (int i = 0; i < rpp.Length; i++)
            {
                PhrasePositions pp = rpp[i];
                // already marked as a repetition
                if (pp.rptGroup >= 0)
                    continue;
                int tpPos = TpPos(pp);
                for (int j = i + 1; j < rpp.Length; j++)
                {
                    PhrasePositions pp2 = rpp[j];
                    if (pp2.rptGroup >= 0 || pp2.offset == pp.offset || TpPos(pp2) != tpPos)
                    {
                        // not a repetition
                        continue;
                    }

                    // a repetition
                    int g = pp.rptGroup;
                    if (g < 0)
                    {
                        g = res.Count;
                        pp.rptGroup = g;
                        List<PhrasePositions> rl = new List<PhrasePositions>(2);
                        rl.Add(pp);
                        res.Add(rl);
                    }

                    pp2.rptGroup = g;
                    res[g].Add(pp2);
                }
            }
        }
        else
        {
            // more involved - has multi-terms
            List<HashSet<PhrasePositions>> tmp = new List<HashSet<PhrasePositions>>();
            List<FixedBitSet> bb = PpTermsBitSets(rpp, rptTerms);
            UnionTermGroups(bb);
            Dictionary<Term, int> tg = TermGroups(rptTerms, bb);
            int numDistinctGroupIds = new IntHashSet(tg.Values()).Count;
            for (int i = 0; i < numDistinctGroupIds; i++)
            {
                tmp.Add(new HashSet<PhrasePositions>());
            }

            foreach (PhrasePositions pp in rpp)
            {
                foreach (Term t in pp.terms)
                {
                    if (rptTerms.ContainsKey(t))
                    {
                        int g = tg[t];
                        tmp[g].Add(pp);
                        if (Asserts.Enabled && !(pp.rptGroup == -1 || pp.rptGroup == g))
                            throw new InvalidOperationException("pp.rptGroup==-1||pp.rptGroup==g");
                        pp.rptGroup = g;
                    }
                }
            }

            foreach (HashSet<PhrasePositions> hs in tmp)
            {
                res.Add(new List<PhrasePositions>(hs));
            }
        }

        return res;
    }

    /// <summary>
    /// Actual position in doc of a PhrasePosition, relies on that position = tpPos - offset
    /// </summary>
    private int TpPos(PhrasePositions pp)
    {
        return pp.position + pp.offset;
    }

    /// <summary>
    /// find repeating terms and assign them ordinal values
    /// </summary>
    private LinkedHashMap<Term, int> RepeatingTerms()
    {
        LinkedHashMap<Term, int> tord = new LinkedHashMap<Term, int>();
        Dictionary<Term, int> tcnt = new Dictionary<Term, int>();
        foreach (PhrasePositions pp in phrasePositions)
        {
            foreach (Term t in pp.terms)
            {
                int? cnt = tcnt.Compute(t, (_, old) => old == null ? 1 : 1 + old);
                if (cnt == 2)
                {
                    tord.Put(t, tord.Count);
                }
            }
        }

        return tord;
    }

    /// <summary>
    /// find repeating pps, and for each, if has multi-terms, update this.hasMultiTermRpts
    /// </summary>
    private PhrasePositions[] RepeatingPPs(Dictionary<Term, int> rptTerms)
    {
        List<PhrasePositions> rp = new List<PhrasePositions>();
        foreach (PhrasePositions pp in phrasePositions)
        {
            foreach (Term t in pp.terms)
            {
                if (rptTerms.ContainsKey(t))
                {
                    rp.Add(pp);
                    hasMultiTermRpts |= (pp.terms.Length > 1);
                    break;
                }
            }
        }

        return rp.ToArray();
    }

    /// <summary>
    /// bit-sets - for each repeating pp, for each of its repeating terms, the term ordinal values is
    /// set
    /// </summary>
    private List<FixedBitSet> PpTermsBitSets(PhrasePositions[] rpp, Dictionary<Term, int> tord)
    {
        List<FixedBitSet> bb = new List<FixedBitSet>(rpp.Length);
        foreach (PhrasePositions pp in rpp)
        {
            FixedBitSet b = new FixedBitSet(tord.Count);
            int? ord;
            foreach (Term t in pp.terms)
            {
                if ((ord = tord.GetValueOrDefaultNullable(t)) != null)
                {
                    b.Set(ord.Value);
                }
            }

            bb.Add(b);
        }

        return bb;
    }

    /// <summary>
    /// union (term group) bit-sets until they are disjoint (O(n^^2)), and each group have different
    /// terms
    /// </summary>
    private void UnionTermGroups(List<FixedBitSet> bb)
    {
        int incr;
        for (int i = 0; i < bb.Count - 1; i += incr)
        {
            incr = 1;
            int j = i + 1;
            while (j < bb.Count)
            {
                if (bb[i].Intersects(bb[j]))
                {
                    bb[i].Or(bb[j]);
                    bb.Remove(j);
                    incr = 0;
                }
                else
                {
                    ++j;
                }
            }
        }
    }

    /// <summary>
    /// map each term to the single group that contains it
    /// </summary>
    private Dictionary<Term, int> TermGroups(LinkedHashMap<Term, int> tord, List<FixedBitSet> bb)
    {
        Dictionary<Term, int> tg = new Dictionary<Term, int>();
        Term[] t = tord.KeySet().ToArray();
        for (int i = 0; i < bb.Count; i++)
        {
            // i is the group no.
            FixedBitSet bits = bb[i];
            for (int ord = bits.NextSetBit(0); ord != DocIdSetIterator.NoMoreDocs; ord = ord + 1 >= bits.Length ? DocIdSetIterator.NoMoreDocs : bits.NextSetBit(ord + 1))
            {
                tg.Put(t[ord], i);
            }
        }

        return tg;
    }
}
