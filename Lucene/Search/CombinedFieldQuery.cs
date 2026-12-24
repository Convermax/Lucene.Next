using System.Text;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="Query"/> that treats multiple fields as a single stream and scores terms as if they had
/// been indexed in a single field whose values would be the union of the values of the provided
/// fields.
/// </para>
/// <para>
/// The query works as follows:
/// </para>
/// <list type="number">
/// <item><description>Given a list of fields and weights, it pretends there is a synthetic combined field where
///       all terms have been indexed. It computes new term and field statistics for this combined
///       field.</description></item>
/// <item><description>It uses a disjunction iterator and <see cref="IndexSearcher.GetSimilarity"/> to score documents.</description></item>
/// </list>
/// <para>
/// In order for a similarity to be compatible, <c>Similarity.ComputeNorm</c> must be additive:
/// the norm of the combined field is the sum of norms for each individual field. The norms must also
/// be encoded using <c>SmallFloat.IntToByte4</c>. These requirements hold for all similarities that
/// don't customize <c>Similarity.ComputeNorm</c>, which includes <see cref="BM25Similarity"/> and <see cref="DFRSimilarity"/>. Per-field similarities are not supported.
/// </para>
/// <para>
/// The query also requires that either all fields or no fields have norms enabled. Having only
/// some fields with norms enabled can result in errors.
/// </para>
/// <para>
/// This query assumes that all fields share the same analyzer. Scores may not make much sense if
/// all fields don't have the same analyzer.
/// </para>
/// <para>
/// The scoring is based on BM25F's simple formula described in:
/// http://www.staff.city.ac.uk/~sb317/papers/foundations_bm25_review.pdf. This query implements the
/// same approach but allows other similarities besides <c>Lucene.Search.Similarities.BM25Similarity</c>.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class CombinedFieldQuery : Query, Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(CombinedFieldQuery));
    /// <summary>
    /// A builder for <see cref="CombinedFieldQuery"/>.
    /// </summary>
    public class Builder
    {
        private readonly Dictionary<string, FieldAndWeight> fieldAndWeights = new Dictionary<string, FieldAndWeight>();
        private readonly BytesRef term;
        /// <summary>
        /// Create a builder for the given term <see cref="string"/>.
        /// </summary>
        public Builder(string term)
        {
            this.term = new BytesRef(term);
        }

        /// <summary>
        /// Create a builder for the given term bytes.
        /// </summary>
        public Builder(BytesRef term)
        {
            this.term = BytesRef.DeepCopyOf(term);
        }

        /// <summary>
        /// Adds a field to this builder.
        /// </summary>
        /// <param name = "field">The field name.</param>
        public virtual Builder AddField(string field)
        {
            return AddField(field, 1F);
        }

        /// <summary>
        /// Adds a field to this builder.
        /// </summary>
        /// <param name = "field">The field name.</param>
        /// <param name = "weight">The weight associated to this field.</param>
        public virtual Builder AddField(string field, float weight)
        {
            if (weight < 1)
            {
                throw new ArgumentException("weight must be greater or equal to 1");
            }

            fieldAndWeights.Put(field, new FieldAndWeight(field, weight));
            return this;
        }

        /// <summary>
        /// Builds the <see cref="CombinedFieldQuery"/>.
        /// </summary>
        public virtual CombinedFieldQuery Build()
        {
            if (fieldAndWeights.Count > IndexSearcher.GetMaxClauseCount())
            {
                throw new IndexSearcher.TooManyClauses();
            }

            return new CombinedFieldQuery(new TreeMap<string, FieldAndWeight>(fieldAndWeights), term);
        }
    }

    internal record FieldAndWeight(string field, float weight)
    {
    }

    // sorted map for fields.
    private readonly TreeMap<string, FieldAndWeight> fieldAndWeights;
    // term bytes
    private readonly BytesRef term;
    // array of terms per field, sorted by field
    private readonly Term[] fieldTerms;
    private readonly long ramBytesUsed;
    internal CombinedFieldQuery(TreeMap<string, FieldAndWeight> fieldAndWeights, BytesRef term)
    {
        this.fieldAndWeights = fieldAndWeights;
        this.term = Objects.RequireNonNull(term);
        if (fieldAndWeights.Count() > IndexSearcher.GetMaxClauseCount())
        {
            throw new IndexSearcher.TooManyClauses();
        }

        this.fieldTerms = new Term[fieldAndWeights.Count()];
        int pos = 0;
        foreach (string field in fieldAndWeights.KeySet())
        {
            fieldTerms[pos++] = new Term(field, term);
        }

        this.ramBytesUsed = BASE_RAM_BYTES + RamUsageEstimator.SizeOfObject(fieldAndWeights) + RamUsageEstimator.SizeOfObject(fieldTerms) + RamUsageEstimator.SizeOfObject(term);
    }

    public override string ToString(string field)
    {
        StringBuilder builder = new StringBuilder("CombinedFieldQuery((");
        int pos = 0;
        foreach (FieldAndWeight fieldWeight in fieldAndWeights.Values())
        {
            if (pos++ != 0)
            {
                builder.Append(" ");
            }

            builder.Append(fieldWeight.field);
            if (fieldWeight.weight != 1F)
            {
                builder.Append("^");
                builder.Append(JavaText.Format(fieldWeight.weight));
            }
        }

        builder.Append(")(");
        builder.Append(Term.ToString(term));
        builder.Append("))");
        return builder.ToString();
    }

    public override bool Equals(Query o)
    {
        if (SameClassAs(o) == false)
            return false;
        CombinedFieldQuery that = (CombinedFieldQuery)o;
        return Objects.Equals(fieldAndWeights, that.fieldAndWeights) && term.Equals(that.term);
    }

    public override int GetHashCode()
    {
        int result = ClassHash();
        result = 31 * result + Objects.Hash(fieldAndWeights);
        result = 31 * result + term.GetHashCode();
        return result;
    }

    public long RamBytesUsed()
    {
        return ramBytesUsed;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        if (fieldAndWeights.IsEmpty())
        {
            return new BooleanQuery.Builder().Build();
        }

        return this;
    }

    public override void Visit(QueryVisitor visitor)
    {
        Term[] selectedTerms = Arrays.Stream(fieldTerms).Filter((t) => visitor.AcceptField(t.Field())).ToArray();
        if (selectedTerms.Length > 0)
        {
            QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.SHOULD, this);
            v.ConsumeTerms(this, selectedTerms);
        }
    }

    private BooleanQuery RewriteToBoolean()
    {
        // rewrite to a simple disjunction if the score is not needed.
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        foreach (Term term in fieldTerms)
        {
            bq.Add(new TermQuery(term), BooleanClause.Occur.SHOULD);
        }

        return bq.Build();
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        ValidateConsistentNorms(searcher.GetIndexReader());
        if (scoreMode.NeedsScores())
        {
            return new CombinedFieldWeight(this, searcher, scoreMode, boost);
        }
        else
        {
            // rewrite to a simple disjunction if the score is not needed.
            Query bq = RewriteToBoolean();
            return searcher.Rewrite(bq).CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, boost);
        }
    }

    private void ValidateConsistentNorms(IndexReader reader)
    {
        bool allFieldsHaveNorms = true;
        bool noFieldsHaveNorms = true;
        foreach (LeafReaderContext context in reader.Leaves())
        {
            FieldInfos fieldInfos = context.Reader().GetFieldInfos();
            foreach (string field in fieldAndWeights.KeySet())
            {
                FieldInfo fieldInfo = fieldInfos.FieldInfo(field);
                if (fieldInfo != null)
                {
                    allFieldsHaveNorms &= fieldInfo.HasNorms();
                    noFieldsHaveNorms &= fieldInfo.OmitsNorms();
                }
            }
        }

        if (allFieldsHaveNorms == false && noFieldsHaveNorms == false)
        {
            throw new ArgumentException(GetType().GetSimpleName() + " requires norms to be consistent across fields: some fields cannot " + " have norms enabled, while others have norms disabled");
        }
    }

    internal class CombinedFieldWeight : Weight
    {
        private readonly IndexSearcher searcher;
        private readonly TermStates[] termStates;
        private readonly Similarity.SimScorer simWeight;
        internal CombinedFieldWeight(CombinedFieldQuery query, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
        {
            this.pclass = query;
            if (Asserts.Enabled && !scoreMode.NeedsScores())
                throw new InvalidOperationException("scoreMode.NeedsScores()");
            this.searcher = searcher;
            long docFreq = 0;
            long totalTermFreq = 0;
            termStates = new TermStates[this.pclass.fieldTerms.Length];
            for (int i = 0; i < termStates.Length; i++)
            {
                FieldAndWeight field = this.pclass.fieldAndWeights[this.pclass.fieldTerms[i].Field()];
                TermStates ts = TermStates.Build(searcher, this.pclass.fieldTerms[i], true);
                termStates[i] = ts;
                if (ts.DocFreq() > 0)
                {
                    TermStats termStats = searcher.TermStats(this.pclass.fieldTerms[i], ts.DocFreq(), ts.TotalTermFreq());
                    docFreq = Math.Max(termStats.docFreq, docFreq);
                    totalTermFreq += ((long)(double)field.weight * termStats.totalTermFreq);
                }
            }

            if (docFreq > 0)
            {
                FieldStats pseudoFieldStats = MergeFieldStats(searcher);
                TermStats pseudoTermStats = new TermStats(new BytesRef("pseudo_term"), docFreq, Math.Max(1, totalTermFreq));
                this.simWeight = searcher.GetSimilarity().Scorer(boost, pseudoFieldStats, pseudoTermStats);
            }
            else
            {
                this.simWeight = null;
            }
        }

        private FieldStats MergeFieldStats(IndexSearcher searcher)
        {
            long maxDoc = 0;
            long docCount = 0;
            long sumTotalTermFreq = 0;
            long sumDocFreq = 0;
            foreach (FieldAndWeight fieldWeight in this.pclass.fieldAndWeights.Values())
            {
                FieldStats fieldStats = searcher.FieldStats(fieldWeight.field);
                if (fieldStats != null)
                {
                    maxDoc = Math.Max(fieldStats.maxDoc, maxDoc);
                    docCount = Math.Max(fieldStats.docCount, docCount);
                    sumDocFreq = Math.Max(fieldStats.sumDocFreq, sumDocFreq);
                    sumTotalTermFreq += (long)((double)fieldWeight.weight * fieldStats.sumTotalTermFreq);
                }
            }

            return new FieldStats("pseudo_field", maxDoc, docCount, sumTotalTermFreq, sumDocFreq);
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            Weight weight = searcher.Rewrite(this.pclass.RewriteToBoolean()).CreateWeight(searcher, ScoreMode.COMPLETE, 1F);
            return weight.Matches(context, doc);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            Scorer scorer = Scorer(context);
            if (scorer != null)
            {
                int newDoc = scorer.GetEnumerator().Advance(doc);
                if (newDoc == doc)
                {
                    if (Asserts.Enabled && !(scorer is CombinedFieldScorer))
                        throw new InvalidOperationException("scorerisCombinedFieldScorer");
                    float freq = ((CombinedFieldScorer)scorer).Freq();
                    MultiNormsLeafSimScorer docScorer = new MultiNormsLeafSimScorer(simWeight, context.Reader(), this.pclass.fieldAndWeights.Values(), true);
                    Explanation freqExplanation = Explanation.Match(freq, "termFreq=" + freq);
                    Explanation scoreExplanation = docScorer.Explain(doc, freqExplanation);
                    return Explanation.Match(scoreExplanation.GetValue(), "weight(" + GetQuery() + " in " + doc + "), result of:", scoreExplanation);
                }
            }

            return Explanation.NoMatch("no matching term");
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            IList<PostingsEnum> iterators = new List<PostingsEnum>();
            IList<FieldAndWeight> fields = new List<FieldAndWeight>();
            long cost = 0;
            for (int i = 0; i < this.pclass.fieldTerms.Length; i++)
            {
                IOSupplier<TermState> supplier = termStates[i][context];
                TermState state = supplier == null ? null : supplier();
                if (state != null)
                {
                    TermsEnum termsEnum = context.Reader().Terms(this.pclass.fieldTerms[i].Field()).GetEnumerator();
                    termsEnum.SeekExact(this.pclass.fieldTerms[i].Bytes(), state);
                    PostingsEnum postingsEnum = termsEnum.Postings(null, PostingsEnum.FREQS);
                    iterators.Add(postingsEnum);
                    fields.Add(this.pclass.fieldAndWeights[this.pclass.fieldTerms[i].Field()]);
                    cost += postingsEnum.Cost();
                }
            }

            if (iterators.IsEmpty())
            {
                return null;
            }

            MultiNormsLeafSimScorer scoringSimScorer = new MultiNormsLeafSimScorer(simWeight, context.Reader(), this.pclass.fieldAndWeights.Values(), true);
            long finalCost = cost;
            return new AnonymousScorerSupplier(this, iterators, fields, scoringSimScorer, finalCost);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                // we use termscorers + disjunction as an impl detail
                IList<DisiWrapper> wrappers = new List<DisiWrapper>(iterators.Count);
                for (int i = 0; i < iterators.Count; i++)
                {
                    float weight = fields[i].weight;
                    Scorer scorer = new TermScorer(iterators[i], this.pclass.simWeight, null);
                    DisiWrapper w = new DisiWrapper(scorer, false, weight);
                    // needed to access term frequencies
                    if (Asserts.Enabled && !(w.postingsEnum != null))
                        throw new InvalidOperationException("w.postingsEnum!=null");
                    wrappers.Add(w);
                }

                // Even though it is called approximation, it is accurate since none of
                // the sub iterators are two-phase iterators.
                DisjunctionDISIApproximation iterator = new DisjunctionDISIApproximation(wrappers, leadCost);
                return new CombinedFieldScorer(iterator, scoringSimScorer);
            }

            public override long Cost()
            {
                return finalCost;
            }

            public override BulkScorer BulkScorer()
            {
                return new BatchScoreBulkScorer(Get(long.MaxValue));
            }

            private readonly CombinedFieldWeight pclass;
            private readonly IList<PostingsEnum> iterators;
            private readonly IList<FieldAndWeight> fields;
            private readonly MultiNormsLeafSimScorer scoringSimScorer;
            private readonly long finalCost;
            public AnonymousScorerSupplier(CombinedFieldWeight pclass, IList<PostingsEnum> iterators, IList<FieldAndWeight> fields, MultiNormsLeafSimScorer scoringSimScorer, long finalCost)
            {
                this.pclass = pclass;
                this.iterators = iterators;
                this.fields = fields;
                this.scoringSimScorer = scoringSimScorer;
                this.finalCost = finalCost;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        private readonly CombinedFieldQuery pclass;
    }

    private class CombinedFieldScorer : Scorer
    {
        private readonly DisjunctionDISIApproximation iterator;
        private readonly MultiNormsLeafSimScorer simScorer;
        private readonly float maxScore;
        internal CombinedFieldScorer(DisjunctionDISIApproximation iterator, MultiNormsLeafSimScorer simScorer)
        {
            this.iterator = iterator;
            this.simScorer = simScorer;
            this.maxScore = simScorer.GetSimScorer().Score(float.PositiveInfinity, 1L);
        }

        public override int DocID()
        {
            return iterator.DocID();
        }

        internal virtual float Freq()
        {
            DisiWrapper w = iterator.TopList();
            float freq = w.postingsEnum.Freq() * w.weight;
            for (w = w.next; w != null; w = w.next)
            {
                freq += w.postingsEnum.Freq() * w.weight;
                if (freq < 0)
                {
                    // overflow
                    return int.MaxValue;
                }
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
            return maxScore;
        }

        public override void NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
        {
            // arbitrary
            int batchSize = 64;
            buffer.GrowNoCopy(batchSize);
            int size = 0;
            DocIdSetIterator iterator = GetEnumerator();
            for (int doc = DocID(); doc < upTo && size < batchSize; doc = iterator.NextDoc())
            {
                if (liveDocs == null || liveDocs[doc])
                {
                    buffer.docs[size] = doc;
                    buffer.features[size] = Freq();
                    ++size;
                }
            }

            buffer.size = size;
            simScorer.ScoreRange(buffer);
        }
    }
}
