using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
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
public sealed class BlendedTermQuery : Query
{
    /// <summary>
    /// A Builder for {@link BlendedTermQuery}.
    /// </summary>
    public class Builder
    {
        private int numTerms = 0;
        private Term[] terms = new Term[0];
        private float[] boosts = new float[0];
        private TermStates[] contexts = new TermStates[0];
        private Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod = DISJUNCTION_MAX_REWRITE;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Builder()
        {
        }

        /// <summary>
        /// Set the {@link RewriteMethod}. Default is to use {@link
        /// BlendedTermQuery#DISJUNCTION_MAX_REWRITE}.
        /// </summary>
        /// <remarks>@seeRewriteMethod</remarks>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder SetRewriteMethod(Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewiteMethod)
        {
            this.rewriteMethod = rewiteMethod;
            return this;
        }

        /// <summary>
        /// Add a new {@link Term} to this builder, with a default boost of {@code 1}.
        /// </summary>
        /// <remarks>@see#add(Term, float)</remarks>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(Term term)
        {
            return Add(term, 1F);
        }

        /// <summary>
        /// Add a {@link Term} with the provided boost. The higher the boost, the more this term will
        /// contribute to the overall score of the {@link BlendedTermQuery}.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(Term term, float boost)
        {
            return Add(term, boost, null);
        }

        /// <summary>
        /// Expert: Add a {@link Term} with the provided boost and context. This method is useful if you
        /// already have a {@link TermStates} object constructed for the given term.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(Term term, float boost, TermStates context)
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
        /// Build the {@link BlendedTermQuery}.
        /// </summary>
        public virtual BlendedTermQuery Build()
        {
            return new BlendedTermQuery(ArrayUtil.CopyOfSubArray(terms, 0, numTerms), ArrayUtil.CopyOfSubArray(boosts, 0, numTerms), ArrayUtil.CopyOfSubArray(contexts, 0, numTerms), rewriteMethod);
        }
    }

    /// <summary>
    /// A {@link RewriteMethod} defines how queries for individual terms should be merged.
    /// </summary>
    /// <remarks>
    /// @lucene.experimental
    /// @seeBlendedTermQuery#BOOLEAN_REWRITE
    /// @seeBlendedTermQuery.DisjunctionMaxRewrite
    /// </remarks>
    public abstract class RewriteMethod
    {
        /// <summary>
        /// Sole constructor
        /// </summary>
        protected RewriteMethod()
        {
        }

        /// <summary>
        /// Merge the provided sub queries into a single {@link Query} object.
        /// </summary>
        public abstract Query Rewrite(Query[] subQueries);
    }

    /// <summary>
    /// A {@link RewriteMethod} that adds all sub queries to a {@link BooleanQuery}. This {@link
    /// RewriteMethod} is useful when matching on several fields is considered better than having a
    /// good match on a single field.
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod BOOLEAN_REWRITE = new AnonymousOrgApacheLuceneSearchMultiTermQueryRewriteMethod();
    private sealed class AnonymousOrgApacheLuceneSearchMultiTermQueryRewriteMethod : Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod
    {
        public Query Rewrite(Query[] subQueries)
        {
            BooleanQuery.Builder merged = new BooleanQuery.Builder();
            foreach (Query query in subQueries)
            {
                merged.Add(query, Occur.SHOULD);
            }

            return merged.Build();
        }

        public override Org.Apache.Lucene.Search.Query Rewrite(Org.Apache.Lucene.Search.IndexSearcher indexSearcher, Org.Apache.Lucene.Search.MultiTermQuery query)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// A {@link RewriteMethod} that creates a {@link DisjunctionMaxQuery} out of the sub queries. This
    /// {@link RewriteMethod} is useful when having a good match on a single field is considered better
    /// than having average matches on several fields.
    /// </summary>
    public class DisjunctionMaxRewrite : Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod
    {
        private readonly float tieBreakerMultiplier;
        /// <summary>
        /// This {@link RewriteMethod} will create {@link DisjunctionMaxQuery} instances that have the
        /// provided tie breaker.
        /// </summary>
        /// <remarks>@seeDisjunctionMaxQuery</remarks>
        public DisjunctionMaxRewrite(float tieBreakerMultiplier)
        {
            this.tieBreakerMultiplier = tieBreakerMultiplier;
        }

        public virtual Query Rewrite(Query[] subQueries)
        {
            return new DisjunctionMaxQuery(Arrays.AsList(subQueries), tieBreakerMultiplier);
        }

        public override bool Equals(object obj)
        {
            if (obj == null || GetType() != obj.GetType())
            {
                return false;
            }

            DisjunctionMaxRewrite that = (DisjunctionMaxRewrite)(obj);
            return tieBreakerMultiplier == that.tieBreakerMultiplier;
        }

        public override int GetHashCode()
        {
            return 31 * GetType().GetHashCode() + Float.FloatToIntBits(tieBreakerMultiplier);
        }

        public override Org.Apache.Lucene.Search.Query Rewrite(Org.Apache.Lucene.Search.IndexSearcher indexSearcher, Org.Apache.Lucene.Search.MultiTermQuery query)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// {@link DisjunctionMaxRewrite} instance with a tie-breaker of {@code 0.01}.
    /// </summary>
    public static readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod DISJUNCTION_MAX_REWRITE = new DisjunctionMaxRewrite(0.01F);
    private readonly Term[] terms;
    private readonly float[] boosts;
    private readonly TermStates[] contexts;
    private readonly Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod;
    private BlendedTermQuery(Term[] terms, float[] boosts, TermStates[] contexts, Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod)
    {
        if (!(terms.Length == boosts.Length))
            Debug.Fail("terms.length==boosts.length");
        if (!(terms.Length == contexts.Length))
            Debug.Fail("terms.length==contexts.length");
        this.terms = terms;
        this.boosts = boosts;
        this.contexts = contexts;
        this.rewriteMethod = rewriteMethod;
        // we sort terms so that equals/hashcode does not rely on the order
        new AnonymousInPlaceMergeSorter(this).Sort(0, terms.Length);
    }

    private sealed class AnonymousInPlaceMergeSorter : InPlaceMergeSorter
    {
        protected void Swap(int i, int j)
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

        protected int Compare(int i, int j)
        {
            return this.pclass.terms[i].CompareTo(this.pclass.terms[j]);
        }

        private readonly BlendedTermQuery pclass;
        public AnonymousInPlaceMergeSorter(BlendedTermQuery pclass)
        {
            this.pclass = pclass;
        }
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast(other));
    }

    private bool EqualsTo(BlendedTermQuery other)
    {
        return DummyArrays.Equals(terms, other.terms) && DummyArrays.Equals(contexts, other.contexts) && DummyArrays.Equals(boosts, other.boosts) && rewriteMethod.Equals(other.rewriteMethod);
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = 31 * h + DummyArrays.GetHashCode(terms);
        h = 31 * h + DummyArrays.GetHashCode(contexts);
        h = 31 * h + DummyArrays.GetHashCode(boosts);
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
        Term[] termsToVisit = DummyArrays.Stream(terms).Filter(((t) => visitor.AcceptField(t.Field()))).ToArray<Term[]>();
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

            TermState termState = supplier.Get();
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