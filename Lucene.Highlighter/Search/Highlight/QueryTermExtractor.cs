using Lucene.Index;

namespace Lucene.Search.Highlight;

/// <summary>
/// Utility class used to extract the terms used in a query, plus any weights. This class will not
/// find terms for MultiTermQuery, TermRangeQuery and PrefixQuery classes so the caller must pass a
/// rewritten query (see Query.rewrite) to obtain a list of expanded terms.
/// </summary>
public sealed class QueryTermExtractor
{
    /// <summary>
    /// for term extraction
    /// </summary>
    private static readonly IndexSearcher EmptyIndexsearcher;

    static QueryTermExtractor()
    {
        try
        {
            IndexReader emptyReader = new MultiReader();
            EmptyIndexsearcher = new IndexSearcher(emptyReader);
            EmptyIndexsearcher.QueryCache = null;
        }
        catch (IOException bogus)
        {
            throw new Exception(bogus.Message, bogus);
        }
    }

    /// <summary>
    /// Extracts all terms texts of a given Query into an array of WeightedTerms
    /// </summary>
    /// <param name="query">Query to extract term texts from</param>
    /// <returns>an array of the terms used in a query, plus their weights.</returns>
    public static WeightedTerm[] GetTerms(Query query)
    {
        return GetTerms(query, false);
    }

    /// <summary>
    /// Extracts all terms texts of a given Query into an array of WeightedTerms
    /// </summary>
    /// <param name="query">Query to extract term texts from</param>
    /// <param name="reader">used to compute IDF which can be used to a) score selected fragments better b)
    ///     use graded highlights eg changing intensity of font color</param>
    /// <param name="fieldName">the field on which Inverse Document Frequency (IDF) calculations are based</param>
    /// <returns>an array of the terms used in a query, plus their weights.</returns>
    public static WeightedTerm[] GetIdfWeightedTerms(Query query, IndexReader reader, string fieldName)
    {
        WeightedTerm[] terms = GetTerms(query, false, fieldName);
        int totalNumDocs = reader.MaxDoc;
        for (int i = 0; i < terms.Length; i++)
        {
            try
            {
                int docFreq = reader.GetDocFreq(new Term(fieldName, terms[i].term));
                // IDF algorithm taken from ClassicSimilarity class
                float idf = (float)(Math.Log(totalNumDocs / (double)(docFreq + 1)) + 1.0);
                terms[i].weight *= idf;
            }
            catch (IOException)
            {
                // ignore
            }
        }

        return terms;
    }

    /// <summary>
    /// Extracts all terms texts of a given Query into an array of WeightedTerms
    /// </summary>
    /// <param name="query">Query to extract term texts from</param>
    /// <param name="prohibited"><c>true</c> to extract "prohibited" terms, too</param>
    /// <param name="fieldName">The fieldName used to filter query terms</param>
    /// <returns>an array of the terms used in a query, plus their weights.</returns>
    public static WeightedTerm[] GetTerms(Query query, bool prohibited, string fieldName)
    {
        HashSet<WeightedTerm> terms = new HashSet<WeightedTerm>();
        Predicate<string> fieldSelector = fieldName == null ? _ => true : fieldName.Equals;
        query.Visit(new BoostedTermExtractor(1, terms, prohibited, fieldSelector));
        return terms.ToArray();
    }

    /// <summary>
    /// Extracts all terms texts of a given Query into an array of WeightedTerms
    /// </summary>
    /// <param name="query">Query to extract term texts from</param>
    /// <param name="prohibited"><c>true</c> to extract "prohibited" terms, too</param>
    /// <returns>an array of the terms used in a query, plus their weights.</returns>
    public static WeightedTerm[] GetTerms(Query query, bool prohibited)
    {
        return GetTerms(query, prohibited, null);
    }

    private class BoostedTermExtractor : QueryVisitor
    {
        internal readonly float boost;
        internal readonly HashSet<WeightedTerm> terms;
        internal readonly bool includeProhibited;
        internal readonly Predicate<string> fieldSelector;

        internal BoostedTermExtractor(float boost, HashSet<WeightedTerm> terms, bool includeProhibited, Predicate<string> fieldSelector)
        {
            this.boost = boost;
            this.terms = terms;
            this.includeProhibited = includeProhibited;
            this.fieldSelector = fieldSelector;
        }

        public override bool AcceptField(string field)
        {
            return fieldSelector(field);
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            foreach (Term term in terms)
            {
                this.terms.Add(new WeightedTerm(boost, term.Text));
            }
        }

        public override QueryVisitor GetSubVisitor(Occur occur, Query parent)
        {
            if (parent is BoostQuery bq)
            {
                float newboost = boost * bq.Boost;
                return new BoostedTermExtractor(newboost, terms, includeProhibited, fieldSelector);
            }

            if (occur == Occur.MustNot && includeProhibited == false)
            {
                return QueryVisitor.EmptyVisitor;
            }

            return this;
        }
    }
}
