using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util.Graph;
using static Lucene.Search.BoostAttribute;

namespace Lucene.Util;

/// <summary>
/// <para>
/// Creates queries from the <see cref="Analyzer"/> chain.
/// </para>
/// <para>
/// Example usage:
/// </para>
/// <code>
///   QueryBuilder builder = new QueryBuilder(analyzer);
///   Query a = builder.createBooleanQuery("body", "just a test");
///   Query b = builder.createPhraseQuery("body", "another test");
///   Query c = builder.createMinShouldMatchQuery("body", "another test", 0.5f);
/// </code>
/// <para>
/// This can also be used as a subclass for query parsers to make it easier to interact with the
/// analysis chain. Factory methods such as <c>newTermQuery</c> are provided so that the generated
/// queries can be customized.
/// </para>
/// </summary>
public class QueryBuilder
{
    protected Analyzer analyzer;
    protected bool enablePositionIncrements = true;
    protected bool enableGraphQueries = true;
    protected bool autoGenerateMultiTermSynonymsPhraseQuery = false;
    /// <summary>
    /// Wraps a term and boost
    /// </summary>
    public record TermAndBoost
    {
        public BytesRef term;
        public float boost;
        /// <summary>
        /// Creates a new TermAndBoost
        /// </summary>
        /// <param name = "term">the term</param>
        /// <param name = "boost">the boost</param>
        public TermAndBoost(BytesRef term, float boost)
        {
            this.boost = boost;
            this.term = BytesRef.DeepCopyOf(term);
        }
    }

    /// <summary>
    /// Creates a new QueryBuilder using the given analyzer.
    /// </summary>
    public QueryBuilder(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    /// <summary>
    /// <para>
    /// Creates a boolean query from the query text.
    /// </para>
    /// <para>
    /// This is equivalent to <c>createBooleanQuery(field, queryText, Occur.SHOULD)</c>
    /// </para>
    /// </summary>
    /// <param name="field">field name</param>
    /// <param name="queryText">text to be passed to the analyzer</param>
    /// <returns><c>TermQuery</c> or <c>BooleanQuery</c>, based on the analysis of <c>queryText</c></returns>
    public virtual Query CreateBooleanQuery(string field, string queryText)
    {
        return CreateBooleanQuery(field, queryText, BooleanClause.Occur.SHOULD);
    }

    /// <summary>
    /// Creates a boolean query from the query text.
    /// </summary>
    /// <param name="field">field name</param>
    /// <param name="queryText">text to be passed to the analyzer</param>
    /// <param name="operator">operator used for clauses between analyzer tokens.</param>
    /// <returns><c>TermQuery</c> or <c>BooleanQuery</c>, based on the analysis of <c>queryText</c></returns>
    public virtual Query CreateBooleanQuery(string field, string queryText, BooleanClause.Occur @operator)
    {
        if (@operator != BooleanClause.Occur.SHOULD && @operator != BooleanClause.Occur.MUST)
        {
            throw new ArgumentException("invalid operator: only SHOULD or MUST are allowed");
        }

        return CreateFieldQuery(analyzer, @operator, field, queryText, false, 0);
    }

    /// <summary>
    /// <para>
    /// Creates a phrase query from the query text.
    /// </para>
    /// <para>
    /// This is equivalent to <c>createPhraseQuery(field, queryText, 0)</c>
    /// </para>
    /// </summary>
    /// <param name="field">field name</param>
    /// <param name="queryText">text to be passed to the analyzer</param>
    /// <returns><c>TermQuery</c>, <c>BooleanQuery</c>, <c>PhraseQuery</c>, or <c>MultiPhraseQuery</c>, based on the analysis of <c>queryText</c></returns>
    public virtual Query CreatePhraseQuery(string field, string queryText)
    {
        return CreatePhraseQuery(field, queryText, 0);
    }

    /// <summary>
    /// Creates a phrase query from the query text.
    /// </summary>
    /// <param name="field">field name</param>
    /// <param name="queryText">text to be passed to the analyzer</param>
    /// <param name="phraseSlop">number of other words permitted between words in query phrase</param>
    /// <returns><c>TermQuery</c>, <c>BooleanQuery</c>, <c>PhraseQuery</c>, or <c>MultiPhraseQuery</c>, based on the analysis of <c>queryText</c></returns>
    public virtual Query CreatePhraseQuery(string field, string queryText, int phraseSlop)
    {
        return CreateFieldQuery(analyzer, BooleanClause.Occur.MUST, field, queryText, true, phraseSlop);
    }

    /// <summary>
    /// Creates a minimum-should-match query from the query text.
    /// </summary>
    /// <param name="field">field name</param>
    /// <param name="queryText">text to be passed to the analyzer</param>
    /// <param name="fraction">of query terms <c>[0..1]</c> that should match</param>
    /// <returns><c>TermQuery</c> or <c>BooleanQuery</c>, based on the analysis of <c>queryText</c></returns>
    public virtual Query CreateMinShouldMatchQuery(string field, string queryText, float fraction)
    {
        if (float.IsNaN(fraction) || fraction < 0 || fraction > 1)
        {
            throw new ArgumentException("fraction should be >= 0 and <= 1");
        }

        // TODO: weird that BQ equals/rewrite/scorer doesn't handle this?
        if (fraction == 1)
        {
            return CreateBooleanQuery(field, queryText, BooleanClause.Occur.MUST);
        }

        Query query = CreateFieldQuery(analyzer, BooleanClause.Occur.SHOULD, field, queryText, false, 0);
        if (query is BooleanQuery bq)
        {
            query = AddMinShouldMatchToBoolean(bq, fraction);
        }

        return query;
    }

    /// <summary>
    /// Rebuilds a boolean query and sets a new minimum number should match value.
    /// </summary>
    private BooleanQuery AddMinShouldMatchToBoolean(BooleanQuery query, float fraction)
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.SetMinimumNumberShouldMatch((int)(fraction * query.Clauses().Count));
        foreach (BooleanClause clause in query)
        {
            builder.Add(clause);
        }

        return builder.Build();
    }

