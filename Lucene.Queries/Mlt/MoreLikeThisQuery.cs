using Lucene.Analysis;
using Lucene.Search;

namespace Lucene.Queries.Mlt;

/// <summary>
/// A simple wrapper for MoreLikeThis for use in scenarios where a Query object is required eg in
/// custom QueryParser extensions. At query.rewrite() time the reader is used to construct the actual
/// MoreLikeThis object and obtain the real Query object.
/// </summary>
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
        MoreLikeThis mlt = new MoreLikeThis(indexSearcher.IndexReader);
        mlt.SetFieldNames(moreLikeFields);
        mlt.Analyzer = analyzer;
        mlt.MinTermFreq = minTermFrequency;
        if (minDocFreq >= 0)
        {
            mlt.MinDocFreq = minDocFreq;
        }

        mlt.MaxQueryTerms = maxQueryTerms;
        mlt.SetStopWords(stopWords);
        BooleanQuery bq = (BooleanQuery)mlt.Like(fieldName, new StringReader(likeText));
        BooleanQuery.Builder newBq = new BooleanQuery.Builder();
        foreach (BooleanClause clause in bq)
        {
            newBq.Add(clause);
        }

        // make at least half the terms match
        newBq.SetMinimumNumberShouldMatch((int)(bq.Clauses.Count * percentTermsToMatch));
        return newBq.Build();
    }

    /* (non-Javadoc)
     * @see org.apache.lucene.search.Query#toString(java.lang.String)
     */
    public override string ToString(string field)
    {
        return "like:" + likeText;
    }

    public virtual float PercentTermsToMatch
    {
        get => percentTermsToMatch;
        set => this.percentTermsToMatch = value;
    }

    public virtual Analyzer Analyzer
    {
        get => analyzer;
        set => this.analyzer = value;
    }

    public virtual string LikeText
    {
        get => likeText;
        set => this.likeText = value;
    }

    public virtual int MaxQueryTerms
    {
        get => maxQueryTerms;
        set => this.maxQueryTerms = value;
    }

    public virtual int MinTermFrequency
    {
        get => minTermFrequency;
        set => this.minTermFrequency = value;
    }

    public virtual string[] MoreLikeFields
    {
        get => moreLikeFields;
        set => this.moreLikeFields = value;
    }

    public virtual HashSet<object> GetStopWords()
    {
        return stopWords;
    }

    public virtual void SetStopWords(HashSet<object> stopWords)
    {
        this.stopWords = stopWords;
    }

    public virtual int MinDocFreq
    {
        get => minDocFreq;
        set => this.minDocFreq = value;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = ClassHash;
        result = prime * result + Objects.Hash(analyzer, fieldName, likeText, stopWords);
        result = prime * result + maxQueryTerms;
        result = prime * result + minDocFreq;
        result = prime * result + minTermFrequency;
        result = prime * result + Arrays.GetHashCode(moreLikeFields);
        result = prime * result + FloatUtils.FloatToIntBits(percentTermsToMatch);
        return result;
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((MoreLikeThisQuery)other);
    }

    private bool EqualsTo(MoreLikeThisQuery other)
    {
        return maxQueryTerms == other.maxQueryTerms && minDocFreq == other.minDocFreq && minTermFrequency == other.minTermFrequency && FloatUtils.FloatToIntBits(percentTermsToMatch) == FloatUtils.FloatToIntBits(other.percentTermsToMatch) && analyzer.Equals(other.analyzer) && fieldName.Equals(other.fieldName) && likeText.Equals(other.likeText) && Arrays.Equals(moreLikeFields, other.moreLikeFields) && Objects.Equals(stopWords, other.stopWords);
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }
}
