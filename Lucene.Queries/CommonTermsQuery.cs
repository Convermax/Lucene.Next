using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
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

namespace Lucene.Queries;
public class CommonTermsQuery : Query
{
    /*
     * TODO maybe it would make sense to abstract this even further and allow to
     * rewrite to dismax rather than boolean. Yet, this can already be subclassed
     * to do so.
     */
    protected readonly IList<Term> terms = new List<Term>();
    protected readonly float maxTermFrequency;
    protected readonly Lucene.Search.BooleanClause.Occur lowFreqOccur;
    protected readonly Lucene.Search.BooleanClause.Occur highFreqOccur;
    protected float lowFreqBoost = 1.0F;
    protected float highFreqBoost = 1.0F;
    protected float lowFreqMinNrShouldMatch = 0;
    protected float highFreqMinNrShouldMatch = 0;
    /// <summary>
    /// Creates a new {@link CommonTermsQuery}
    /// </summary>
    /// <param name = "highFreqOccur">{@link Occur} used for high frequency terms</param>
    /// <param name = "lowFreqOccur">{@link Occur} used for low frequency terms</param>
    /// <param name = "maxTermFrequency">a value in [0..1) (or absolute number &gt;=1) representing the maximum
    ///     threshold of a terms document frequency to be considered a low frequency term.</param>
    /// <exception cref = "IllegalArgumentException">if {@link Occur#MUST_NOT} is pass as lowFreqOccur or
    ///     highFreqOccur</exception>
    public CommonTermsQuery(Lucene.Search.BooleanClause.Occur highFreqOccur, Lucene.Search.BooleanClause.Occur lowFreqOccur, float maxTermFrequency)
    {
        if (highFreqOccur == Occur.MUST_NOT)
        {
            throw new ArgumentException("highFreqOccur should be MUST or SHOULD but was MUST_NOT");
        }

        if (lowFreqOccur == Occur.MUST_NOT)
        {
            throw new ArgumentException("lowFreqOccur should be MUST or SHOULD but was MUST_NOT");
        }

        this.highFreqOccur = highFreqOccur;
        this.lowFreqOccur = lowFreqOccur;
        this.maxTermFrequency = maxTermFrequency;
    }

    /// <summary>
    /// Adds a term to the {@link CommonTermsQuery}
    /// </summary>
    /// <param name = "term">the term to add</param>
    public virtual void Add(Term term)
    {
        if (term == null)
        {
            throw new ArgumentException("Term must not be null");
        }

        this.terms.Add(term);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        IndexReader reader = indexSearcher.GetIndexReader();
        if (this.terms.IsEmpty())
        {
            return new MatchNoDocsQuery("CommonTermsQuery with no terms");
        }
        else if (this.terms.Count == 1)
        {
            return NewTermQuery(this.terms[0], null);
        }

        IList<LeafReaderContext> leaves = reader.Leaves();
        int maxDoc = reader.MaxDoc();
        TermStates[] contextArray = new TermStates[terms.Count];
        Term[] queryTerms = this.terms.ToArray();
        CollectTermStates(reader, leaves, contextArray, queryTerms);
        return BuildQuery(maxDoc, contextArray, queryTerms);
    }

    public override void Visit(QueryVisitor visitor)
    {
        Term[] selectedTerms = terms.Stream().Filter(((t) => visitor.AcceptField(t.Field()))).ToArray();
        if (selectedTerms.Length > 0)
        {
            QueryVisitor v = visitor.GetSubVisitor(Occur.SHOULD, this);
            v.ConsumeTerms(this, selectedTerms);
        }
    }

    protected virtual int CalcLowFreqMinimumNumberShouldMatch(int numOptional)
    {
        return MinNrShouldMatch(lowFreqMinNrShouldMatch, numOptional);
    }

    protected virtual int CalcHighFreqMinimumNumberShouldMatch(int numOptional)
    {
        return MinNrShouldMatch(highFreqMinNrShouldMatch, numOptional);
    }

    private int MinNrShouldMatch(float minNrShouldMatch, int numOptional)
    {
        if (minNrShouldMatch >= 1.0F || minNrShouldMatch == 0.0F)
        {
            return (int)(minNrShouldMatch);
        }

        return (int)MathUtils.Round(minNrShouldMatch * numOptional);
    }