    /// <summary>
    /// Returns the analyzer.
    /// </summary>
    /// <seealso cref="SetAnalyzer(Analyzer)"/>
    public virtual Analyzer GetAnalyzer()
    {
        return analyzer;
    }

    /// <summary>
    /// Sets the analyzer used to tokenize text.
    /// </summary>
    public virtual void SetAnalyzer(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    /// <summary>
    /// Returns true if position increments are enabled.
    /// </summary>
    /// <seealso cref="SetEnablePositionIncrements(bool)"/>
    public virtual bool GetEnablePositionIncrements()
    {
        return enablePositionIncrements;
    }

    /// <summary>
    /// <para>
    /// Set to <c>true</c> to enable position increments in result query.
    /// </para>
    /// <para>
    /// When set, result phrase and multi-phrase queries will be aware of position increments.
    /// Useful when e.g. a StopFilter increases the position increment of the token that follows an
    /// omitted token.
    /// </para>
    /// <para>
    /// Default: true.
    /// </para>
    /// </summary>
    public virtual void SetEnablePositionIncrements(bool enable)
    {
        this.enablePositionIncrements = enable;
    }

    /// <summary>
    /// Returns true if phrase query should be automatically generated for multi terms synonyms.
    /// </summary>
    /// <seealso cref="SetAutoGenerateMultiTermSynonymsPhraseQuery(bool)"/>
    public virtual bool GetAutoGenerateMultiTermSynonymsPhraseQuery()
    {
        return autoGenerateMultiTermSynonymsPhraseQuery;
    }

    /// <summary>
    /// Set to <c>true</c> if phrase queries should be automatically generated for multi terms
    /// synonyms. Default: false.
    /// </summary>
    public virtual void SetAutoGenerateMultiTermSynonymsPhraseQuery(bool enable)
    {
        this.autoGenerateMultiTermSynonymsPhraseQuery = enable;
    }

    /// <summary>
    /// <para>
    /// Creates a query from the analysis chain.
    /// </para>
    /// <para>
    /// Expert: this is more useful for subclasses such as queryparsers. If using this class
    /// directly, just use <see cref="CreateBooleanQuery(string, string)"/> and <see cref="CreatePhraseQuery(string, string)"/>. This is a complex method and it is usually not necessary
    /// to override it in a subclass; instead, override methods like <see cref="NewBooleanQuery"/>, etc., if
    /// possible.
    /// </para>
    /// </summary>
    /// <param name="analyzer">analyzer used for this query</param>
    /// <param name="operator">default boolean operator used for this query</param>
    /// <param name="field">field to create queries against</param>
    /// <param name="queryText">text to be passed to the analysis chain</param>
    /// <param name="quoted">true if phrases should be generated when terms occur at more than one position</param>
    /// <param name="phraseSlop">slop factor for phrase/multiphrase queries</param>
    protected virtual Query CreateFieldQuery(Analyzer analyzer, BooleanClause.Occur @operator, string field, string queryText, bool quoted, int phraseSlop)
    {
        if (Asserts.Enabled && !(@operator == BooleanClause.Occur.SHOULD || @operator == BooleanClause.Occur.MUST))
            throw new InvalidOperationException("@operator==BooleanClause.Occur.SHOULD||@operator==BooleanClause.Occur.MUST");
        // Use the analyzer to get all the tokens, and then build an appropriate
        // query based on the analysis chain.
        try
        {
            TokenStream source = analyzer.TokenStream(field, queryText);
            Query result;
            try
            {
                result = CreateFieldQuery(source, @operator, field, quoted, phraseSlop);
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, source);
                throw;
            }

            source.Dispose();
            return result;
        }
        catch (IOException e)
        {
            throw new Exception("Error analyzing query text", e);
        }
    }

