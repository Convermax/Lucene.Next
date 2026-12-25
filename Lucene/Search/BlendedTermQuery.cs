using System.Text;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A <see cref="Query"/> that blends index statistics across multiple terms. This is particularly useful
/// when several terms should produce identical scores, regardless of their index statistics.
/// </para>
/// <para>
/// For instance imagine that you are resolving synonyms at search time, all terms should produce
/// identical scores instead of the default behavior, which tends to give higher scores to rare
/// terms.
/// </para>
/// <para>
/// An other useful use-case is cross-field search: imagine that you would like to search for
/// <c>john</c> on two fields: <c>first_name</c> and <c>last_name</c>. You might not want to give
/// a higher weight to matches on the field where <c>john</c> is rarer, in which case <see cref="BlendedTermQuery"/> would help as well.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class BlendedTermQuery : Query
{
    /// <summary>
    /// A Builder for <see cref="BlendedTermQuery"/>.
    /// </summary>
    public class Builder
    {
        private int numTerms = 0;
        private Term[] terms = new Term[0];
        private float[] boosts = new float[0];
        private TermStates[] contexts = new TermStates[0];
        private RewriteMethod rewriteMethod = DISJUNCTION_MAX_REWRITE;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Builder()
        {
        }

        /// <summary>
        /// Set the <c>RewriteMethod</c>. Default is to use <see cref="BlendedTermQuery.DISJUNCTION_MAX_REWRITE"/>.
        /// </summary>
        /// <remarks>See <c>RewriteMethod</c></remarks>
        public virtual Builder SetRewriteMethod(RewriteMethod rewriteMethod)
        {
            this.rewriteMethod = rewriteMethod;
            return this;
        }

        /// <summary>
        /// Add a new <see cref="Term"/> to this builder, with a default boost of <c>1</c>.
        /// </summary>
        /// <seealso cref="Add(Term, float)"/>
        public virtual Builder Add(Term term)
        {
            return Add(term, 1F);
        }

        /// <summary>
        /// Add a <see cref="Term"/> with the provided boost. The higher the boost, the more this term will
        /// contribute to the overall score of the <see cref="BlendedTermQuery"/>.
        /// </summary>
        public virtual Builder Add(Term term, float boost)
        {
            return Add(term, boost, null);
        }

        /// <summary>
        /// Expert: Add a <see cref="Term"/> with the provided boost and context. This method is useful if you
        /// already have a <see cref="TermStates"/> object constructed for the given term.
        /// </summary>
        public virtual Builder Add(Term term, float boost, TermStates context)
        {
            if (numTerms >= IndexSearcher.GetMaxClauseCount())
            {
                throw new IndexSearcher.TooManyClauses();
            }

            terms = ArrayUtil.Grow(terms, numTerms + 1);
            boosts = ArrayUtil.Grow(boosts, numTerms + 1);
            contexts = ArrayUtil.Grow(contexts, numTerms + 1);
            terms[numTerms] = term;
            boosts[numTerms] = boost;
            contexts[numTerms] = context;
            numTerms += 1;
            return this;
        }

        /// <summary>
        /// Build the <see cref="BlendedTermQuery"/>.
        /// </summary>
        public virtual BlendedTermQuery Build()
        {
            return new BlendedTermQuery(ArrayUtil.CopyOfSubArray(terms, 0, numTerms), ArrayUtil.CopyOfSubArray(boosts, 0, numTerms), ArrayUtil.CopyOfSubArray(contexts, 0, numTerms), rewriteMethod);
        }
    }

    /// <summary>
    /// A <see cref="RewriteMethod"/> defines how queries for individual terms should be merged.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="BlendedTermQuery.BOOLEAN_REWRITE"/>
    /// <seealso cref="Lucene.Search.BlendedTermQuery.DisjunctionMaxRewriteMethod"/>
    public abstract class RewriteMethod
    {
        /// <summary>
        /// Sole constructor
        /// </summary>
        protected RewriteMethod()
        {
        }

        /// <summary>
        /// Merge the provided sub queries into a single <see cref="Query"/> object.
        /// </summary>
        public abstract Query Rewrite(Query[] subQueries);
    }

    /// <summary>
    /// A <see cref="RewriteMethod"/> that adds all sub queries to a <see cref="BooleanQuery"/>. This <see cref="RewriteMethod"/> is useful when matching on several fields is considered better than having a
    /// good match on a single field.
    /// </summary>
    public static readonly RewriteMethod BOOLEAN_REWRITE = new AnonymousRewriteMethod();
    private sealed class AnonymousRewriteMethod : RewriteMethod
    {
        public override Query Rewrite(Query[] subQueries)
        {
            BooleanQuery.Builder merged = new BooleanQuery.Builder();
            foreach (Query query in subQueries)
            {
                merged.Add(query, Occur.SHOULD);
            }

            return merged.Build();
        }
    }

    /// <summary>
    /// A <see cref="RewriteMethod"/> that creates a <see cref="DisjunctionMaxQuery"/> out of the sub queries. This
    /// <see cref="RewriteMethod"/> is useful when having a good match on a single field is considered better
    /// than having average matches on several fields.
    /// </summary>
    public class DisjunctionMaxRewriteMethod : RewriteMethod
    {
        private readonly float tieBreakerMultiplier;
        /// <summary>
        /// This <c>RewriteMethod</c> will create <see cref="DisjunctionMaxQuery"/> instances that have the
        /// provided tie breaker.
        /// </summary>
        /// <seealso cref="DisjunctionMaxQuery"/>
        public DisjunctionMaxRewriteMethod(float tieBreakerMultiplier)
        {
            this.tieBreakerMultiplier = tieBreakerMultiplier;
        }

        public override Query Rewrite(Query[] subQueries)
        {
            return new DisjunctionMaxQuery(Arrays.AsList(subQueries), tieBreakerMultiplier);
        }

        public override bool Equals(object obj)
        {
            if (obj == null || GetType() != obj.GetType())
            {
                return false;
            }

            DisjunctionMaxRewriteMethod that = (DisjunctionMaxRewriteMethod)obj;
            return tieBreakerMultiplier == that.tieBreakerMultiplier;
        }

        public override int GetHashCode()
        {
            return 31 * GetType().GetHashCode() + FloatUtils.FloatToIntBits(tieBreakerMultiplier);
        }
    }

    /// <summary>
    /// <see cref="DisjunctionMaxRewriteMethod"/> instance with a tie-breaker of <c>0.01</c>.
    /// </summary>
    public static readonly RewriteMethod DISJUNCTION_MAX_REWRITE = new DisjunctionMaxRewriteMethod(0.01F);
    private readonly Term[] terms;
    private readonly float[] boosts;
    private readonly TermStates[] contexts;
    private readonly RewriteMethod rewriteMethod;
    private BlendedTermQuery(Term[] terms, float[] boosts, TermStates[] contexts, RewriteMethod rewriteMethod)
    {
        if (Asserts.Enabled && !(terms.Length == boosts.Length))
            throw new InvalidOperationException("terms.length==boosts.length");
        if (Asserts.Enabled && !(terms.Length == contexts.Length))
            throw new InvalidOperationException("terms.length==contexts.length");
        this.terms = terms;
        this.boosts = boosts;
        this.contexts = contexts;
        this.rewriteMethod = rewriteMethod;
        // we sort terms so that equals/hashcode does not rely on the order
        new AnonymousInPlaceMergeSorter(this).Sort(0, terms.Length);
    }

    private sealed class AnonymousInPlaceMergeSorter : InPlaceMergeSorter
    {
        protected override void Swap(int i, int j)
        {
            Term tmpTerm = this.pclass.terms[i];
            this.pclass.terms[i] = this.pclass.terms[j];
            this.pclass.terms[j] = tmpTerm;
            TermStates tmpContext = this.pclass.contexts[i];
            this.pclass.contexts[i] = this.pclass.contexts[j];
            this.pclass.contexts[j] = tmpContext;
            float tmpBoost = this.pclass.boosts[i];
            this.pclass.boosts[i] = this.pclass.boosts[j];
            this.pclass.boosts[j] = tmpBoost;
        }

        protected override int Compare(int i, int j)
        {
            return this.pclass.terms[i].CompareTo(this.pclass.terms[j]);
        }

        private readonly BlendedTermQuery pclass;
        public AnonymousInPlaceMergeSorter(BlendedTermQuery pclass)
        {
            this.pclass = pclass;
        }
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((BlendedTermQuery)other);
    }

    private bool EqualsTo(BlendedTermQuery other)
    {
        return Arrays.Equals(terms, other.terms) && Arrays.Equals(contexts, other.contexts, ReferenceEquals) && Arrays.Equals(boosts, other.boosts) && rewriteMethod.Equals(other.rewriteMethod);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + Arrays.GetHashCode(terms);
        h = 31 * h + Arrays.GetHashCode(contexts);
        h = 31 * h + Arrays.GetHashCode(boosts);
        h = 31 * h + rewriteMethod.GetHashCode();
        return h;
    }

    public override string ToString(string field)
    {
        StringBuilder builder = new StringBuilder("Blended(");
        for (int i = 0; i < terms.Length; ++i)
        {
            if (i != 0)
            {
                builder.Append(" ");
            }

            Query termQuery = new TermQuery(terms[i]);
            if (boosts[i] != 1F)
            {
                termQuery = new BoostQuery(termQuery, boosts[i]);
            }

            builder.Append(termQuery.ToString(field));
        }

        builder.Append(")");
        return builder.ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        TermStates[] contexts = ArrayUtil.CopyArray(this.contexts);
        for (int i = 0; i < contexts.Length; ++i)
        {
            if (contexts[i] == null || contexts[i].WasBuiltFor(indexSearcher.GetTopReaderContext()) == false)
            {
                contexts[i] = TermStates.Build(indexSearcher, terms[i], true);
            }
        }

        // Compute aggregated doc freq and total term freq
        // df will be the max of all doc freqs
        // ttf will be the sum of all total term freqs
        int df = 0;
        long ttf = 0;
        foreach (TermStates ctx in contexts)
        {
            df = Math.Max(df, ctx.DocFreq());
            ttf += ctx.TotalTermFreq();
        }

        for (int i = 0; i < contexts.Length; ++i)
        {
            contexts[i] = AdjustFrequencies(indexSearcher.GetTopReaderContext(), contexts[i], df, ttf);
        }

        Query[] termQueries = new Query[terms.Length];
        for (int i = 0; i < terms.Length; ++i)
        {
            termQueries[i] = new TermQuery(terms[i], contexts[i]);
            if (boosts[i] != 1F)
            {
                termQueries[i] = new BoostQuery(termQueries[i], boosts[i]);
            }
        }

        return rewriteMethod.Rewrite(termQueries);
    }

    public override void Visit(QueryVisitor visitor)
    {
        Term[] termsToVisit = Arrays.Stream(terms).Filter((t) => visitor.AcceptField(t.Field())).ToArray();
        if (termsToVisit.Length > 0)
        {
            QueryVisitor v = visitor.GetSubVisitor(Occur.SHOULD, this);
            v.ConsumeTerms(this, termsToVisit);
        }
    }

    private static TermStates AdjustFrequencies(IndexReaderContext readerContext, TermStates ctx, int artificialDf, long artificialTtf)
    {
        IList<LeafReaderContext> leaves = readerContext.Leaves();
        TermStates newCtx = new TermStates(readerContext);
        for (int i = 0; i < leaves.Count; ++i)
        {
            IOSupplier<TermState> supplier = ctx[leaves[i]];
            if (supplier == null)
            {
                continue;
            }

            TermState termState = supplier();
            if (termState == null)
            {
                continue;
            }

            newCtx.Register(termState, i);
        }

        newCtx.AccumulateStatistics(artificialDf, artificialTtf);
        return newCtx;
    }
}
