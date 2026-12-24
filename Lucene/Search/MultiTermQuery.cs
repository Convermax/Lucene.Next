using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// An abstract <see cref="Query"/> that matches documents containing a subset of terms provided by a
/// <see cref="FilteredTermsEnum"/> enumeration.
/// </para>
/// <para>
/// This query cannot be used directly; you must subclass it and define <c>GetTermsEnum(Terms, AttributeSource)</c> to provide a <see cref="FilteredTermsEnum"/> that iterates
/// through the terms to be matched.
/// </para>
/// <para>
/// <b>NOTE</b>: if <c>RewriteMethod</c> is either <c>CONSTANT_SCORE_BOOLEAN_REWRITE</c> or
/// <c>SCORING_BOOLEAN_REWRITE</c>, you may encounter a <see cref="Lucene.Search.IndexSearcher.TooManyClauses"/>
/// exception during searching, which happens when the number of terms to be searched exceeds <see cref="IndexSearcher.GetMaxClauseCount()"/>. Setting <c>RewriteMethod</c> to <c>CONSTANT_SCORE_BLENDED_REWRITE</c> or <c>CONSTANT_SCORE_REWRITE</c> prevents this.
/// </para>
/// <para>
/// The recommended rewrite method is <c>CONSTANT_SCORE_BLENDED_REWRITE</c>: it doesn't spend
/// CPU computing unhelpful scores, and is the most performant rewrite method given the query. If you
/// need scoring (like <see cref="FuzzyQuery"/>, use <see cref="Lucene.Search.MultiTermQuery.TopTermsScoringBooleanQueryRewrite"/> which uses
/// a priority queue to only collect competitive terms and not hit this limitation.
/// </para>
/// <para>
/// Note that org.apache.lucene.queryparser.classic.QueryParser produces MultiTermQueries using
/// <c>CONSTANT_SCORE_REWRITE</c> by default.
/// </para>
/// </summary>
public abstract class MultiTermQuery : Query
{
    internal readonly string field;
    protected readonly MultiTermQuery.RewriteMethod rewriteMethod;
    /// <summary>
    /// Abstract class that defines how the query is rewritten.
    /// </summary>
    public abstract class RewriteMethod
    {
        public abstract Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query);
        /// <summary>
        /// Returns the <see cref="MultiTermQuery"/>s <see cref="TermsEnum"/>
        /// </summary>
        /// <seealso cref="MultiTermQuery.GetTermsEnum(Terms, AttributeSource)"/>
        protected virtual TermsEnum GetTermsEnum(MultiTermQuery query, Terms terms, AttributeSource atts)
        {
            return query.GetTermsEnum(terms, atts); // allow RewriteMethod subclasses to pull a TermsEnum from the MTQ
        }
    }

    /// <summary>
    /// <para>
    /// A rewrite method where documents are assigned a constant score equal to the query's boost.
    /// Maintains a boolean query-like implementation over the most costly terms while pre-processing
    /// the less costly terms into a filter bitset. Enforces an upper-limit on the number of terms
    /// allowed in the boolean query-like implementation.
    /// </para>
    /// <para>
    /// This method aims to balance the benefits of both <see cref="CONSTANT_SCORE_BOOLEAN_REWRITE"/> and
    /// <see cref="CONSTANT_SCORE_REWRITE"/> by enabling skipping and early termination over costly terms
    /// while limiting the overhead of a BooleanQuery with many terms. It also ensures you cannot hit
    /// <c>lucene.search.IndexSearcher.TooManyClauses</c>. For some use-cases with all low
    /// cost terms, <see cref="CONSTANT_SCORE_REWRITE"/> may be more performant. While for some use-cases
    /// with all high cost terms, <see cref="CONSTANT_SCORE_BOOLEAN_REWRITE"/> may be better.
    /// </para>
    /// </summary>
    public static readonly MultiTermQuery.RewriteMethod CONSTANT_SCORE_BLENDED_REWRITE = new AnonymousRewriteMethod();
    private sealed class AnonymousRewriteMethod : MultiTermQuery.RewriteMethod
    {
        public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return new MultiTermQueryConstantScoreBlendedWrapper<MultiTermQuery>(query);
        }
    }

    /// <summary>
    /// <para>
    /// A rewrite method that first creates a private Filter, by visiting each term in sequence and
    /// marking all docs for that term. Matching documents are assigned a constant score equal to the
    /// query's boost.
    /// </para>
    /// <para>
    /// This method is faster than the BooleanQuery rewrite methods when the number of matched terms
    /// or matched documents is non-trivial. Also, it will never hit an errant <see cref="Lucene.Search.IndexSearcher.TooManyClauses"/> exception.
    /// </para>
    /// </summary>
    public static readonly MultiTermQuery.RewriteMethod CONSTANT_SCORE_REWRITE = new AnonymousRewriteMethod1();
    private sealed class AnonymousRewriteMethod1 : MultiTermQuery.RewriteMethod
    {
        public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return new MultiTermQueryConstantScoreWrapper<MultiTermQuery>(query);
        }
    }

    /// <summary>
    /// <para>
    /// A rewrite method that uses <c>lucene.index.DocValuesType.SORTED</c> / <c>lucene.index.DocValuesType.SORTED_SET</c> doc values to find matching docs through a
    /// post-filtering type approach. This will be very slow if used in isolation, but will likely be
    /// the most performant option when combined with a sparse query clause. All matching docs are
    /// assigned a constant score equal to the query's boost.
    /// </para>
    /// <para>
    /// If you don't have doc values indexed, see the other rewrite methods that rely on postings
    /// alone (e.g., <see cref="CONSTANT_SCORE_BLENDED_REWRITE"/>, <see cref="SCORING_BOOLEAN_REWRITE"/>, etc.
    /// depending on scoring needs).
    /// </para>
    /// </summary>
    public static readonly MultiTermQuery.RewriteMethod DOC_VALUES_REWRITE = new DocValuesRewriteMethod();
    /// <summary>
    /// <para>
    /// A rewrite method that first translates each term into <see cref="Lucene.Search.BooleanClause.Occur.SHOULD"/> clause
    /// in a BooleanQuery, and keeps the scores as computed by the query. Note that typically such
    /// scores are meaningless to the user, and require non-trivial CPU to compute, so it's almost
    /// always better to use <see cref="CONSTANT_SCORE_REWRITE"/> instead.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This rewrite method will hit <see cref="Lucene.Search.IndexSearcher.TooManyClauses"/> if the number
    /// of terms exceeds <see cref="IndexSearcher.GetMaxClauseCount"/>.
    /// </para>
    /// </summary>
    public static readonly MultiTermQuery.RewriteMethod SCORING_BOOLEAN_REWRITE = ScoringRewrite<object>.SCORING_BOOLEAN_REWRITE;
    /// <summary>
    /// <para>
    /// Like <see cref="SCORING_BOOLEAN_REWRITE"/> except scores are not computed. Instead, each matching
    /// document receives a constant score equal to the query's boost.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: This rewrite method will hit <see cref="Lucene.Search.IndexSearcher.TooManyClauses"/> if the number
    /// of terms exceeds <see cref="IndexSearcher.GetMaxClauseCount"/>.
    /// </para>
    /// </summary>
    public static readonly MultiTermQuery.RewriteMethod CONSTANT_SCORE_BOOLEAN_REWRITE = ScoringRewrite<object>.CONSTANT_SCORE_BOOLEAN_REWRITE;
    /// <summary>
    /// <para>
    /// A rewrite method that first translates each term into <see cref="Lucene.Search.BooleanClause.Occur.SHOULD"/> clause
    /// in a BooleanQuery, and keeps the scores as computed by the query.
    /// </para>
    /// <para>
    /// This rewrite method only uses the top scoring terms so it will not overflow the boolean max
    /// clause count.
    /// </para>
    /// </summary>
    public sealed class TopTermsScoringBooleanQueryRewrite : TopTermsRewrite<BooleanQuery.Builder>
    {
        /// <summary>
        /// <para>
        /// Create a TopTermsScoringBooleanQueryRewrite for at most <c>size</c> terms.
        /// </para>
        /// <para>
        /// NOTE: if <see cref="IndexSearcher.GetMaxClauseCount"/> is smaller than <c>size</c>, then
        /// it will be used instead.
        /// </para>
        /// </summary>
        public TopTermsScoringBooleanQueryRewrite(int size) : base(size)
        {
        }

        protected override int GetMaxSize()
        {
            return IndexSearcher.GetMaxClauseCount();
        }

        protected override BooleanQuery.Builder GetTopLevelBuilder()
        {
            return new BooleanQuery.Builder();
        }

        protected override Query Build(BooleanQuery.Builder builder)
        {
            return builder.Build();
        }

        protected override void AddClause(BooleanQuery.Builder topLevel, Term term, int docCount, float boost, TermStates states)
        {
            TermQuery tq = new TermQuery(term, states);
            topLevel.Add(new BoostQuery(tq, boost), BooleanClause.Occur.SHOULD);
        }
    }

    /// <summary>
    /// <para>
    /// A rewrite method that first translates each term into <see cref="Lucene.Search.BooleanClause.Occur.SHOULD"/> clause
    /// in a BooleanQuery, but adjusts the frequencies used for scoring to be blended across the terms,
    /// otherwise the rarest term typically ranks highest (often not useful eg in the set of expanded
    /// terms in a FuzzyQuery).
    /// </para>
    /// <para>
    /// This rewrite method only uses the top scoring terms so it will not overflow the boolean max
    /// clause count.
    /// </para>
    /// </summary>
    public sealed class TopTermsBlendedFreqScoringRewrite : TopTermsRewrite<BlendedTermQuery.Builder>
    {
        /// <summary>
        /// <para>
        /// Create a TopTermsBlendedScoringBooleanQueryRewrite for at most <c>size</c> terms.
        /// </para>
        /// <para>
        /// NOTE: if <see cref="IndexSearcher.GetMaxClauseCount"/> is smaller than <c>size</c>, then
        /// it will be used instead.
        /// </para>
        /// </summary>
        public TopTermsBlendedFreqScoringRewrite(int size) : base(size)
        {
        }

        protected override int GetMaxSize()
        {
            return IndexSearcher.GetMaxClauseCount();
        }

        protected override BlendedTermQuery.Builder GetTopLevelBuilder()
        {
            BlendedTermQuery.Builder builder = new BlendedTermQuery.Builder();
            builder.SetRewriteMethod(BlendedTermQuery.BOOLEAN_REWRITE);
            return builder;
        }

        protected override Query Build(BlendedTermQuery.Builder builder)
        {
            return builder.Build();
        }

        protected override void AddClause(BlendedTermQuery.Builder topLevel, Term term, int docCount, float boost, TermStates states)
        {
            topLevel.Add(term, boost, states);
        }
    }

    /// <summary>
    /// <para>
    /// A rewrite method that first translates each term into <see cref="Lucene.Search.BooleanClause.Occur.SHOULD"/> clause
    /// in a BooleanQuery, but the scores are only computed as the boost.
    /// </para>
    /// <para>
    /// This rewrite method only uses the top scoring terms so it will not overflow the boolean max
    /// clause count.
    /// </para>
    /// </summary>
    public sealed class TopTermsBoostOnlyBooleanQueryRewrite : TopTermsRewrite<BooleanQuery.Builder>
    {
        /// <summary>
        /// <para>
        /// Create a TopTermsBoostOnlyBooleanQueryRewrite for at most <c>size</c> terms.
        /// </para>
        /// <para>
        /// NOTE: if <see cref="IndexSearcher.GetMaxClauseCount"/> is smaller than <c>size</c>, then
        /// it will be used instead.
        /// </para>
        /// </summary>
        public TopTermsBoostOnlyBooleanQueryRewrite(int size) : base(size)
        {
        }

        protected override int GetMaxSize()
        {
            return IndexSearcher.GetMaxClauseCount();
        }

        protected override BooleanQuery.Builder GetTopLevelBuilder()
        {
            return new BooleanQuery.Builder();
        }

        protected override Query Build(BooleanQuery.Builder builder)
        {
            return builder.Build();
        }

        protected override void AddClause(BooleanQuery.Builder topLevel, Term term, int docFreq, float boost, TermStates states)
        {
            Query q = new ConstantScoreQuery(new TermQuery(term, states));
            topLevel.Add(new BoostQuery(q, boost), BooleanClause.Occur.SHOULD);
        }
    }

    /// <summary>
    /// Constructs a query matching terms that cannot be represented with a single Term.
    /// </summary>
    public MultiTermQuery(string field, MultiTermQuery.RewriteMethod rewriteMethod)
    {
        this.field = Objects.RequireNonNull(field, "field must not be null");
        this.rewriteMethod = Objects.RequireNonNull(rewriteMethod, "rewriteMethod must not be null");
    }

    /// <summary>
    /// Returns the field name for this query
    /// </summary>
    public string GetField()
    {
        return field;
    }

    /// <summary>
    /// Construct the enumeration to be used, expanding the pattern term. This method should only be
    /// called if the field exists (ie, implementations can assume the field does exist). This method
    /// should not return null (should instead return <c>TermsEnum.EMPTY</c> if no terms match). The
    /// TermsEnum must already be positioned to the first matching term. The given <see cref="AttributeSource"/> is passed by the <see cref="RewriteMethod"/> to share information between segments,
    /// for example <c>TopTermsRewrite</c> uses it to share maximum competitive boosts
    /// </summary>
    protected abstract TermsEnum GetTermsEnum(Terms terms, AttributeSource atts);
    /// <summary>
    /// Constructs an enumeration that expands the pattern term. This method should only be called if
    /// the field exists (ie, implementations can assume the field does exist). This method never
    /// returns null. The returned TermsEnum is positioned to the first matching term.
    /// </summary>
    public TermsEnum GetTermsEnum(Terms terms)
    {
        return GetTermsEnum(terms, new AttributeSource());
    }

    /// <summary>
    /// Return the number of unique terms contained in this query, if known up-front. If not known, -1
    /// will be returned.
    /// </summary>
    public virtual long GetTermsCount()
    {
        return -1;
    }

    /// <summary>
    /// To rewrite to a simpler form, instead return a simpler enum from <see cref="GetTermsEnum(Terms, AttributeSource)"/>. For example, to rewrite to a single term, return a <see cref="SingleTermsEnum"/>
    /// </summary>
    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return rewriteMethod.Rewrite(indexSearcher, this);
    }

    /// <summary>
    /// </summary>
    /// <returns>the rewrite method used to build the final query</returns>
    public virtual MultiTermQuery.RewriteMethod GetRewriteMethod()
    {
        return rewriteMethod;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = ClassHash();
        result = prime * result + rewriteMethod.GetHashCode();
        result = prime * result + field.GetHashCode();
        return result;
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((MultiTermQuery)other);
    }

    private bool EqualsTo(MultiTermQuery other)
    {
        return rewriteMethod.Equals(other.rewriteMethod) && field.Equals(other.field);
    }
}