    /// <summary>
    /// Enable or disable graph TokenStream processing (enabled by default).
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual void SetEnableGraphQueries(bool v)
    {
        enableGraphQueries = v;
    }

    /// <summary>
    /// Returns true if graph TokenStream processing is enabled (default).
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual bool GetEnableGraphQueries()
    {
        return enableGraphQueries;
    }

    /// <summary>
    /// Creates a query from a token stream.
    /// </summary>
    /// <param name = "source">the token stream to create the query from</param>
    /// <param name = "operator">default boolean operator used for this query</param>
    /// <param name = "field">field to create queries against</param>
    /// <param name = "quoted">true if phrases should be generated when terms occur at more than one position</param>
    /// <param name = "phraseSlop">slop factor for phrase/multiphrase queries</param>
    protected virtual Query CreateFieldQuery(TokenStream source, BooleanClause.Occur @operator, string field, bool quoted, int phraseSlop)
    {
        if (Asserts.Enabled && !(@operator == BooleanClause.Occur.SHOULD || @operator == BooleanClause.Occur.MUST))
            throw new InvalidOperationException("@operator==BooleanClause.Occur.SHOULD||@operator==BooleanClause.Occur.MUST");
        // Build an appropriate query based on the analysis chain.
        try
        {
            CachingTokenFilter stream = new CachingTokenFilter(source);
            bool closed = false;
            try
            {
                TermToBytesRefAttribute termAtt = stream.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
                PositionIncrementAttribute posIncAtt = stream.AddAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
                PositionLengthAttribute posLenAtt = stream.AddAttribute<PositionLengthAttribute>(typeof(PositionLengthAttribute));
                if (termAtt == null)
                {
                    return null;
                }

                int numTokens = 0;
                int positionCount = 0;
                bool hasSynonyms = false;
                bool isGraph = false;
                stream.Reset();
                while (stream.IncrementToken())
                {
                    numTokens++;
                    int positionIncrement = posIncAtt.GetPositionIncrement();
                    if (positionIncrement != 0)
                    {
                        positionCount += positionIncrement;
                    }
                    else
                    {
                        hasSynonyms = true;
                    }

                    int positionLength = posLenAtt.GetPositionLength();
                    if (enableGraphQueries && positionLength > 1)
                    {
                        isGraph = true;
                    }
                }

                if (numTokens == 0)
                {
                    return null;
                }
                else if (numTokens == 1)
                {
                    // single term
                    return AnalyzeTerm(field, stream);
                }
                else if (isGraph)
                {
                    // graph
                    if (quoted)
                    {
                        return AnalyzeGraphPhrase(stream, field, phraseSlop);
                    }
                    else
                    {
                        return AnalyzeGraphBoolean(field, stream, @operator);
                    }
                }
                else if (quoted && positionCount > 1)
                {
                    // phrase
                    if (hasSynonyms)
                    {
                        // complex phrase with synonyms
                        return AnalyzeMultiPhrase(field, stream, phraseSlop);
                    }
                    else
                    {
                        // simple phrase
                        return AnalyzePhrase(field, stream, phraseSlop);
                    }
                }
                else
                {
                    // boolean
                    if (positionCount == 1)
                    {
                        // only one position, with synonyms
                        return AnalyzeBoolean(field, stream);
                    }
                    else
                    {
                        // complex case: multiple positions
                        return AnalyzeMultiBoolean(field, stream, @operator);
                    }
                }
            }
            catch (Exception t)
            {
                closed = true;
                IOUtils.CloseWhileSuppressingExceptions(t, stream);
                throw;
            }
            finally
            {
                if (!closed)
                {
                    stream.Dispose();
                }
            }
        }
        catch (IOException e)
        {
            throw new Exception("Error analyzing query text", e);
        }
    }

