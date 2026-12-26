using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;

namespace Lucene.Search.Highlight;

/// <summary>
/// <see cref="IScorer"/> implementation which scores text fragments by the number of unique query terms
/// found. This class uses the <see cref="QueryTermExtractor"/> class to process determine the query terms
/// and their boosts to be used.
/// </summary>
// TODO: provide option to boost score of fragments near beginning of document
// based on fragment.getFragNum()
public class QueryTermScorer : IScorer
{
    internal TextFragment currentTextFragment = null;
    internal HashSet<string> uniqueTermsInFragment;

    internal float totalScore = 0;
    internal float maxTermWeight = 0;
    private Dictionary<string, WeightedTerm> termsToFind;

    private ICharTermAttribute termAtt;

    /// <param name="query">a Lucene query (ideally rewritten using query.rewrite before being passed to this
    ///     class and the searcher)</param>
    public QueryTermScorer(Query query) : this(QueryTermExtractor.GetTerms(query))
    {
    }

    /// <param name="query">a Lucene query (ideally rewritten using query.rewrite before being passed to this
    ///     class and the searcher)</param>
    /// <param name="fieldName">the Field name which is used to match Query terms</param>
    public QueryTermScorer(Query query, string fieldName) : this(QueryTermExtractor.GetTerms(query, false, fieldName))
    {
    }

    /// <param name="query">a Lucene query (ideally rewritten using query.rewrite before being passed to this
    ///     class and the searcher)</param>
    /// <param name="reader">used to compute IDF which can be used to a) score selected fragments better b)
    ///     use graded highlights eg set font color intensity</param>
    /// <param name="fieldName">the field on which Inverse Document Frequency (IDF) calculations are based</param>
    public QueryTermScorer(Query query, IndexReader reader, string fieldName) : this(QueryTermExtractor.GetIdfWeightedTerms(query, reader, fieldName))
    {
    }

    public QueryTermScorer(WeightedTerm[] weightedTerms)
    {
        termsToFind = new Dictionary<string, WeightedTerm>();
        for (int i = 0; i < weightedTerms.Length; i++)
        {
            WeightedTerm existingTerm = termsToFind.GetValueOrDefault(weightedTerms[i].term);
            if ((existingTerm == null) || (existingTerm.weight < weightedTerms[i].weight))
            {
                // if a term is defined more than once, always use the highest scoring
                // weight
                termsToFind.Put(weightedTerms[i].term, weightedTerms[i]);
                maxTermWeight = Math.Max(maxTermWeight, weightedTerms[i].Weight);
            }
        }
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Scorer#init(org.apache.lucene.analysis.TokenStream)
    */
    public virtual TokenStream Init(TokenStream tokenStream)
    {
        termAtt = tokenStream.AddAttribute<ICharTermAttribute>();
        return null;
    }

    /*
    * (non-Javadoc)
    *
    * @see
    * org.apache.lucene.search.highlight.FragmentScorer#startFragment(org.apache
    * .lucene.search.highlight.TextFragment)
    */
    public virtual void StartFragment(TextFragment newFragment)
    {
        uniqueTermsInFragment = new HashSet<string>();
        currentTextFragment = newFragment;
        totalScore = 0;
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Scorer#getTokenScore()
    */
    public virtual float TokenScore
    {
        get
        {
            string termText = termAtt.ToString();
            WeightedTerm queryTerm = termsToFind.GetValueOrDefault(termText);
            if (queryTerm == null)
            { // not a query term - return
                return 0;
            } // found a query term - is it unique in this doc?

            if (!uniqueTermsInFragment.Contains(termText))
            {
                totalScore += queryTerm.Weight;
                uniqueTermsInFragment.Add(termText);
            }

            return queryTerm.Weight;
        }
    }

    /* (non-Javadoc)
    * @see org.apache.lucene.search.highlight.Scorer#getFragmentScore()
    */
    public virtual float FragmentScore => totalScore;

    /*
    * (non-Javadoc)
    *
    * @see
    * org.apache.lucene.search.highlight.FragmentScorer#allFragmentsProcessed()
    */
    public virtual void AllFragmentsProcessed()
    {
        // this class has no special operations to perform at end of processing
    }

    /// <returns>The highest weighted term (useful for passing to GradientFormatter to set top end of
    ///     coloring scale.</returns>
    public virtual float MaxTermWeight => maxTermWeight;
}
