using Lucene.Analysis;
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

namespace Lucene.Queries.Mlt;
public class MoreLikeThisQuery : Query
{
    private string likeText;
    private string[] moreLikeFields;
    private Analyzer analyzer;
    private readonly string fieldName;
    private float percentTermsToMatch = 0.3F;
    private int minTermFrequency = 1;
    private int maxQueryTerms = 5;
    private HashSet<object> stopWords = null;
    private int minDocFreq = -1;
    /// <summary>
    /// </summary>
    /// <param name = "moreLikeFields">fields used for similarity measure</param>
    public MoreLikeThisQuery(string likeText, string[] moreLikeFields, Analyzer analyzer, string fieldName)
    {
        this.likeText = Objects.RequireNonNull(likeText);
        this.moreLikeFields = Objects.RequireNonNull(moreLikeFields);
        this.analyzer = Objects.RequireNonNull(analyzer);
        this.fieldName = Objects.RequireNonNull(fieldName);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        MoreLikeThis mlt = new MoreLikeThis(indexSearcher.GetIndexReader());
        mlt.SetFieldNames(moreLikeFields);
        mlt.SetAnalyzer(analyzer);
        mlt.SetMinTermFreq(minTermFrequency);
        if (minDocFreq >= 0)
        {
            mlt.SetMinDocFreq(minDocFreq);
        }

        mlt.SetMaxQueryTerms(maxQueryTerms);
        mlt.SetStopWords(stopWords);
        BooleanQuery bq = (BooleanQuery)(mlt.Like(fieldName, new System.IO.StringReader(likeText)));
        BooleanQuery.Builder newBq = new BooleanQuery.Builder();
        foreach (BooleanClause clause in bq)
        {
            newBq.Add(clause);
        }

        // make at least half the terms match
        newBq.SetMinimumNumberShouldMatch((int)((bq.Clauses().Count * percentTermsToMatch)));
        return newBq.Build();
    }

    /* (non-Javadoc)
     * @see org.apache.lucene.search.Query#toString(java.lang.String)
     */
    public override string ToString(string field)
    {
        return "like:" + likeText;
    }

    public virtual float GetPercentTermsToMatch()
    {
        return percentTermsToMatch;
    }

    public virtual void SetPercentTermsToMatch(float percentTermsToMatch)
    {
        this.percentTermsToMatch = percentTermsToMatch;
    }

    public virtual Analyzer GetAnalyzer()
    {
        return analyzer;
    }

    public virtual void SetAnalyzer(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    public virtual string GetLikeText()
    {
        return likeText;
    }

    public virtual void SetLikeText(string likeText)
    {
        this.likeText = likeText;
    }

    public virtual int GetMaxQueryTerms()
    {
        return maxQueryTerms;
    }

    public virtual void SetMaxQueryTerms(int maxQueryTerms)
    {
        this.maxQueryTerms = maxQueryTerms;
    }

    public virtual int GetMinTermFrequency()
    {
        return minTermFrequency;
    }

    public virtual void SetMinTermFrequency(int minTermFrequency)
    {
        this.minTermFrequency = minTermFrequency;
    }

    public virtual string[] GetMoreLikeFields()
    {
        return moreLikeFields;
    }

    public virtual void SetMoreLikeFields(string[] moreLikeFields)
    {
        this.moreLikeFields = moreLikeFields;
    }

    public virtual HashSet<object> GetStopWords()
    {
        return stopWords;
    }

    public virtual void SetStopWords(HashSet<object> stopWords)
    {
        this.stopWords = stopWords;
    }

    public virtual int GetMinDocFreq()
    {
        return minDocFreq;
    }

    public virtual void SetMinDocFreq(int minDocFreq)
    {
        this.minDocFreq = minDocFreq;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = ClassHash();
        result = prime * result + Objects.Hash(analyzer, fieldName, likeText, stopWords);
        result = prime * result + maxQueryTerms;
        result = prime * result + minDocFreq;
        result = prime * result + minTermFrequency;
        result = prime * result + DummyArrays.GetHashCode(moreLikeFields);
        result = prime * result + FloatUtils.FloatToIntBits(percentTermsToMatch);
        return result;
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast<MoreLikeThisQuery>(other));
    }

    private bool EqualsTo(MoreLikeThisQuery other)
    {
        return maxQueryTerms == other.maxQueryTerms && minDocFreq == other.minDocFreq && minTermFrequency == other.minTermFrequency && FloatUtils.FloatToIntBits(percentTermsToMatch) == FloatUtils.FloatToIntBits(other.percentTermsToMatch) && analyzer.Equals(other.analyzer) && fieldName.Equals(other.fieldName) && likeText.Equals(other.likeText) && DummyArrays.Equals(moreLikeFields, other.moreLikeFields) && Objects.Equals(stopWords, other.stopWords);
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }
}