    /// <summary>
    /// Creates simple term query from the cached tokenstream contents
    /// </summary>
    protected virtual Query AnalyzeTerm(string field, TokenStream stream)
    {
        TermToBytesRefAttribute termAtt = stream.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
        BoostAttribute boostAtt = stream.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        stream.Reset();
        if (!stream.IncrementToken())
        {
            throw new InvalidOperationException();
        }

        return NewTermQuery(new Term(field, termAtt.GetBytesRef()), boostAtt.GetBoost());
    }

    /// <summary>
    /// Creates simple boolean query from the cached tokenstream contents
    /// </summary>
    protected virtual Query AnalyzeBoolean(string field, TokenStream stream)
    {
        TermToBytesRefAttribute termAtt = stream.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
        BoostAttribute boostAtt = stream.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        stream.Reset();
        IList<TermAndBoost> terms = new List<TermAndBoost>();
        while (stream.IncrementToken())
        {
            terms.Add(new TermAndBoost(termAtt.GetBytesRef(), boostAtt.GetBoost()));
        }

        return NewSynonymQuery(field, terms.ToArray());
    }

    protected virtual void Add(string field, BooleanQuery.Builder q, IList<TermAndBoost> current, BooleanClause.Occur @operator)
    {
        if (current.IsEmpty())
        {
            return;
        }

        if (current.Count == 1)
        {
            q.Add(NewTermQuery(new Term(field, current[0].term), current[0].boost), @operator);
        }
        else
        {
            q.Add(NewSynonymQuery(field, current.ToArray()), @operator);
        }
    }

    /// <summary>
    /// Creates complex boolean query from the cached tokenstream contents
    /// </summary>
    protected virtual Query AnalyzeMultiBoolean(string field, TokenStream stream, BooleanClause.Occur @operator)
    {
        BooleanQuery.Builder q = NewBooleanQuery();
        IList<TermAndBoost> currentQuery = new List<TermAndBoost>();
        TermToBytesRefAttribute termAtt = stream.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
        PositionIncrementAttribute posIncrAtt = stream.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        BoostAttribute boostAtt = stream.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        stream.Reset();
        while (stream.IncrementToken())
        {
            if (posIncrAtt.GetPositionIncrement() != 0)
            {
                Add(field, q, currentQuery, @operator);
                currentQuery.Clear();
            }

            currentQuery.Add(new TermAndBoost(termAtt.GetBytesRef(), boostAtt.GetBoost()));
        }

        Add(field, q, currentQuery, @operator);
        return q.Build();
    }

    /// <summary>
    /// Creates simple phrase query from the cached tokenstream contents
    /// </summary>
    protected virtual Query AnalyzePhrase(string field, TokenStream stream, int slop)
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.SetSlop(slop);
        TermToBytesRefAttribute termAtt = stream.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
        BoostAttribute boostAtt = stream.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
        PositionIncrementAttribute posIncrAtt = stream.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        int position = -1;
        float phraseBoost = DEFAULT_BOOST;
        stream.Reset();
        while (stream.IncrementToken())
        {
            if (enablePositionIncrements)
            {
                position += posIncrAtt.GetPositionIncrement();
            }
            else
            {
                position += 1;
            }

            builder.Add(new Term(field, termAtt.GetBytesRef()), position);
            phraseBoost *= boostAtt.GetBoost();
        }

