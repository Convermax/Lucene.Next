using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Similarities;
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
public sealed class SynonymQuery : Query
{
    private readonly TermAndBoost[] terms;
    private readonly string field;
    /// <summary>
    /// A builder for {@link SynonymQuery}.
    /// </summary>
    public class Builder
    {
        private readonly string field;
        private readonly IList<TermAndBoost> terms = new List();
        /// <summary>
        /// Sole constructor
        /// </summary>
        /// <param name = "field">The target field name</param>
        public Builder(string field)
        {
            this.field = field;
        }

        /// <summary>
        /// Adds the provided {@code term} as a synonym.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder AddTerm(Term term)
        {
            return AddTerm(term, 1F);
        }

        /// <summary>
        /// Adds the provided {@code term} as a synonym, document frequencies of this term will be
        /// boosted by {@code boost}.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder AddTerm(Term term, float boost)
        {
            if (field.Equals(term.Field()) == false)
            {
                throw new ArgumentException("Synonyms must be across the same field");
            }

            return AddTerm(term.Bytes(), boost);
        }

        /// <summary>
        /// Adds the provided {@code term} as a synonym, document frequencies of this term will be
        /// boosted by {@code boost}.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder AddTerm(BytesRef term, float boost)
        {
            if (Float.IsNaN(boost) || Float.Compare(boost, 0F) <= 0 || Float.Compare(boost, 1F) > 0)
            {
                throw new ArgumentException("boost must be a positive float between 0 (exclusive) and 1 (inclusive)");
            }

            terms.Add(new TermAndBoost(term, boost));
            if (terms.Count > IndexSearcher.GetMaxClauseCount())
            {
                throw new IndexSearcher.TooManyClauses();
            }

            return this;
        }

        /// <summary>
        /// Builds the {@link SynonymQuery}.
        /// </summary>
        public virtual SynonymQuery Build()
        {
            terms.Sort(Comparator.Comparing(((a) => a.term)));
            return new SynonymQuery(terms.ToArray(new TermAndBoost[0]), field);
        }
    }

    /// <summary>
    /// Creates a new SynonymQuery, matching any of the supplied terms.
    /// 
    /// <p>The terms must all have the same field.
    /// </summary>
    private SynonymQuery(TermAndBoost[] terms, string field)
    {
        this.terms = Objects.RequireNonNull(terms);
        this.field = Objects.RequireNonNull(field);
    }

    /// <summary>
    /// Returns the terms of this {@link SynonymQuery}
    /// </summary>
    public IList<Term> GetTerms()
    {
        return DummyArrays.Stream(terms).Map(((t) => new Term(field, t.term))).ToList();
    }

    /// <summary>
    /// Returns the field name of this {@link SynonymQuery}
    /// </summary>
    public string GetField()
    {
        return field;
    }

