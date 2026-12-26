using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Index.Memory;
using Lucene.Queries.Spans;

namespace Lucene.Search.Highlight;

/// <summary>
/// <see cref="IScorer"/> implementation which scores text fragments by the number of unique query terms
/// found. This class converts appropriate <see cref="Query"/>s to <see cref="SpanQuery"/>s and attempts to score
/// only those terms that participated in generating the 'hit' on the document.
/// </summary>
public class QueryScorer : IScorer
{
    private float totalScore;
    private HashSet<string> foundTerms;
    private IDictionary<string, WeightedSpanTerm> fieldWeightedSpanTerms;
    private float maxTermWeight;
    private int position = -1;
    private string defaultField;
    private ICharTermAttribute termAtt;
    private IPositionIncrementAttribute posIncAtt;
    private bool expandMultiTermQuery = true;
    private Query query;
    private string field;
    private IndexReader reader;
    private bool skipInitExtractor;
    private bool wrapToCaching = true;
    private int maxCharsToAnalyze;
    private bool usePayloads = false;

    /// <param name="query">Query to use for highlighting</param>
    public QueryScorer(Query query)
    {
        Init(query, null, null, true);
    }

    /// <param name="query">Query to use for highlighting</param>
    /// <param name="field">Field to highlight - pass null to ignore fields</param>
    public QueryScorer(Query query, string field)
    {
        Init(query, field, null, true);
    }

    /// <param name="query">Query to use for highlighting</param>
    /// <param name="field">Field to highlight - pass null to ignore fields</param>
    /// <param name="reader"><see cref="IndexReader"/> to use for quasi tf/idf scoring</param>
    public QueryScorer(Query query, IndexReader reader, string field)
    {
        Init(query, field, reader, true);
    }

    /// <param name="query">to use for highlighting</param>
    /// <param name="reader"><see cref="IndexReader"/> to use for quasi tf/idf scoring</param>
    /// <param name="field">to highlight - pass null to ignore fields</param>
    public QueryScorer(Query query, IndexReader reader, string field, string defaultField)
    {
        this.defaultField = defaultField;
        Init(query, field, reader, true);
    }

    /// <param name="defaultField">- The default field for queries with the field name unspecified</param>
    public QueryScorer(Query query, string field, string defaultField)
    {
        this.defaultField = defaultField;
        Init(query, field, null, true);
    }

    /// <param name="weightedTerms">an array of pre-created <see cref="WeightedSpanTerm"/>s</param>
    public QueryScorer(WeightedSpanTerm[] weightedTerms)
    {
        this.fieldWeightedSpanTerms = new Dictionary<string, WeightedSpanTerm>(weightedTerms.Length);

        foreach (WeightedSpanTerm weightedTerm in weightedTerms)
        {
            WeightedSpanTerm existingTerm = fieldWeightedSpanTerms.GetOrDefault(weightedTerm.term, null);

            if ((existingTerm == null) || (existingTerm.weight < weightedTerm.weight))
            {
                // if a term is defined more than once, always use the highest
                // scoring weight
                fieldWeightedSpanTerms.Put(weightedTerm.term, weightedTerm);
                maxTermWeight = Math.Max(maxTermWeight, weightedTerm.Weight);
            }
        }

        skipInitExtractor = true;
    }

    /*
    * (non-Javadoc)
    *
    * @see org.apache.lucene.search.highlight.Scorer#getFragmentScore()
    */
    public virtual float FragmentScore => totalScore;

    /// <returns>The highest weighted term (useful for passing to GradientFormatter to set top end of
    ///     coloring scale).</returns>
    public virtual float MaxTermWeight => maxTermWeight;