        PhraseQuery query = builder.Build();
        if (phraseBoost == DEFAULT_BOOST)
        {
            return query;
        }

        return new BoostQuery(query, phraseBoost);
    }

    /// <summary>
    /// Creates complex phrase query from the cached tokenstream contents
    /// </summary>
    protected virtual Query AnalyzeMultiPhrase(string field, TokenStream stream, int slop)
    {
        MultiPhraseQuery.Builder mpqb = NewMultiPhraseQueryBuilder();
        mpqb.SetSlop(slop);
        TermToBytesRefAttribute termAtt = stream.GetAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
        PositionIncrementAttribute posIncrAtt = stream.GetAttribute<PositionIncrementAttribute>(typeof(PositionIncrementAttribute));
        int position = -1;
        IList<Term> multiTerms = new List<Term>();
        stream.Reset();
        while (stream.IncrementToken())
        {
            int positionIncrement = posIncrAtt.GetPositionIncrement();
            if (positionIncrement > 0 && multiTerms.Count > 0)
            {
                if (enablePositionIncrements)
                {
                    mpqb.Add(multiTerms.ToArray(), position);
                }
                else
                {
                    mpqb.Add(multiTerms.ToArray());
                }

                multiTerms.Clear();
            }

            position += positionIncrement;
            multiTerms.Add(new Term(field, termAtt.GetBytesRef()));
        }

        if (enablePositionIncrements)
        {
            mpqb.Add(multiTerms.ToArray(), position);
        }
        else
        {
            mpqb.Add(multiTerms.ToArray());
        }

        return mpqb.Build();
    }

    /// <summary>
    /// Creates a boolean query from a graph token stream. The articulation points of the graph are
    /// visited in order and the queries created at each point are merged in the returned boolean
    /// query.
    /// </summary>
    protected internal virtual Query AnalyzeGraphBoolean(string field, TokenStream source, BooleanClause.Occur @operator)
    {
        source.Reset();
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(source);
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        int[] articulationPoints = graph.ArticulationPoints();
        int lastState = 0;
        for (int i = 0; i <= articulationPoints.Length; i++)
        {
            int start = lastState;
            int end = -1;
            if (i < articulationPoints.Length)
            {
                end = articulationPoints[i];
            }

            lastState = end;
            Query positionalQuery;
            if (graph.HasSidePath(start))
            {
                IPeekableEnumerator<TokenStream> sidePathsIterator = graph.GetFiniteStrings(start, end);
                IEnumerator<Query> queries = new AnonymousIEnumerator(this, sidePathsIterator, field);
                positionalQuery = NewGraphSynonymQuery(queries);
            }
            else
            {
                IList<AttributeSource> attributes = graph.GetTerms(start);
                TermAndBoost[] terms = attributes.Stream().Map((s) =>
                {
                    TermToBytesRefAttribute t = s.AddAttribute<TermToBytesRefAttribute>(typeof(TermToBytesRefAttribute));
                    BoostAttribute b = s.AddAttribute<BoostAttribute>(typeof(BoostAttribute));
                    return new TermAndBoost(t.GetBytesRef(), b.GetBoost());
                }).ToArray();
                if (Asserts.Enabled && !(terms.Length > 0))
                    throw new InvalidOperationException("terms.length>0");
                if (terms.Length == 1)
                {
                    positionalQuery = NewTermQuery(new Term(field, terms[0].term), terms[0].boost);
                }
                else
                {
                    positionalQuery = NewSynonymQuery(field, terms);
                }
            }

            if (positionalQuery != null)
            {
                builder.Add(positionalQuery, @operator);
            }
        }

        return builder.Build();
    }

    private sealed class AnonymousIEnumerator : JavaIteratorAdapter<Query>, IEnumerator<Query>
    {
        public override bool HasNext()
        {
            return sidePathsIterator.HasNext();
        }

        public override Query Next()
        {
            TokenStream sidePath = sidePathsIterator.Next();
            return this.pclass.CreateFieldQuery(sidePath, BooleanClause.Occur.MUST, field, this.pclass.GetAutoGenerateMultiTermSynonymsPhraseQuery(), 0);
        }

        private readonly QueryBuilder pclass;
        private readonly IPeekableEnumerator<TokenStream> sidePathsIterator;
        private readonly string field;

        public AnonymousIEnumerator(QueryBuilder pclass, IPeekableEnumerator<TokenStream> sidePathsIterator, string field)
        {
            this.pclass = pclass;
            this.sidePathsIterator = sidePathsIterator;
            this.field = field;
        }
    }

    /// <summary>
    /// Creates graph phrase query from the tokenstream contents
    /// </summary>
    protected internal virtual Query AnalyzeGraphPhrase(TokenStream source, string field, int phraseSlop)
    {
        source.Reset();
        GraphTokenStreamFiniteStrings graph = new GraphTokenStreamFiniteStrings(source);
        // Creates a boolean query from the graph token stream by extracting all the
        // finite strings from the graph and using them to create phrase queries with
        // the appropriate slop.
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        IEnumerator<TokenStream> it = graph.GetFiniteStrings();
        while (it.MoveNext())
        {
            Query query = CreateFieldQuery(it.Current, BooleanClause.Occur.MUST, field, true, phraseSlop);
            if (query != null)
            {
                builder.Add(query, BooleanClause.Occur.SHOULD);
            }
        }

        return builder.Build();
    }

    /// <summary>
    /// <para>
    /// Builds a new BooleanQuery instance.
    /// </para>
    /// <para>
    /// This is intended for subclasses that wish to customize the generated queries.
    /// </para>
    /// </summary>
    /// <returns>new BooleanQuery instance</returns>
    protected virtual BooleanQuery.Builder NewBooleanQuery()
    {
        return new BooleanQuery.Builder();
    }

    /// <summary>
    /// <para>
    /// Builds a new SynonymQuery instance.
    /// </para>
    /// <para>
    /// This is intended for subclasses that wish to customize the generated queries.
    /// </para>
    /// </summary>
    /// <returns>new Query instance</returns>
    protected virtual Query NewSynonymQuery(string field, TermAndBoost[] terms)
    {
        SynonymQuery.Builder builder = new SynonymQuery.Builder(field);
        foreach (TermAndBoost t in terms)
        {
            builder.AddTerm(t.term, t.boost);
        }

        return builder.Build();
    }

    /// <summary>
    /// <para>
    /// Builds a new GraphQuery for multi-terms synonyms.
    /// </para>
    /// <para>
    /// This is intended for subclasses that wish to customize the generated queries.
    /// </para>
    /// </summary>
    /// <returns>new Query instance</returns>
    protected virtual Query NewGraphSynonymQuery(IEnumerator<Query> queries)
    {
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        while (queries.MoveNext())
        {
            builder.Add(queries.Current, BooleanClause.Occur.SHOULD);
        }

        BooleanQuery bq = builder.Build();
        if (bq.Clauses().Count == 1)
        {
            return bq.Clauses()[0].query;
        }

        return bq;
    }

    /// <summary>
    /// <para>
    /// Builds a new TermQuery instance.
    /// </para>
    /// <para>
    /// This is intended for subclasses that wish to customize the generated queries.
    /// </para>
    /// </summary>
    /// <param name="term">term</param>
    /// <returns>new TermQuery instance</returns>
    protected virtual Query NewTermQuery(Term term, float boost)
    {
        Query q = new TermQuery(term);
        if (boost == DEFAULT_BOOST)
        {
            return q;
        }

        return new BoostQuery(q, boost);
    }

    /// <summary>
    /// <para>
    /// Builds a new MultiPhraseQuery instance.
    /// </para>
    /// <para>
    /// This is intended for subclasses that wish to customize the generated queries.
    /// </para>
    /// </summary>
    /// <returns>new MultiPhraseQuery instance</returns>
    protected virtual MultiPhraseQuery.Builder NewMultiPhraseQueryBuilder()
    {
        return new MultiPhraseQuery.Builder();
    }
}
