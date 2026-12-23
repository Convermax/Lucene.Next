using Lucene.Index;
using Lucene.Search.Similarities;
using static Lucene.Search.Similarities.Similarity;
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
using Lucene.Codecs;

namespace Lucene.Search;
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
        private readonly IList<TermAndBoost> terms = new List<TermAndBoost>();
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
        public virtual Builder AddTerm(Term term)
        {
            return AddTerm(term, 1F);
        }

        /// <summary>
        /// Adds the provided {@code term} as a synonym, document frequencies of this term will be
        /// boosted by {@code boost}.
        /// </summary>
        public virtual Builder AddTerm(Term term, float boost)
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
        public virtual Builder AddTerm(BytesRef term, float boost)
        {
            if (float.IsNaN(boost) || FloatUtils.Compare(boost, 0F) <= 0 || FloatUtils.Compare(boost, 1F) > 0)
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
            terms.Sort(Comparator.Comparing<TermAndBoost, BytesRef>(((a) => a.term)));
            return new SynonymQuery(terms.ToArray(), field);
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
                builder.Append(JavaText.Format(terms[i].boost));
            }
        }

        builder.Append(")");
        return builder.ToString();
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + DummyArrays.GetHashCode(terms) + field.GetHashCode();
    }

    public override bool Equals(Query other)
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
        Term[] ts = DummyArrays.Stream(terms).Map(((t) => new Term(field, t.term))).ToArray();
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
        internal SynonymWeight(SynonymQuery query, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
        {
            if (!(scoreMode.NeedsScores()))
                throw new InvalidOperationException("scoreMode.NeedsScores()");
            this.pclass = query;
            this.scoreMode = scoreMode;
            FieldStats fieldStats = searcher.FieldStats(this.pclass.field);
            long docFreq = 0;
            long totalTermFreq = 0;
            termStates = new TermStates[this.pclass.terms.Length];
            for (int i = 0; i < termStates.Length; i++)
            {
                Term term = new Term(this.pclass.field, this.pclass.terms[i].term);
                TermStates ts = TermStates.Build(searcher, term, true);
                termStates[i] = ts;
                if (ts.DocFreq() > 0)
                {
                    TermStats termStats = searcher.TermStats(term, ts.DocFreq(), ts.TotalTermFreq());
                    docFreq = Math.Max(termStats.docFreq, docFreq);
                    totalTermFreq += termStats.totalTermFreq;
                }
            }

            this.similarity = searcher.GetSimilarity();
            if (docFreq > 0)
            {
                TermStats pseudoStats = new TermStats(new BytesRef("synonym pseudo-term"), docFreq, totalTermFreq);
                this.simWeight = similarity.Scorer(boost, fieldStats, pseudoStats);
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

            IList<Term> termList = DummyArrays.Stream(this.pclass.terms).Map(((t) => new Term(this.pclass.field, t.term))).ToList();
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
                    if (scorer is SynonymScorer ss)
                    {
                        freq = ss.Freq();
                    }
                    else if (scorer is FreqBoostTermScorer fbts)
                    {
                        freq = fbts.Freq();
                    }
                    else
                    {
                        if (!(scorer is TermScorer))
                            throw new InvalidOperationException("scorerisTermScorer");
                        freq = ((TermScorer)(scorer)).Freq();
                    }

                    Explanation freqExplanation = Explanation.Match(freq, "termFreq=" + JavaText.Format(freq));
                    NumericDocValues norms = context.Reader().GetNormValues(this.pclass.field);
                    long norm = 1L;
                    if (norms != null && norms.AdvanceExact(doc))
                    {
                        norm = norms.LongValue();
                    }

                    Explanation scoreExplanation = simWeight.Explain(freqExplanation, norm);
                    return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + ") [" + similarity.GetType().GetSimpleName() + "], result of:", scoreExplanation);
                }
            }

            return Explanation.NoMatch("no matching term");
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            IOSupplier<TermState>[] termStateSuppliers = new IOSupplier<TermState>[this.pclass.terms.Length];
            for (int i = 0; i < this.pclass.terms.Length; i++)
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

                iterators = new List<PostingsEnum>();
                impacts = new List<ImpactsEnum>();
                termBoosts = new List<float>();
                cost = 0L;
                for (int i = 0; i < this.pclass.pclass.terms.Length; i++)
                {
                    IOSupplier<TermState> supplier = termStateSuppliers[i];
                    TermState state = supplier == null ? null : supplier();
                    if (state != null)
                    {
                        Lucene.Index.TermsEnum termsEnum = context.Reader().Terms(this.pclass.pclass.field).GetEnumerator();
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

                NumericDocValues norms = context.Reader().GetNormValues(this.pclass.pclass.field);
                // we must optimize this case (term not in segment), disjunctions require >= 2 subs
                if (iterators.Count == 1)
                {
                    TermScorer scorer;
                    if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                    {
                        scorer = new TermScorer(impacts[0], this.pclass.simWeight, norms);
                    }
                    else
                    {
                        scorer = new TermScorer(iterators[0], this.pclass.simWeight, norms);
                    }

                    float boost = termBoosts[0];
                    return this.pclass.scoreMode == ScoreMode.COMPLETE_NO_SCORES || boost == 1F ? scorer : new FreqBoostTermScorer(boost, scorer, this.pclass.simWeight, norms);
                }
                else
                {
                    // we use termscorers + disjunction as an impl detail
                    IList<DisiWrapper> wrappers = new List<DisiWrapper>();
                    for (int i = 0; i < iterators.Count; i++)
                    {
                        PostingsEnum postings = iterators[i];
                        TermScorer termScorer = new TermScorer(postings, this.pclass.simWeight, norms);
                        float boost = termBoosts[i];
                        DisiWrapperFreq wrapper = new DisiWrapperFreq(termScorer, boost);
                        wrappers.Add(wrapper);
                    }

                    // Even though it is called approximation, it is accurate since none of
                    // the sub iterators are two-phase iterators.
                    DisjunctionDISIApproximation disjunctionIterator = new DisjunctionDISIApproximation(wrappers, leadCost);
                    DocIdSetIterator iterator = disjunctionIterator;
                    float[] boosts = new float[impacts.Count];
                    for (int i = 0; i < boosts.Length; i++)
                    {
                        boosts[i] = termBoosts[i];
                    }

                    ImpactsSource impactsSource = MergeImpacts(impacts.ToArray(), boosts);
                    MaxScoreCache maxScoreCache = new MaxScoreCache(impactsSource, this.pclass.simWeight);
                    ImpactsDISI impactsDisi = new ImpactsDISI(iterator, maxScoreCache);
                    if (this.pclass.scoreMode == ScoreMode.TOP_SCORES)
                    {
                        // TODO: only do this when this is the top-level scoring clause
                        // (ScorerSupplier#setTopLevelScoringClause) to save the overhead of wrapping with
                        // ImpactsDISI when it would not help
                        iterator = impactsDisi;
                    }

                    return new SynonymScorer(iterator, disjunctionIterator, impactsDisi, this.pclass.simWeight, norms);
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
                    throw new System.IO.IOException(nameof(IOException), e);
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
    }

    /// <summary>
    /// Merge impacts for multiple synonyms.
    /// </summary>
    internal static ImpactsSource MergeImpacts(ImpactsEnum[] impactsEnums, float[] boosts)
    {
        if (!(impactsEnums.Length == boosts.Length))
            throw new InvalidOperationException("impactsEnums.length==boosts.length");
        return new AnonymousImpactsSource(impactsEnums, boosts);
    }
    class SubIterator
    {
        private readonly IEnumerator<Impact> iterator;
        internal int previousFreq;
        internal Impact current;

        public SubIterator(IEnumerator<Impact> iterator)
        {
            this.iterator = iterator;
            this.current = iterator.Next();
        }

        public void Next()
        {
            previousFreq = current.freq;
            if (iterator.MoveNext() == false)
            {
                current = null;
            }
            else
            {
                current = iterator.Current;
            }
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

        public override FreqAndNormBuffer GetImpacts(int level)
        {
            int docIdUpTo = GetDocIdUpTo(level);
            IList<FreqAndNormBuffer> toMerge = new List<FreqAndNormBuffer>();
            FreqAndNormBuffer mergedImpacts = new FreqAndNormBuffer();
            for (int i = 0; i < impactsEnums.Length; ++i)
            {
                if (impactsEnums[i].DocID() <= docIdUpTo)
                {
                    int impactsLevel = GetLevel(impacts[i], docIdUpTo);
                    if (impactsLevel == -1)
                    {
                        // One instance doesn't have impacts that cover up to docIdUpTo
                        // Return impacts that trigger the maximum score
                        mergedImpacts.GrowNoCopy(1);
                        mergedImpacts.freqs[0] = int.MaxValue;
                        mergedImpacts.norms[0] = 1L;
                        mergedImpacts.size = 1;
                        return mergedImpacts;
                    }

                    FreqAndNormBuffer impactList;
                    if (boosts[i] != 1F)
                    {
                        FreqAndNormBuffer unboostedImpacts = impacts[i].GetImpacts(impactsLevel);
                        FreqAndNormBuffer boostedImpacts = new FreqAndNormBuffer();
                        boostedImpacts.GrowNoCopy(unboostedImpacts.size);
                        boostedImpacts.size = unboostedImpacts.size;
                        Array.Copy(unboostedImpacts.norms, 0, boostedImpacts.norms, 0, unboostedImpacts.size);
                        float boost = boosts[i];
                        for (int j = 0; j < unboostedImpacts.size; ++j)
                        {
                            boostedImpacts.freqs[j] = (int)(Math.Ceiling(unboostedImpacts.freqs[j] * boost));
                        }

                        impactList = boostedImpacts;
                    }
                    else
                    {
                        impactList = impacts[i].GetImpacts(impactsLevel);
                    }

                    toMerge.Add(impactList);
                }
            }

            if (!(toMerge.Count > 0))
                throw new InvalidOperationException("toMerge.Count>0"); // otherwise it would mean the docID is > docIdUpTo, which is wrong
            if (toMerge.Count == 1)
            {
                // common if one synonym is common and the other one is rare
                return toMerge[0];
            }

            PriorityQueue<AnonymousImpactsSource.SubIterator> pq = PriorityQueue<AnonymousImpactsSource.SubIterator>.UsingComparator(impacts.Length, WrapperUtils.Create<AnonymousImpactsSource.SubIterator>((a, b) =>
            {
                int cmp = a.exhausted.CompareTo(b.exhausted);
                if (cmp != 0)
                {
                    return cmp;
                }

                return a.norm.CompareTo(b.norm);
            }));
            foreach (FreqAndNormBuffer impacts in toMerge)
            {
                pq.Add(new AnonymousImpactsSource.SubIterator(impacts));
            }

            long sumTf = 0;
            AnonymousImpactsSource.SubIterator top = pq.Top();
            do
            {
                long norm = top.norm;
                do
                {
                    sumTf += top.freq - top.previousFreq;
                    top.Next();
                    top = pq.UpdateTop();
                }
                while (top.exhausted == false && top.norm == norm);
                int freqUpperBound = (int)(Math.Min(int.MaxValue, sumTf));
                if (mergedImpacts.size == 0)
                {
                    mergedImpacts.Add(freqUpperBound, norm);
                }
                else
                {
                    int prevFreq = mergedImpacts.freqs[mergedImpacts.size - 1];
                    long prevNorm = mergedImpacts.norms[mergedImpacts.size - 1];
                    if (!(LongUtils.CompareUnsigned(prevNorm, norm) < 0))
                        throw new InvalidOperationException("Long.CompareUnsigned(prevNorm,norm)<0");
                    if (freqUpperBound > prevFreq)
                    {
                        mergedImpacts.Add(freqUpperBound, norm);
                    } // otherwise the previous impact is already more competitive
                }
            }
            while (top.exhausted == false);
            return mergedImpacts;
        }

        private readonly ImpactsEnum[] impactsEnums;
        private readonly float[] boosts;
        private Impacts[] impacts;
        private readonly Impacts? lead;

        public AnonymousImpacts(ImpactsEnum[] impactsEnums, float[] boosts, Impacts[] impacts, Impacts? lead)
        {
            this.impactsEnums = impactsEnums;
            this.boosts = boosts;
            this.impacts = impacts;
            this.lead = lead;
        }

    }

    private sealed class AnonymousImpactsSource : ImpactsSource
    {
        internal class SubIterator
        {
            internal readonly FreqAndNormBuffer buffer;
            internal int index;
            internal int previousFreq;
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
                previousFreq = freq;
                if (index >= buffer.size)
                {
                    exhausted = true;
                }
                else
                {
                    freq = buffer.freqs[index];
                    norm = buffer.norms[index];
                    index++;
                }
            }
        }

        public Impacts GetImpacts()
        {
            Impacts[] impacts = new Impacts[impactsEnums.Length];
            // Use the impacts that have the lower next boundary as a lead.
            // It will decide on the number of levels and the block boundaries.
            Impacts tmpLead = null;
            for (int i = 0; i < impactsEnums.Length; ++i)
            {
                impacts[i] = impactsEnums[i].GetImpacts();
                if (tmpLead == null || impacts[i].GetDocIdUpTo(0) < tmpLead.GetDocIdUpTo(0))
                {
                    tmpLead = impacts[i];
                }
            }

            Impacts lead = tmpLead;
            return new AnonymousImpacts(impactsEnums, boosts, impacts, lead);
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
        private readonly float[] boosts;

        public AnonymousImpactsSource(ImpactsEnum[] impactsEnums, float[] boosts)
        {
            this.impactsEnums = impactsEnums;
            this.boosts = boosts;
        }
    }

    private class SynonymScorer : Scorer
    {
        private readonly DocIdSetIterator iterator;
        private readonly DisjunctionDISIApproximation disjunctionDisi;
        private readonly MaxScoreCache maxScoreCache;
        private readonly ImpactsDISI impactsDisi;
        private readonly Lucene.Search.Similarities.Similarity.SimScorer scorer;
        private readonly NumericDocValues norms;
        internal SynonymScorer(DocIdSetIterator iterator, DisjunctionDISIApproximation disjunctionDisi, ImpactsDISI impactsDisi, Lucene.Search.Similarities.Similarity.SimScorer scorer, NumericDocValues norms)
        {
            this.iterator = iterator;
            this.disjunctionDisi = disjunctionDisi;
            this.maxScoreCache = impactsDisi.GetMaxScoreCache();
            this.impactsDisi = impactsDisi;
            this.scorer = scorer;
            this.norms = norms;
        }

        public override int DocID()
        {
            return iterator.DocID();
        }

        internal virtual float Freq()
        {
            DisiWrapperFreq w = (DisiWrapperFreq)(disjunctionDisi.TopList());
            float freq = w.Freq();
            for (w = (DisiWrapperFreq)(w.next); w != null; w = (DisiWrapperFreq)(w.next))
            {
                freq += w.Freq();
            }

            return freq;
        }

        public override float Score()
        {
            long norm = 1L;
            if (norms != null && norms.AdvanceExact(iterator.DocID()))
            {
                norm = norms.LongValue();
            }

            return scorer.Score(Freq(), norm);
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
        internal DisiWrapperFreq(Scorer scorer, float boost) : base(scorer, false)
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
        internal readonly Lucene.Search.Similarities.Similarity.SimScorer scorer;
        internal readonly NumericDocValues norms;
        public FreqBoostTermScorer(float boost, TermScorer @in, Lucene.Search.Similarities.Similarity.SimScorer scorer, NumericDocValues norms) : base(@in)
        {
            if (float.IsNaN(boost) || FloatUtils.Compare(boost, 0F) < 0 || FloatUtils.Compare(boost, 1F) > 0)
            {
                throw new ArgumentException("boost must be a positive float between 0 (exclusive) and 1 (inclusive)");
            }

            this.boost = boost;
            this.@in = @in;
            this.scorer = scorer;
            this.norms = norms;
        }

        internal virtual float Freq()
        {
            return boost * @in.Freq();
        }

        public override float Score()
        {
            long norm = 1L;
            if (norms != null && norms.AdvanceExact(@in.DocID()))
            {
                norm = norms.LongValue();
            }

            return scorer.Score(Freq(), norm);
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

    private record TermAndBoost(BytesRef term, float boost): IEquatable<TermAndBoost>, IEquatable<object>
    {
    }
}