    public override string ToString(string field)
    {
        StringBuilder builder = new StringBuilder("Synonym(");
        for (int i = 0; i < terms.Length; i++)
        {
            if (i != 0)
            {
                builder.Append(" ");
            }

            Query termQuery = new TermQuery(new Term(this.field, terms[i].term));
            builder.Append(termQuery.ToString(field));
            if (terms[i].boost != 1F)
            {
                builder.Append("^");
                builder.Append(terms[i].boost);
            }
        }

        builder.Append(")");
        return builder.ToString();
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + DummyArrays.GetHashCode(terms);
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && field.Equals(((SynonymQuery)(other)).field) && DummyArrays.Equals(terms, ((SynonymQuery)(other)).terms);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        // optimize zero and non-boosted single term cases
        if (terms.Length == 0)
        {
            return new BooleanQuery.Builder().Build();
        }

        if (terms.Length == 1 && terms[0].boost == 1F)
        {
            return new TermQuery(new Term(field, terms[0].term));
        }

        return this;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field) == false)
        {
            return;
        }

        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.SHOULD, this);
        Term[] ts = DummyArrays.Stream(terms).Map(((t) => new Term(field, t.term))).ToArray<Term[]>();
        v.ConsumeTerms(this, ts);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        if (scoreMode.NeedsScores())
        {
            return new SynonymWeight(this, searcher, scoreMode, boost);
        }
        else
        {
            // if scores are not needed, let BooleanWeight deal with optimizing that case.
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            foreach (TermAndBoost term in terms)
            {
                bq.Add(new TermQuery(new Term(field, term.term)), BooleanClause.Occur.SHOULD);
            }

            return searcher.Rewrite(bq.Build()).CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, boost);
        }
    }

    internal class SynonymWeight : Weight
    {
        private readonly TermStates[] termStates;
        private readonly Similarity similarity;
        private readonly Similarity.SimScorer simWeight;
        private readonly ScoreMode scoreMode;
        internal SynonymWeight(Query query, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
        {
            if (!(scoreMode.NeedsScores()))
                Debug.Fail("scoreMode.NeedsScores()");
            this.scoreMode = scoreMode;
            CollectionStatistics collectionStats = searcher.CollectionStatistics(this.pclass.field);
            long docFreq = 0;
            long totalTermFreq = 0;
            termStates = new TermStates[this.pclass.terms.length];
            for (int i = 0; i < termStates.Length; i++)
            {
                Term term = new Term(this.pclass.field, this.pclass.terms[i].term);
                TermStates ts = TermStates.Build(searcher, term, true);
                termStates[i] = ts;
                if (ts.DocFreq() > 0)
                {
                    TermStatistics termStats = searcher.TermStatistics(term, ts.DocFreq(), ts.TotalTermFreq());
                    docFreq = Math.Max(termStats.DocFreq(), docFreq);
                    totalTermFreq += termStats.TotalTermFreq();
                }
            }

            this.similarity = searcher.GetSimilarity();
            if (docFreq > 0)
            {
                TermStatistics pseudoStats = new TermStatistics(new BytesRef("synonym pseudo-term"), docFreq, totalTermFreq);
                this.simWeight = similarity.Scorer(boost, collectionStats, pseudoStats);
            }
            else
            {
                // no terms exist at all, we won't use similarity
                this.simWeight = null;
            }
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            Terms indexTerms = context.Reader().Terms(this.pclass.field);
            if (indexTerms == null)
            {
                return base.Matches(context, doc);
            }

            IList<Term> termList = DummyArrays.Stream(this.pclass.terms).Map(((t) => new Term(field, t.term))).ToList();
            return MatchesUtils.ForField(this.pclass.field, (() => DisjunctionMatchesIterator.FromTerms(context, doc, GetQuery(), this.pclass.field, termList)));
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            Scorer scorer = Scorer(context);
            if (scorer != null)
            {
                int newDoc = scorer.GetEnumerator().Advance(doc);
                if (newDoc == doc)
                {
                    float freq;
                    if (scorer is SynonymScorer)
                    {
                        freq = ((SynonymScorer)(scorer)).Freq();
                    }
                    else if (scorer is FreqBoostTermScorer)
                    {
                        freq = ((FreqBoostTermScorer)(scorer)).Freq();
                    }
                    else
                    {
                        if (!(scorer is TermScorer))
                            Debug.Fail("scorerisTermScorer");
                        freq = ((TermScorer)(scorer)).Freq();
                    }

                    LeafSimScorer docScorer = new LeafSimScorer(simWeight, context.Reader(), this.pclass.field, true);
                    Explanation freqExplanation = Explanation.Match(freq, "termFreq=" + freq);
                    Explanation scoreExplanation = docScorer.Explain(doc, freqExplanation);
                    return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + ") [" + similarity.GetType().GetSimpleName() + "], result of:", scoreExplanation);
                }
            }

            return Explanation.NoMatch("no matching term");
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            IOSupplier<TermState>[] termStateSuppliers = new IOSupplier[this.pclass.terms.length];
            for (int i = 0; i < this.pclass.terms.length; i++)
            {
                // schedule the I/O for terms dictionary lookups in the background
                termStateSuppliers[i] = termStates[i][context];
            }

            return new AnonymousScorerSupplier(this, termStateSuppliers, context);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            internal IList<PostingsEnum> iterators;
            internal IList<ImpactsEnum> impacts;
            internal IList<float> termBoosts;
            internal long cost;
            private void Init()
            {
                if (iterators != null)
                {
                    return;
                }

                iterators = new List();
                impacts = new List();
                termBoosts = new List();
                cost = 0L;
                for (int i = 0; i < this.pclass.pclass.terms.length; i++)
                {
                    IOSupplier<TermState> supplier = termStateSuppliers[i];
                    TermState state = supplier == null ? null : supplier.Get();
                    if (state != null)
                    {
                        Org.Apache.Lucene.Index.TermsEnum termsEnum = context.Reader().Terms(this.pclass.pclass.field).GetEnumerator();
                        termsEnum.SeekExact(this.pclass.pclass.terms[i].term, state);
                        if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                        {
                            ImpactsEnum impactsEnum = termsEnum.Impacts(PostingsEnum.FREQS);
                            iterators.Add(impactsEnum);
                            impacts.Add(impactsEnum);
                        }
                        else
                        {
                            PostingsEnum postingsEnum = termsEnum.Postings(null, PostingsEnum.FREQS);
                            iterators.Add(postingsEnum);
                            impacts.Add(new SlowImpactsEnum(postingsEnum));
                        }

                        termBoosts.Add(this.pclass.pclass.terms[i].boost);
                    }
                }

                foreach (DocIdSetIterator iterator in iterators)
                {
                    cost += iterator.Cost();
                }
            }

            public override Scorer Get(long leadCost)
            {
                Init();
                if (iterators.IsEmpty())
                {
                    return new ConstantScoreScorer(0F, this.pclass.scoreMode, DocIdSetIterator.Empty());
                }

                LeafSimScorer simScorer = new LeafSimScorer(this.pclass.simWeight, context.Reader(), this.pclass.pclass.field, true);
                // we must optimize this case (term not in segment), disjunctions require >= 2 subs
                if (iterators.Count == 1)
                {
                    TermScorer scorer;
                    if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                    {
                        scorer = new TermScorer(impacts[0], simScorer);
                    }
                    else
                    {
                        scorer = new TermScorer(iterators[0], simScorer);
                    }

                    float boost = termBoosts[0];
                    return this.pclass.scoreMode == ScoreMode.COMPLETE_NO_SCORES || boost == 1F ? scorer : new FreqBoostTermScorer(boost, scorer, simScorer);
                }
                else
                {
                    // we use termscorers + disjunction as an impl detail
                    DisiPriorityQueue queue = new DisiPriorityQueue(iterators.Count);
                    for (int i = 0; i < iterators.Count; i++)
                    {
                        PostingsEnum postings = iterators[i];
                        TermScorer termScorer = new TermScorer(postings, simScorer);
                        float boost = termBoosts[i];
                        DisiWrapperFreq wrapper = new DisiWrapperFreq(termScorer, boost);
                        queue.Add(wrapper);
                    }

                    // Even though it is called approximation, it is accurate since none of
                    // the sub iterators are two-phase iterators.
                    DocIdSetIterator iterator = new DisjunctionDISIApproximation(queue);
                    float[] boosts = new float[impacts.Count];
                    for (int i = 0; i < boosts.Length; i++)
                    {
                        boosts[i] = termBoosts[i];
                    }

                    ImpactsSource impactsSource = MergeImpacts(impacts.ToArray(new ImpactsEnum[0]), boosts);
                    MaxScoreCache maxScoreCache = new MaxScoreCache(impactsSource, simScorer.GetSimScorer());
                    ImpactsDISI impactsDisi = new ImpactsDISI(iterator, maxScoreCache);
                    if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                    {
                        // TODO: only do this when this is the top-level scoring clause
                        // (ScorerSupplier#setTopLevelScoringClause) to save the overhead of wrapping with
                        // ImpactsDISI when it would not help
                        iterator = impactsDisi;
                    }

                    return new SynonymScorer(queue, iterator, impactsDisi, simScorer);
                }
            }

            public override long Cost()
            {
                try
                {
                    Init();
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(e);
                }

                return cost;
            }

            private readonly SynonymWeight pclass;
            private readonly IOSupplier<TermState>[] termStateSuppliers;
            private readonly LeafReaderContext context;
            public AnonymousScorerSupplier(SynonymWeight pclass, IOSupplier<TermState>[] termStateSuppliers, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.termStateSuppliers = termStateSuppliers;
                this.context = context;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly SynonymQuery pclass;
        private readonly SynonymQuery pclass;
    }

    /// <summary>
    /// Merge impacts for multiple synonyms.
    /// </summary>
    internal static ImpactsSource MergeImpacts(ImpactsEnum[] impactsEnums, float[] boosts)
    {
        if (!(impactsEnums.Length == boosts.Length))
            Debug.Fail("impactsEnums.length==boosts.length");
        return new AnonymousImpactsSource(impactsEnums, boosts);
    }

    private sealed class AnonymousPriorityQueue : PriorityQueue
    {
        protected bool LessThan(SubIterator a, SubIterator b)
        {
            if (a.current == null)
            {
                // means iteration is finished
                return false;
            }

            if (b.current == null)
            {
                return true;
            }

            return Long.CompareUnsigned(a.current.norm, b.current.norm) < 0;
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
            IList<IList<Org.Apache.Lucene.Index.Impact>> toMerge = new List();
            for (int i = 0; i < impactsEnums.length; ++i)
            {
                if (impactsEnums[i].DocID() <= docIdUpTo)
                {
                    int impactsLevel = GetLevel(impacts[i], docIdUpTo);
                    if (impactsLevel == -1)
                    {
                        // One instance doesn't have impacts that cover up to docIdUpTo
                        // Return impacts that trigger the maximum score
                        return Collections.SingletonList(new Org.Apache.Lucene.Index.Impact(int.MaxValue, 1L));
                    }

                    IList<Org.Apache.Lucene.Index.Impact> impactList;
                    if (boosts[i] != 1F)
                    {
                        float boost = boosts[i];
                        impactList = impacts[i].GetImpacts(impactsLevel).Stream().Map(((impact) => new Org.Apache.Lucene.Index.Impact((int)(Math.Ceil(impact.freq * boost)), impact.norm))).ToList();
                    }
                    else
                    {
                        impactList = impacts[i].GetImpacts(impactsLevel);
                    }

                    toMerge.Add(impactList);
                }
            }

            if (!(toMerge.Count > 0))
                Debug.Fail("toMerge.Count>0"); // otherwise it would mean the docID is > docIdUpTo, which is wrong
            if (toMerge.Count == 1)
            {
                // common if one synonym is common and the other one is rare
                return toMerge[0];
            }

            PriorityQueue<SubIterator> pq = new AnonymousPriorityQueue(impacts.length);
            foreach (IList<Org.Apache.Lucene.Index.Impact> impacts in toMerge)
            {
                pq.Add(new SubIterator(impacts.GetEnumerator()));
            }

            IList<Org.Apache.Lucene.Index.Impact> mergedImpacts = new List();
            long sumTf = 0;
            SubIterator top = pq.Top();
            do
            {
                long norm = top.current.norm;
                do
                {
                    sumTf += top.current.freq - top.previousFreq;
                    top.Next();
                    top = pq.UpdateTop();
                }
                while (top.current != null && top.current.norm == norm);
                int freqUpperBound = (int)(Math.Min(int.MaxValue, sumTf));
                if (mergedImpacts.IsEmpty())
                {
                    mergedImpacts.Add(new Org.Apache.Lucene.Index.Impact(freqUpperBound, norm));
                }
                else
                {
                    Org.Apache.Lucene.Index.Impact prevImpact = mergedImpacts[mergedImpacts.Count - 1];
                    if (!(Long.CompareUnsigned(prevImpact.norm, norm) < 0))
                        Debug.Fail("Long.CompareUnsigned(prevImpact.norm,norm)<0");
                    if (freqUpperBound > prevImpact.freq)
                    {
                        mergedImpacts.Add(new Org.Apache.Lucene.Index.Impact(freqUpperBound, norm));
                    } // otherwise the previous impact is already more competitive
                }
            }
            while (top.current != null);
            return mergedImpacts;
        }

        private readonly ImpactsEnum[] impactsEnums;
        private readonly float[] boosts;
        public AnonymousImpacts(ImpactsEnum[] impactsEnums, float[] boosts)
        {
            this.impactsEnums = impactsEnums;
            this.boosts = boosts;
        }
    }

    private sealed class AnonymousImpactsSource : ImpactsSource
    {
        internal class SubIterator
        {
            internal readonly IEnumerator<Org.Apache.Lucene.Index.Impact> iterator;
            internal int previousFreq;
            internal Org.Apache.Lucene.Index.Impact current;
            internal SubIterator(IEnumerator<Org.Apache.Lucene.Index.Impact> iterator)
            {
                this.iterator = iterator;
                this.current = iterator.Next();
            }

            internal virtual void Next()
            {
                previousFreq = current.freq;
                if (iterator.HasNext() == false)
                {
                    current = null;
                }
                else
                {
                    current = iterator.Next();
                }
            }
        }

        public Impacts GetImpacts()
        {
            Impacts[] impacts = new Impacts[impactsEnums.length];
            // Use the impacts that have the lower next boundary as a lead.
            // It will decide on the number of levels and the block boundaries.
            Impacts tmpLead = null;
            for (int i = 0; i < impactsEnums.length; ++i)
            {
                impacts[i] = impactsEnums[i].GetImpacts();
                if (tmpLead == null || impacts[i].GetDocIdUpTo(0) < tmpLead.GetDocIdUpTo(0))
                {
                    tmpLead = impacts[i];
                }
            }

            Impacts lead = tmpLead;
            return new AnonymousImpacts();
        }

        public void AdvanceShallow(int target)
        {
            foreach (ImpactsEnum impactsEnum in impactsEnums)
            {
                if (impactsEnum.DocID() < target)
                {
                    impactsEnum.AdvanceShallow(target);
                }
            }
        }

        private readonly ImpactsEnum[] impactsEnums;
        public AnonymousImpactsSource(ImpactsEnum[] impactsEnums)
        {
            this.impactsEnums = impactsEnums;
        }
    }

    private class SynonymScorer : Scorer
    {
        private readonly DisiPriorityQueue queue;
        private readonly DocIdSetIterator iterator;
        private readonly MaxScoreCache maxScoreCache;
        private readonly ImpactsDISI impactsDisi;
        private readonly LeafSimScorer simScorer;
        internal SynonymScorer(DisiPriorityQueue queue, DocIdSetIterator iterator, ImpactsDISI impactsDisi, LeafSimScorer simScorer)
        {
            this.queue = queue;
            this.iterator = iterator;
            this.maxScoreCache = impactsDisi.GetMaxScoreCache();
            this.impactsDisi = impactsDisi;
            this.simScorer = simScorer;
        }

        public override int DocID()
        {
            return iterator.DocID();
        }

        internal virtual float Freq()
        {
            DisiWrapperFreq w = (DisiWrapperFreq)(queue.TopList());
            float freq = w.Freq();
            for (w = (DisiWrapperFreq)(w.next); w != null; w = (DisiWrapperFreq)(w.next))
            {
                freq += w.Freq();
            }

            return freq;
        }

        public override float Score()
        {
            return simScorer.Score(iterator.DocID(), Freq());
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return iterator;
        }

        public override float GetMaxScore(int upTo)
        {
            return maxScoreCache.GetMaxScore(upTo);
        }

        public override int AdvanceShallow(int target)
        {
            return maxScoreCache.AdvanceShallow(target);
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            impactsDisi.SetMinCompetitiveScore(minScore);
        }
    }

    private class DisiWrapperFreq : DisiWrapper
    {
        internal readonly PostingsEnum pe;
        internal readonly float boost;
        internal DisiWrapperFreq(Scorer scorer, float boost) : base(scorer)
        {
            this.pe = (PostingsEnum)(scorer.GetEnumerator());
            this.boost = boost;
        }

        internal virtual float Freq()
        {
            return boost * pe.Freq();
        }
    }

    private class FreqBoostTermScorer : FilterScorer
    {
        internal readonly float boost;
        internal readonly TermScorer @in;
        internal readonly LeafSimScorer docScorer;
        public FreqBoostTermScorer(float boost, TermScorer @in, LeafSimScorer docScorer) : base(@in)
        {
            if (Float.IsNaN(boost) || Float.Compare(boost, 0F) < 0 || Float.Compare(boost, 1F) > 0)
            {
                throw new ArgumentException("boost must be a positive float between 0 (exclusive) and 1 (inclusive)");
            }

            this.boost = boost;
            this.@in = @in;
            this.docScorer = docScorer;
        }

        internal virtual float Freq()
        {
            return boost * @in.Freq();
        }

        public override float Score()
        {
            if (!(DocID() != DocIdSetIterator.NO_MORE_DOCS))
                Debug.Fail("DocID()!=DocIdSetIterator.NO_MORE_DOCS");
            return docScorer.Score(@in.DocID(), Freq());
        }

        public override float GetMaxScore(int upTo)
        {
            return @in.GetMaxScore(upTo);
        }

        public override int AdvanceShallow(int target)
        {
            return @in.AdvanceShallow(target);
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            @in.SetMinCompetitiveScore(minScore);
        }
    }

    private record TermAndBoost(BytesRef term, float boost)
    {
    }
}