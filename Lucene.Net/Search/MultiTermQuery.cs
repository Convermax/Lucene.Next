using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanQuery;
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
public abstract class MultiTermQuery : Query
{
    protected readonly string field;
    protected readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod;
    /// <summary>
    /// Abstract class that defines how the query is rewritten.
    /// </summary>
    public abstract class RewriteMethod
    {
        public abstract Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query);
        /// <summary>
        /// Returns the {@link MultiTermQuery}s {@link TermsEnum}
        /// </summary>
        /// <remarks>@seeMultiTermQuery#getTermsEnum(Terms, AttributeSource)</remarks>
        protected virtual Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(MultiTermQuery query, Terms terms, AttributeSource atts)
        {
            return query.GetTermsEnum(terms, atts); // allow RewriteMethod subclasses to pull a TermsEnum from the MTQ
        }
    }

    /// <summary>
    /// A rewrite method where documents are assigned a constant score equal to the query's boost.
    /// Maintains a boolean query-like implementation over the most costly terms while pre-processing
    /// the less costly terms into a filter bitset. Enforces an upper-limit on the number of terms
    /// allowed in the boolean query-like implementation.
    /// 
    /// <p>This method aims to balance the benefits of both {@link #CONSTANT_SCORE_BOOLEAN_REWRITE} and
    /// {@link #CONSTANT_SCORE_REWRITE} by enabling skipping and early termination over costly terms
    /// while limiting the overhead of a BooleanQuery with many terms. It also ensures you cannot hit
    /// {@link org.apache.lucene.search.IndexSearcher.TooManyClauses}. For some use-cases with all low
    /// cost terms, {@link #CONSTANT_SCORE_REWRITE} may be more performant. While for some use-cases
    /// with all high cost terms, {@link #CONSTANT_SCORE_BOOLEAN_REWRITE} may be better.
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod CONSTANT_SCORE_BLENDED_REWRITE = new AnonymousOrgApacheLuceneSearchMultiTermQueryRewriteMethod();
    private sealed class AnonymousOrgApacheLuceneSearchMultiTermQueryRewriteMethod : Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod
    {
        public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return new MultiTermQueryConstantScoreBlendedWrapper(query);
        }
    }

    /// <summary>
    /// A rewrite method that first creates a private Filter, by visiting each term in sequence and
    /// marking all docs for that term. Matching documents are assigned a constant score equal to the
    /// query's boost.
    /// 
    /// <p>This method is faster than the BooleanQuery rewrite methods when the number of matched terms
    /// or matched documents is non-trivial. Also, it will never hit an errant {@link
    /// IndexSearcher.TooManyClauses} exception.
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod CONSTANT_SCORE_REWRITE = new AnonymousOrgApacheLuceneSearchMultiTermQueryRewriteMethod1();
    private sealed class AnonymousOrgApacheLuceneSearchMultiTermQueryRewriteMethod1 : Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod
    {
        public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return new MultiTermQueryConstantScoreWrapper(query);
        }
    }

    /// <summary>
    /// A rewrite method that uses {@link org.apache.lucene.index.DocValuesType#SORTED} / {@link
    /// org.apache.lucene.index.DocValuesType#SORTED_SET} doc values to find matching docs through a
    /// post-filtering type approach. This will be very slow if used in isolation, but will likely be
    /// the most performant option when combined with a sparse query clause. All matching docs are
    /// assigned a constant score equal to the query's boost.
    /// 
    /// <p>If you don't have doc values indexed, see the other rewrite methods that rely on postings
    /// alone (e.g., {@link #CONSTANT_SCORE_BLENDED_REWRITE}, {@link #SCORING_BOOLEAN_REWRITE}, etc.
    /// depending on scoring needs).
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod DOC_VALUES_REWRITE = new DocValuesRewriteMethod();
    /// <summary>
    /// A rewrite method that first translates each term into {@link BooleanClause.Occur#SHOULD} clause
    /// in a BooleanQuery, and keeps the scores as computed by the query. Note that typically such
    /// scores are meaningless to the user, and require non-trivial CPU to compute, so it's almost
    /// always better to use {@link #CONSTANT_SCORE_REWRITE} instead.
    /// 
    /// <p><b>NOTE</b>: This rewrite method will hit {@link IndexSearcher.TooManyClauses} if the number
    /// of terms exceeds {@link IndexSearcher#getMaxClauseCount}.
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod SCORING_BOOLEAN_REWRITE = ScoringRewrite.SCORING_BOOLEAN_REWRITE;
    /// <summary>
    /// Like {@link #SCORING_BOOLEAN_REWRITE} except scores are not computed. Instead, each matching
    /// document receives a constant score equal to the query's boost.
    /// 
    /// <p><b>NOTE</b>: This rewrite method will hit {@link IndexSearcher.TooManyClauses} if the number
    /// of terms exceeds {@link IndexSearcher#getMaxClauseCount}.
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod CONSTANT_SCORE_BOOLEAN_REWRITE = ScoringRewrite.CONSTANT_SCORE_BOOLEAN_REWRITE;
    /// <summary>
    /// A rewrite method that first translates each term into {@link BooleanClause.Occur#SHOULD} clause
    /// in a BooleanQuery, and keeps the scores as computed by the query.
    /// 
    /// <p>This rewrite method only uses the top scoring terms so it will not overflow the boolean max
    /// clause count.
    /// </summary>
    public sealed class TopTermsScoringBooleanQueryRewrite : TopTermsRewrite<BooleanQuery.Builder>
    {
        /// <summary>
        /// Create a TopTermsScoringBooleanQueryRewrite for at most <code>size</code> terms.
        /// 
        /// <p>NOTE: if {@link IndexSearcher#getMaxClauseCount} is smaller than <code>size</code>, then
        /// it will be used instead.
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

        protected override Query Build(Org.Apache.Lucene.Search.BooleanQuery.Builder builder)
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
    /// A rewrite method that first translates each term into {@link BooleanClause.Occur#SHOULD} clause
    /// in a BooleanQuery, but adjusts the frequencies used for scoring to be blended across the terms,
    /// otherwise the rarest term typically ranks highest (often not useful eg in the set of expanded
    /// terms in a FuzzyQuery).
    /// 
    /// <p>This rewrite method only uses the top scoring terms so it will not overflow the boolean max
    /// clause count.
    /// </summary>
    public sealed class TopTermsBlendedFreqScoringRewrite : TopTermsRewrite<BlendedTermQuery.Builder>
    {
        /// <summary>
        /// Create a TopTermsBlendedScoringBooleanQueryRewrite for at most <code>size</code> terms.
        /// 
        /// <p>NOTE: if {@link IndexSearcher#getMaxClauseCount} is smaller than <code>size</code>, then
        /// it will be used instead.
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
    /// A rewrite method that first translates each term into {@link BooleanClause.Occur#SHOULD} clause
    /// in a BooleanQuery, but the scores are only computed as the boost.
    /// 
    /// <p>This rewrite method only uses the top scoring terms so it will not overflow the boolean max
    /// clause count.
    /// </summary>
    public sealed class TopTermsBoostOnlyBooleanQueryRewrite : TopTermsRewrite<BooleanQuery.Builder>
    {
        /// <summary>
        /// Create a TopTermsBoostOnlyBooleanQueryRewrite for at most <code>size</code> terms.
        /// 
        /// <p>NOTE: if {@link IndexSearcher#getMaxClauseCount} is smaller than <code>size</code>, then
        /// it will be used instead.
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
    public MultiTermQuery(string field, Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod)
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
    /// should not return null (should instead return {@link TermsEnum#EMPTY} if no terms match). The
    /// TermsEnum must already be positioned to the first matching term. The given {@link
    /// AttributeSource} is passed by the {@link RewriteMethod} to share information between segments,
    /// for example {@link TopTermsRewrite} uses it to share maximum competitive boosts
    /// </summary>
    protected abstract Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(Terms terms, AttributeSource atts);
    /// <summary>
    /// Constructs an enumeration that expands the pattern term. This method should only be called if
    /// the field exists (ie, implementations can assume the field does exist). This method never
    /// returns null. The returned TermsEnum is positioned to the first matching term.
    /// </summary>
    public Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(Terms terms)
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
    /// To rewrite to a simpler form, instead return a simpler enum from {@link #getTermsEnum(Terms,
    /// AttributeSource)}. For example, to rewrite to a single term, return a {@link SingleTermsEnum}
    /// </summary>
    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return rewriteMethod.Rewrite(indexSearcher, this);
    }

    /// <summary>
    /// </summary>
    /// <returns>the rewrite method used to build the final query</returns>
    public virtual Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod GetRewriteMethod()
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

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast(other));
    }

    private bool EqualsTo(MultiTermQuery other)
    {
        return rewriteMethod.Equals(other.rewriteMethod) && field.Equals(other.field);
    }
}