    /*
    * (non-Javadoc)
    *
    * @see org.apache.lucene.search.highlight.Scorer#getTokenScore(org.apache.lucene.analysis.Token,
    *      int)
    */
    public virtual float TokenScore
    {
        get
        {
            position += posIncAtt.PositionIncrement;
            string termText = termAtt.ToString();
            WeightedSpanTerm weightedSpanTerm;
            if ((weightedSpanTerm = fieldWeightedSpanTerms.GetOrDefault(termText, null)) == null)
            {
                return 0;
            }

            if (weightedSpanTerm.positionSensitive && !weightedSpanTerm.CheckPosition(position))
            {
                return 0;
            }

            float score = weightedSpanTerm.Weight; // found a query term - is it unique in this doc?
            if (foundTerms.Add(termText))
            {
                totalScore += score;
            }

            return score;
        }
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Scorer#init(org.apache.lucene.analysis.TokenStream)
    */
    public virtual TokenStream Init(TokenStream tokenStream)
    {
        position = -1;
        termAtt = tokenStream.AddAttribute<ICharTermAttribute>();
        posIncAtt = tokenStream.AddAttribute<IPositionIncrementAttribute>();
        if (!skipInitExtractor)
        {
            if (fieldWeightedSpanTerms != null)
            {
                fieldWeightedSpanTerms.Clear();
            }

            return InitExtractor(tokenStream);
        }

        return null;
    }

    /// <summary>
    /// Retrieve the <see cref="WeightedSpanTerm"/> for the specified token. Useful for passing Span
    /// information to a <see cref="IFragmenter"/>.
    /// </summary>
    /// <param name="token">to get <see cref="WeightedSpanTerm"/> for</param>
    /// <returns>WeightedSpanTerm for token</returns>
    public virtual WeightedSpanTerm GetWeightedSpanTerm(string token)
    {
        return fieldWeightedSpanTerms.GetOrDefault(token, null);
    }

    private void Init(Query query, string field, IndexReader reader, bool expandMultiTermQuery)
    {
        this.reader = reader;
        this.expandMultiTermQuery = expandMultiTermQuery;
        this.query = query;
        this.field = field;
    }

    private TokenStream InitExtractor(TokenStream tokenStream)
    {
        WeightedSpanTermExtractor qse = NewTermExtractor(defaultField);
        qse.SetMaxDocCharsToAnalyze(maxCharsToAnalyze);
        qse.ExpandMultiTermQuery = expandMultiTermQuery;
        qse.SetWrapIfNotCachingTokenFilter(wrapToCaching);
        qse.IsUsePayloads = usePayloads;
        if (reader == null)
        {
            this.fieldWeightedSpanTerms = qse.GetWeightedSpanTerms(query, 1F, tokenStream, field);
        }
        else
        {
            this.fieldWeightedSpanTerms = qse.GetWeightedSpanTermsWithScores(query, 1F, tokenStream, field, reader);
        }

        if (qse.IsCachedTokenStream)
        {
            return qse.GetTokenStream();
        }

        return null;
    }

    protected virtual WeightedSpanTermExtractor NewTermExtractor(string defaultField)
    {
        return new WeightedSpanTermExtractor(defaultField);
    }

    /*
    * (non-Javadoc)
    *
    * @see org.apache.lucene.search.highlight.Scorer#startFragment(org.apache.lucene.search.highlight.TextFragment)
    */
    public virtual void StartFragment(TextFragment newFragment)
    {
        foundTerms = new HashSet<string>();
        totalScore = 0;
    }

    /// <returns>true if multi-term queries should be expanded</returns>
    public virtual bool IsExpandMultiTermQuery
    {
        get => expandMultiTermQuery;
        set => this.expandMultiTermQuery = value;
    }

    /// <summary>
    /// Whether or not we should capture payloads in <see cref="MemoryIndex"/> at each position so that
    /// queries can access them. This does not apply to term vector based TokenStreams, which support
    /// payloads only when the term vector has them.
    /// </summary>
    public virtual bool IsUsePayloads
    {
        get => usePayloads;
        set => this.usePayloads = value;
    }

    /// <summary>
    /// By default, <see cref="TokenStream"/>s that are not of the type <see cref="CachingTokenFilter"/> are
    /// wrapped in a <see cref="CachingTokenFilter"/> to ensure an efficient reset - if you are already using
    /// a different caching <see cref="TokenStream"/> impl and you don't want it to be wrapped, set this to
    /// false. Note that term-vector based tokenstreams are detected and won't be wrapped either.
    /// </summary>
    public virtual void SetWrapIfNotCachingTokenFilter(bool wrap)
    {
        this.wrapToCaching = wrap;
    }

    public virtual void SetMaxDocCharsToAnalyze(int maxDocCharsToAnalyze)
    {
        this.maxCharsToAnalyze = maxDocCharsToAnalyze;
    }
}