    protected virtual Query BuildQuery(int maxDoc, TermStates[] contextArray, Term[] queryTerms)
    {
        IList<Query> lowFreqQueries = new List<Query>();
        IList<Query> highFreqQueries = new List<Query>();
        for (int i = 0; i < queryTerms.Length; i++)
        {
            TermStates termStates = contextArray[i];
            if (termStates == null)
            {
                lowFreqQueries.Add(NewTermQuery(queryTerms[i], null));
            }
            else
            {
                if ((maxTermFrequency >= 1F && termStates.DocFreq() > maxTermFrequency) || (termStates.DocFreq() > (int)(Math.Ceiling(maxTermFrequency * (float)(maxDoc)))))
                {
                    highFreqQueries.Add(NewTermQuery(queryTerms[i], termStates));
                }
                else
                {
                    lowFreqQueries.Add(NewTermQuery(queryTerms[i], termStates));
                }
            }
        }

        int numLowFreqClauses = lowFreqQueries.Count;
        int numHighFreqClauses = highFreqQueries.Count;
        Lucene.Search.BooleanClause.Occur lowFreqOccur = this.lowFreqOccur;
        Lucene.Search.BooleanClause.Occur highFreqOccur = this.highFreqOccur;
        int lowFreqMinShouldMatch = 0;
        int highFreqMinShouldMatch = 0;
        if (lowFreqOccur == Occur.SHOULD && numLowFreqClauses > 0)
        {
            lowFreqMinShouldMatch = CalcLowFreqMinimumNumberShouldMatch(numLowFreqClauses);
        }

        if (highFreqOccur == Occur.SHOULD && numHighFreqClauses > 0)
        {
            highFreqMinShouldMatch = CalcHighFreqMinimumNumberShouldMatch(numHighFreqClauses);
        }

        if (lowFreqQueries.IsEmpty())
        {
            /*
             * if lowFreq is empty we rewrite the high freq terms in a conjunction to
             * prevent slow queries.
             */
            if (highFreqMinShouldMatch == 0 && highFreqOccur != Occur.MUST)
            {
                highFreqOccur = Occur.MUST;
            }
        }

        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        if (lowFreqQueries.IsEmpty() == false)
        {
            BooleanQuery.Builder lowFreq = new BooleanQuery.Builder();
            foreach (Query query in lowFreqQueries)
            {
                lowFreq.Add(query, lowFreqOccur);
            }

            lowFreq.SetMinimumNumberShouldMatch(lowFreqMinShouldMatch);
            Query lowFreqQuery = lowFreq.Build();
            builder.Add(new BoostQuery(lowFreqQuery, lowFreqBoost), Occur.MUST);
        }

        if (highFreqQueries.IsEmpty() == false)
        {
            BooleanQuery.Builder highFreq = new BooleanQuery.Builder();
            foreach (Query query in highFreqQueries)
            {
                highFreq.Add(query, highFreqOccur);
            }

            highFreq.SetMinimumNumberShouldMatch(highFreqMinShouldMatch);
            Query highFreqQuery = highFreq.Build();
            builder.Add(new BoostQuery(highFreqQuery, highFreqBoost), Occur.SHOULD);
        }

        return builder.Build();
    }

    public virtual void CollectTermStates(IndexReader reader, IList<LeafReaderContext> leaves, TermStates[] contextArray, Term[] queryTerms)
    {
        Lucene.Index.TermsEnum termsEnum = null;
        foreach (LeafReaderContext context in leaves)
        {
            for (int i = 0; i < queryTerms.Length; i++)
            {
                Term term = queryTerms[i];
                TermStates termStates = contextArray[i];
                Terms terms = context.Reader().Terms(term.Field());
                if (terms == null)
                {
                    // field does not exist
                    continue;
                }

                termsEnum = terms.GetEnumerator();
                if (Asserts.Enabled && !(termsEnum != null))
                    throw new InvalidOperationException("termsEnum!=null");
                if (termsEnum == TermsEnum.EMPTY)
                    continue;
                if (termsEnum.SeekExact(term.Bytes()))
                {
                    if (termStates == null)
                    {
                        contextArray[i] = new TermStates(reader.GetContext(), termsEnum.TermState(), context.ord, termsEnum.DocFreq(), termsEnum.TotalTermFreq());
                    }
                    else
                    {
                        termStates.Register(termsEnum.TermState(), context.ord, termsEnum.DocFreq(), termsEnum.TotalTermFreq());
                    }
                }
            }
        }
    }

    /// <summary>
    /// Specifies a minimum number of the low frequent optional BooleanClauses which must be satisfied
    /// in order to produce a match on the low frequency terms query part. This method accepts a float
    /// value in the range [0..1) as a fraction of the actual query terms in the low frequent clause or
    /// a number <code>&gt;=1</code> as an absolute number of clauses that need to match.
    /// 
    /// <p>By default no optional clauses are necessary for a match (unless there are no required
    /// clauses). If this method is used, then the specified number of clauses is required.
    /// </summary>
    /// <param name = "min">the number of optional clauses that must match</param>
    public virtual void SetLowFreqMinimumNumberShouldMatch(float min)
    {
        this.lowFreqMinNrShouldMatch = min;
    }

    /// <summary>
    /// Gets the minimum number of the optional low frequent BooleanClauses which must be satisfied.
    /// </summary>
    public virtual float GetLowFreqMinimumNumberShouldMatch()
    {
        return lowFreqMinNrShouldMatch;
    }

    /// <summary>
    /// Specifies a minimum number of the high frequent optional BooleanClauses which must be satisfied
    /// in order to produce a match on the low frequency terms query part. This method accepts a float
    /// value in the range [0..1) as a fraction of the actual query terms in the low frequent clause or
    /// a number <code>&gt;=1</code> as an absolute number of clauses that need to match.
    /// 
    /// <p>By default no optional clauses are necessary for a match (unless there are no required
    /// clauses). If this method is used, then the specified number of clauses is required.
    /// </summary>
    /// <param name = "min">the number of optional clauses that must match</param>
    public virtual void SetHighFreqMinimumNumberShouldMatch(float min)
    {
        this.highFreqMinNrShouldMatch = min;
    }

    /// <summary>
    /// Gets the minimum number of the optional high frequent BooleanClauses which must be satisfied.
    /// </summary>
    public virtual float GetHighFreqMinimumNumberShouldMatch()
    {
        return highFreqMinNrShouldMatch;
    }

    /// <summary>
    /// Gets the list of terms.
    /// </summary>
    public virtual IList<Term> GetTerms()
    {
        return Collections.UnmodifiableList(terms);
    }

    /// <summary>
    /// Gets the maximum threshold of a terms document frequency to be considered a low frequency term.
    /// </summary>
    public virtual float GetMaxTermFrequency()
    {
        return maxTermFrequency;
    }

    /// <summary>
    /// Gets the {@link Occur} used for low frequency terms.
    /// </summary>
    public virtual Lucene.Search.BooleanClause.Occur GetLowFreqOccur()
    {
        return lowFreqOccur;
    }

    /// <summary>
    /// Gets the {@link Occur} used for high frequency terms.
    /// </summary>
    public virtual Lucene.Search.BooleanClause.Occur GetHighFreqOccur()
    {
        return highFreqOccur;
    }

    /// <summary>
    /// Gets the boost used for low frequency terms.
    /// </summary>
    public virtual float GetLowFreqBoost()
    {
        return lowFreqBoost;
    }

    /// <summary>
    /// Gets the boost used for high frequency terms.
    /// </summary>
    public virtual float GetHighFreqBoost()
    {
        return highFreqBoost;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        bool needParens = (GetLowFreqMinimumNumberShouldMatch() > 0);
        if (needParens)
        {
            buffer.Append("(");
        }

        for (int i = 0; i < terms.Count; i++)
        {
            Term t = terms[i];
            buffer.Append(NewTermQuery(t, null).ToString());
            if (i != terms.Count - 1)
                buffer.Append(", ");
        }

        if (needParens)
        {
            buffer.Append(")");
        }

        if (GetLowFreqMinimumNumberShouldMatch() > 0 || GetHighFreqMinimumNumberShouldMatch() > 0)
        {
            buffer.Append('~');
            buffer.Append("(");
            buffer.Append(GetLowFreqMinimumNumberShouldMatch());
            buffer.Append(GetHighFreqMinimumNumberShouldMatch());
            buffer.Append(")");
        }

        return buffer.ToString();
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = ClassHash();
        result = prime * result + FloatUtils.FloatToIntBits(highFreqBoost);
        result = prime * result + highFreqOccur.GetHashCode();
        result = prime * result + lowFreqOccur.GetHashCode();
        result = prime * result + FloatUtils.FloatToIntBits(lowFreqBoost);
        result = prime * result + FloatUtils.FloatToIntBits(maxTermFrequency);
        result = prime * result + FloatUtils.FloatToIntBits(lowFreqMinNrShouldMatch);
        result = prime * result + FloatUtils.FloatToIntBits(highFreqMinNrShouldMatch);
        result = prime * result + Objects.Hash(terms);
        return result;
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((CommonTermsQuery)(other));
    }

    private bool EqualsTo(CommonTermsQuery other)
    {
        return FloatUtils.FloatToIntBits(highFreqBoost) == FloatUtils.FloatToIntBits(other.highFreqBoost) && highFreqOccur == other.highFreqOccur && lowFreqOccur == other.lowFreqOccur && FloatUtils.FloatToIntBits(lowFreqBoost) == FloatUtils.FloatToIntBits(other.lowFreqBoost) && FloatUtils.FloatToIntBits(maxTermFrequency) == FloatUtils.FloatToIntBits(other.maxTermFrequency) && lowFreqMinNrShouldMatch == other.lowFreqMinNrShouldMatch && highFreqMinNrShouldMatch == other.highFreqMinNrShouldMatch && Objects.Equals(terms, other.terms);
    }

    /// <summary>
    /// Builds a new TermQuery instance.
    /// 
    /// <p>This is intended for subclasses that wish to customize the generated queries.
    /// </summary>
    /// <param name = "term">term</param>
    /// <param name = "termStates">the TermStates to be used to create the low level term query. Can be <code>
    ///     null</code>.</param>
    /// <returns>new TermQuery instance</returns>
    protected virtual Query NewTermQuery(Term term, TermStates termStates)
    {
        return termStates == null ? new TermQuery(term) : new TermQuery(term, termStates);
    }
}