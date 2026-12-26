using Lucene.Analysis;
using Lucene.Index;
using Lucene.Index.Memory;
using Lucene.Queries;
using Lucene.Queries.Function;
using Lucene.Queries.Spans;
using Lucene.Util;

namespace Lucene.Search.Highlight;

/// <summary>
/// <para>
/// Class used to extract <see cref="WeightedSpanTerm"/>s from a <see cref="Query"/> based on whether <see cref="Term"/>s from the <see cref="Query"/> are contained in a supplied <see cref="TokenStream"/>.
/// </para>
/// <para>
/// In order to support additional, by default unsupported queries, subclasses can override <see cref="Extract(Query, float, Dictionary{string, WeightedSpanTerm})"/> for extracting wrapped or delegate queries and <see cref="ExtractUnknownQuery(Query, Dictionary{string, WeightedSpanTerm})"/> to process custom leaf queries:
/// </para>
/// <code>
///    WeightedSpanTermExtractor extractor = new WeightedSpanTermExtractor() {
///        protected void extract(Query query, float boost, Map&lt;String, WeightedSpanTerm&gt;terms) throws IOException {
///          if (query instanceof QueryWrapper) {
///            extract(((QueryWrapper)query).getQuery(), boost, terms);
///          } else {
///            super.extract(query, boost, terms);
///          }
///        }
///
///        protected void extractUnknownQuery(Query query, Map&lt;String, WeightedSpanTerm&gt; terms) throws IOException {
///          if (query instanceOf CustomTermQuery) {
///            Term term = ((CustomTermQuery) query).getTerm();
///            terms.put(term.field(), new WeightedSpanTerm(1, term.text()));
///          }
///        }
///    };
/// }
/// </code>
/// </summary>
public class WeightedSpanTermExtractor
{
    private string fieldName;
    private TokenStream tokenStream; // set after getWeightedSpanTerms* methods
    private readonly string defaultField;
    private bool expandMultiTermQuery;
    private bool cachedTokenStream;
    private bool wrapToCaching = true;
    private int maxDocCharsToAnalyze;
    private bool usePayloads = false;
    private LeafReader internalReader = null;

    public WeightedSpanTermExtractor() : this(null)
    {
    }

    public WeightedSpanTermExtractor(string defaultField)
    {
        this.defaultField = defaultField;
    }

    /// <summary>
    /// Fills a <c>Map</c> with <see cref="WeightedSpanTerm"/>s using the terms from the supplied
    /// <c>Query</c>.
    /// </summary>
    /// <param name="query">Query to extract Terms from</param>
    /// <param name="terms">Map to place created WeightedSpanTerms in</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    protected virtual void Extract(Query query, float boost, Dictionary<string, WeightedSpanTerm> terms)
    {
        if (query is BoostQuery boostQuery)
        {
            Extract(boostQuery.Query, boost * boostQuery.Boost, terms);
        }
        else if (query is BooleanQuery bq)
        {
            foreach (BooleanClause clause in bq)
            {
                if (!clause.IsProhibited)
                {
                    Extract(clause.Query, boost, terms);
                }
            }
        }
        else if (query is PhraseQuery phraseQuery)
        {
            Term[] phraseQueryTerms = phraseQuery.Terms;
            if (phraseQueryTerms.Length == 1)
            {
                ExtractWeightedSpanTerms(terms, new SpanTermQuery(phraseQueryTerms[0]), boost);
            }
            else
            {
                SpanQuery[] clauses = new SpanQuery[phraseQueryTerms.Length];
                for (int i = 0; i < phraseQueryTerms.Length; i++)
                {
                    clauses[i] = new SpanTermQuery(phraseQueryTerms[i]);
                }

                // sum position increments beyond 1
                int positionGaps = 0;
                int[] positions = phraseQuery.Positions;
                if (positions.Length >= 2)
                {
                    // positions are in increasing order.   max(0,...) is just a safeguard.
                    positionGaps = Math.Max(0, positions[positions.Length - 1] - positions[0] - positions.Length + 1);
                }

                // if original slop is 0 then require inOrder
                bool inorder = (phraseQuery.Slop == 0);

                SpanNearQuery sp = new SpanNearQuery(clauses, phraseQuery.Slop + positionGaps, inorder);
                ExtractWeightedSpanTerms(terms, sp, boost);
            }
        }
        else if (query is IndexOrDocValuesQuery idvq)
        {
            Query indexQuery = idvq.IndexQuery;
            if (indexQuery != null)
            {
                Extract(indexQuery, boost, terms);
            }
        }
        else if (query is TermQuery || query is SynonymQuery)
        {
            ExtractWeightedTerms(terms, query, boost);
        }
        else if (query is SpanQuery spanQuery)
        {
            ExtractWeightedSpanTerms(terms, spanQuery, boost);
        }
        else if (query is ConstantScoreQuery csq)
        {
            Query q = csq.Query;
            if (q != null)
            {
                Extract(q, boost, terms);
            }
        }
        else if (query is CommonTermsQuery)
        {
            // specialized since rewriting would change the result query
            // this query is index sensitive.
            ExtractWeightedTerms(terms, query, boost);
        }
        else if (query is DisjunctionMaxQuery dmq)
        {
            foreach (Query clause in dmq)
            {
                Extract(clause, boost, terms);
            }
        }
        else if (query is MultiPhraseQuery mpq)
        {
            Term[][] termArrays = mpq.TermArrays;
            int[] positions = mpq.Positions;
            if (positions.Length > 0)
            {
                int maxPosition = positions[positions.Length - 1];
                for (int i = 0; i < positions.Length - 1; ++i)
                {
                    if (positions[i] > maxPosition)
                    {
                        maxPosition = positions[i];
                    }
                }

                IList<SpanQuery>[] disjunctLists = new IList<SpanQuery>[maxPosition + 1];
                int distinctPositions = 0;

                for (int i = 0; i < termArrays.Length; ++i)
                {
                    Term[] termArray = termArrays[i];
                    IList<SpanQuery> disjuncts = disjunctLists[positions[i]];
                    if (disjuncts == null)
                    {
                        disjuncts = (disjunctLists[positions[i]] = new List<SpanQuery>(termArray.Length));
                        ++distinctPositions;
                    }

                    foreach (Term aTermArray in termArray)
                    {
                        disjuncts.Add(new SpanTermQuery(aTermArray));
                    }
                }

                int positionGaps = 0;
                int position = 0;
                SpanQuery[] clauses = new SpanQuery[distinctPositions];
                foreach (IList<SpanQuery> disjuncts in disjunctLists)
                {
                    if (disjuncts != null)
                    {
                        clauses[position++] = new SpanOrQuery(disjuncts.ToArray());
                    }
                    else
                    {
                        ++positionGaps;
                    }
                }

                if (clauses.Length == 1)
                {
                    ExtractWeightedSpanTerms(terms, clauses[0], boost);
                }
                else
                {
                    int slop = mpq.Slop;
                    bool inorder = (slop == 0);

                    SpanNearQuery sp = new SpanNearQuery(clauses, slop + positionGaps, inorder);
                    ExtractWeightedSpanTerms(terms, sp, boost);
                }
            }
        }
        else if (query is MatchAllDocsQuery)
        {
            // nothing
        }
        else if (query is FunctionScoreQuery)
        {
            Extract(((FunctionScoreQuery)query).WrappedQuery, boost, terms);
        }
        else if (IsQueryUnsupported(query.GetType()))
        {
            // nothing
        }
        else
        {
            if (query is MultiTermQuery && (!expandMultiTermQuery || !FieldNameComparator(((MultiTermQuery)query).Field)))
            {
                return;
            }

            IndexReader reader = LeafContext.Reader;
            Query rewritten;
            if (query is MultiTermQuery)
            {
                rewritten = MultiTermQuery.ScoringBooleanRewrite.Rewrite(new IndexSearcher(reader), (MultiTermQuery)query);
            }
            else
            {
                rewritten = query.Rewrite(new IndexSearcher(reader));
            }

            if (rewritten != query)
            {
                // only rewrite once and then flatten again - the rewritten query could have a special
                // treatment if this method is overwritten in a subclass or above in the next recursion
                Extract(rewritten, boost, terms);
            }
            else
            {
                ExtractUnknownQuery(query, terms);
            }
        }
    }

    protected virtual bool IsQueryUnsupported(Type clazz)
    {
        // spatial queries do not support highlighting:
        if (clazz.GetName().StartsWith("Lucene.Spatial.", StringComparison.Ordinal))
        {
            return true;
        }
        // spatial3d queries are also not supported:
        if (clazz.GetName().StartsWith("Lucene.Spatial3D.", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }

    protected virtual void ExtractUnknownQuery(Query query, Dictionary<string, WeightedSpanTerm> terms)
    {
        // for sub-classing to extract custom queries
    }

    /// <summary>
    /// Fills a <c>Map</c> with <see cref="WeightedSpanTerm"/>s using the terms from the supplied
    /// <c>SpanQuery</c>.
    /// </summary>
    /// <param name="terms">Map to place created WeightedSpanTerms in</param>
    /// <param name="spanQuery">SpanQuery to extract Terms from</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    protected virtual void ExtractWeightedSpanTerms(Dictionary<string, WeightedSpanTerm> terms, SpanQuery spanQuery, float boost)
    {
        HashSet<string> queryFieldNames = new HashSet<string>();
        CollectSpanQueryFields(spanQuery, queryFieldNames);
        if (fieldName != null && queryFieldNames.Contains(fieldName) == false && (defaultField == null || queryFieldNames.Contains(defaultField) == false))
        {
            return;
        }

        bool mustRewriteQuery = MustRewriteQuery(spanQuery);
        IndexSearcher searcher = new IndexSearcher(LeafContext);
        searcher.QueryCache = null;
        SpanQuery query = mustRewriteQuery ? (SpanQuery)searcher.Rewrite(spanQuery) : spanQuery;
        HashSet<Term> nonWeightedTerms = new HashSet<Term>();
        query.Visit(QueryVisitor.TermCollector(nonWeightedTerms));
        if (nonWeightedTerms.IsEmpty())
        {
            return;
        }

        IList<PositionSpan> spanPositions = new List<PositionSpan>();

        LeafReaderContext context = LeafContext;
        SpanWeight w = (SpanWeight)searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.CompleteNoScores, 1);
        Spans spans = w.GetSpans(context, SpanWeight.Postings.Positions);
        if (spans == null)
        {
            return;
        }

        IBits acceptDocs = context.Reader.LiveDocs;
        // collect span positions
        while (spans.NextDoc() != Spans.NoMoreDocs)
        {
            if (acceptDocs != null && acceptDocs.Get(spans.DocID) == false)
            {
                continue;
            }
            while (spans.NextStartPosition() != Spans.NoMorePositions)
            {
                spanPositions.Add(new PositionSpan(spans.StartPosition, spans.EndPosition - 1));
            }
        }

        if (spanPositions.IsEmpty())
        {
            return;
        }

        foreach (Term queryTerm in nonWeightedTerms)
        {
            if (FieldNameComparator(queryTerm.Field))
            {
                WeightedSpanTerm weightedSpanTerm = terms.GetValueOrDefault(queryTerm.Text);

                if (weightedSpanTerm == null)
                {
                    weightedSpanTerm = new WeightedSpanTerm(boost, queryTerm.Text);
                    weightedSpanTerm.AddPositionSpans(spanPositions);
                    weightedSpanTerm.positionSensitive = true;
                    PutTerm(terms, queryTerm.Text, weightedSpanTerm);
                }
                else
                {
                    if (spanPositions.Count > 0)
                    {
                        weightedSpanTerm.AddPositionSpans(spanPositions);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Fills a <c>Map</c> with <see cref="WeightedSpanTerm"/>s using the terms from the supplied
    /// <c>Query</c>.
    /// </summary>
    /// <param name="terms">Map to place created WeightedSpanTerms in</param>
    /// <param name="query">Query to extract Terms from</param>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    protected virtual void ExtractWeightedTerms(Dictionary<string, WeightedSpanTerm> terms, Query query, float boost)
    {
        HashSet<Term> nonWeightedTerms = new HashSet<Term>();
        IndexSearcher searcher = new IndexSearcher(LeafContext);
        searcher.Rewrite(query).Visit(QueryVisitor.TermCollector(nonWeightedTerms));

        foreach (Term queryTerm in nonWeightedTerms)
        {
            if (FieldNameComparator(queryTerm.Field))
            {
                WeightedSpanTerm weightedSpanTerm = new WeightedSpanTerm(boost, queryTerm.Text);
                terms.Put(queryTerm.Text, weightedSpanTerm);
            }
        }
    }

    /// <summary>
    /// Necessary to implement matches for queries against <c>defaultField</c>
    /// </summary>
    protected virtual bool FieldNameComparator(string fieldNameToCheck)
    {
        return fieldName == null || fieldName.Equals(fieldNameToCheck) || (defaultField != null && defaultField.Equals(fieldNameToCheck));
    }

    protected virtual LeafReaderContext LeafContext
    {
        get
        {
            if (internalReader == null)
            {
                bool cacheIt = wrapToCaching && !(tokenStream is CachingTokenFilter); // If it's from term vectors, simply wrap the underlying Terms in a reader
                if (tokenStream is TokenStreamFromTermVector)
                {
                    cacheIt = false;
                    Terms termVectorTerms = ((TokenStreamFromTermVector)tokenStream).TermVectorTerms;
                    if (termVectorTerms.HasPositions && termVectorTerms.HasOffsets)
                    {
                        internalReader = new TermVectorLeafReader(DelegatingLeafReader.FieldName, termVectorTerms);
                    }
                } // Use MemoryIndex (index/invert this tokenStream now)

                if (internalReader == null)
                {
                    MemoryIndex indexer = new MemoryIndex(true, usePayloads); // offsets and payloads
                    if (cacheIt)
                    {
                        if (Asserts.Enabled && !(!cachedTokenStream))
                            throw new InvalidOperationException("!cachedTokenStream");
                        tokenStream = new CachingTokenFilter(new OffsetLimitTokenFilter(tokenStream, maxDocCharsToAnalyze));
                        cachedTokenStream = true;
                        indexer.AddField(DelegatingLeafReader.FieldName, tokenStream);
                    }
                    else
                    {
                        indexer.AddField(DelegatingLeafReader.FieldName, new OffsetLimitTokenFilter(tokenStream, maxDocCharsToAnalyze));
                    }

                    IndexSearcher searcher = indexer.CreateSearcher(); // MEM index has only atomic ctx
                    internalReader = ((LeafReaderContext)searcher.TopReaderContext).Reader;
                } // Now wrap it so we always use a common field.

                this.internalReader = new DelegatingLeafReader(internalReader);
            }

            return internalReader.Context;
        }
    }

    /*
    * This reader will just delegate every call to a single field in the wrapped
    * LeafReader. This way we only need to build this field once rather than
    * N-Times
    */
    internal sealed class DelegatingLeafReader : FilterLeafReader
    {
        internal static readonly string FieldName = "shadowed_field";

        internal DelegatingLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override FieldInfos FieldInfos => new AnonymousFieldInfos(@in.FieldInfos);

        private sealed class AnonymousFieldInfos(FieldInfos inner) : FieldInfos(new FieldInfo[] { inner.GetFieldInfo(DelegatingLeafReader.FieldName) })
        {
            public override FieldInfo GetFieldInfo(string fieldName)
            {
                return base.GetFieldInfo(DelegatingLeafReader.FieldName);
            }
        }

        public override Terms GetTerms(string field)
        {
            return base.GetTerms(DelegatingLeafReader.FieldName);
        }

        public override NumericDocValues GetNumericDocValues(string field)
        {
            return base.GetNumericDocValues(FieldName);
        }

        public override BinaryDocValues GetBinaryDocValues(string field)
        {
            return base.GetBinaryDocValues(FieldName);
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            return base.GetSortedDocValues(FieldName);
        }

        public override NumericDocValues GetNormValues(string field)
        {
            return base.GetNormValues(FieldName);
        }

        public override ICacheHelper CoreCacheHelper => null;

        public override ICacheHelper ReaderCacheHelper => null;
    }

    /// <summary>
    /// Creates a Map of <c>WeightedSpanTerms</c> from the given <c>Query</c> and <c>TokenStream</c>.
    /// </summary>
    /// <param name="query">that caused hit</param>
    /// <param name="tokenStream">of text to be highlighted</param>
    /// <returns>Map containing WeightedSpanTerms</returns>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public virtual Dictionary<string, WeightedSpanTerm> GetWeightedSpanTerms(Query query, float boost, TokenStream tokenStream)
    {
        return GetWeightedSpanTerms(query, boost, tokenStream, null);
    }

    /// <summary>
    /// Creates a Map of <c>WeightedSpanTerms</c> from the given <c>Query</c> and <c>TokenStream</c>.
    /// </summary>
    /// <param name="query">that caused hit</param>
    /// <param name="tokenStream">of text to be highlighted</param>
    /// <param name="fieldName">restricts Term's used based on field name</param>
    /// <returns>Map containing WeightedSpanTerms</returns>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public virtual Dictionary<string, WeightedSpanTerm> GetWeightedSpanTerms(Query query, float boost, TokenStream tokenStream, string fieldName)
    {
        this.fieldName = fieldName;

        Dictionary<string, WeightedSpanTerm> terms = new PositionCheckingMap<string>();
        this.tokenStream = tokenStream;
        try
        {
            Extract(query, boost, terms);
        }
        finally
        {
            IOUtils.Dispose(internalReader);
        }

        return terms;
    }

    /// <summary>
    /// Creates a Map of <c>WeightedSpanTerms</c> from the given <c>Query</c> and <c>TokenStream</c>. Uses a supplied <c>IndexReader</c> to properly weight terms (for
    /// gradient highlighting).
    /// </summary>
    /// <param name="query">that caused hit</param>
    /// <param name="tokenStream">of text to be highlighted</param>
    /// <param name="fieldName">restricts Term's used based on field name</param>
    /// <param name="reader">to use for scoring</param>
    /// <returns>Map of WeightedSpanTerms with quasi tf/idf scores</returns>
    /// <exception cref="IOException">If there is a low-level I/O error</exception>
    public virtual Dictionary<string, WeightedSpanTerm> GetWeightedSpanTermsWithScores(Query query, float boost, TokenStream tokenStream, string fieldName, IndexReader reader)
    {
        this.fieldName = fieldName;
        this.tokenStream = tokenStream;

        Dictionary<string, WeightedSpanTerm> terms = new PositionCheckingMap<string>();
        Extract(query, boost, terms);

        int totalNumDocs = reader.MaxDoc;
        ISet<string> weightedTerms = terms.KeySet();
        IEnumerator<string> it = weightedTerms.GetEnumerator();

        try
        {
            while (it.MoveNext())
            {
                WeightedSpanTerm weightedSpanTerm = terms.GetValueOrDefault(it.Current);
                int docFreq = reader.GetDocFreq(new Term(fieldName, weightedSpanTerm.term));
                // IDF algorithm taken from ClassicSimilarity class
                float idf = (float)(Math.Log(totalNumDocs / (double)(docFreq + 1)) + 1.0);
                weightedSpanTerm.weight *= idf;
            }
        }
        finally
        {
            IOUtils.Dispose(internalReader);
        }

        return terms;
    }

    protected virtual void CollectSpanQueryFields(SpanQuery spanQuery, HashSet<string> fieldNames)
    {
        switch (spanQuery)
        {
            case FieldMaskingSpanQuery q:
                CollectSpanQueryFields(q.MaskedQuery, fieldNames);
                break;
            case SpanFirstQuery q:
                CollectSpanQueryFields(q.GetMatch(), fieldNames);
                break;
            case SpanNearQuery q:
                {
                    foreach (SpanQuery clause in q.Clauses)
                    {
                        CollectSpanQueryFields(clause, fieldNames);
                    }
                }

                break;
            case SpanNotQuery q:
                CollectSpanQueryFields(q.Include, fieldNames);
                break;
            case SpanOrQuery q:
                {
                    foreach (SpanQuery clause in q.Clauses)
                    {
                        CollectSpanQueryFields(clause, fieldNames);
                    }
                }

                break;
            default:
                fieldNames.Add(spanQuery.Field);
                break;
        }
    }

    protected virtual bool MustRewriteQuery(SpanQuery spanQuery)
    {
        if (!expandMultiTermQuery)
        {
            return false; // Will throw UnsupportedOperationException in case of a SpanRegexQuery.
        }
        else if (spanQuery is FieldMaskingSpanQuery)
        {
            return MustRewriteQuery(((FieldMaskingSpanQuery)spanQuery).MaskedQuery);
        }
        else if (spanQuery is SpanFirstQuery)
        {
            return MustRewriteQuery(((SpanFirstQuery)spanQuery).GetMatch());
        }
        else if (spanQuery is SpanNearQuery)
        {
            foreach (SpanQuery clause in ((SpanNearQuery)spanQuery).Clauses)
            {
                if (MustRewriteQuery(clause))
                {
                    return true;
                }
            }

            return false;
        }
        else if (spanQuery is SpanNotQuery spanNotQuery)
        {
            return MustRewriteQuery(spanNotQuery.Include) || MustRewriteQuery(spanNotQuery.Exclude);
        }
        else if (spanQuery is SpanOrQuery)
        {
            foreach (SpanQuery clause in ((SpanOrQuery)spanQuery).Clauses)
            {
                if (MustRewriteQuery(clause))
                {
                    return true;
                }
            }

            return false;
        }
        else if (spanQuery is SpanTermQuery)
        {
            return false;
        }
        else
        {
            return true;
        }
    }

    /// <summary>
    /// This class makes sure that if both position sensitive and insensitive versions of the same term
    /// are added, the position insensitive one wins.
    /// </summary>
    private static void PutTerm(Dictionary<string, WeightedSpanTerm> terms, string key, WeightedSpanTerm newTerm)
    {
        if (terms is PositionCheckingMap<string> map)
            map.Put(key, newTerm);
        else
            terms[key] = newTerm;
    }

    protected internal class PositionCheckingMap<K> : Dictionary<K, WeightedSpanTerm>
    {
        public void PutAll(Dictionary<K, WeightedSpanTerm> m)
        {
            foreach (KeyValuePair<K, WeightedSpanTerm> entry in m.GetEntrySet())
                this.Put(entry.Key, entry.Value);
        }

        public WeightedSpanTerm Put(K key, WeightedSpanTerm newTerm)
        {
            this.TryGetValue(key, out WeightedSpanTerm prevTerm);
            this[key] = newTerm;
            if (prevTerm != null && prevTerm.positionSensitive == false)
            {
                newTerm.positionSensitive = false;
            }

            return prevTerm;
        }
    }

    public virtual bool ExpandMultiTermQuery
    {
        get => expandMultiTermQuery;
        set => this.expandMultiTermQuery = value;
    }

    public virtual bool IsUsePayloads
    {
        get => usePayloads;
        set => this.usePayloads = value;
    }

    public virtual bool IsCachedTokenStream => cachedTokenStream;

    /// <summary>
    /// Returns the tokenStream which may have been wrapped in a CachingTokenFilter.
    /// getWeightedSpanTerms* sets the tokenStream, so don't call this before.
    /// </summary>
    public virtual TokenStream GetTokenStream()
    {
        if (Asserts.Enabled && !(tokenStream != null))
            throw new InvalidOperationException("tokenStream!=null");
        return tokenStream;
    }

    /// <summary>
    /// By default, <see cref="TokenStream"/>s that are not of the type <see cref="CachingTokenFilter"/> are
    /// wrapped in a <see cref="CachingTokenFilter"/> to ensure an efficient reset - if you are already using
    /// a different caching <see cref="TokenStream"/> impl and you don't want it to be wrapped, set this to
    /// false. This setting is ignored when a term vector based TokenStream is supplied, since it can
    /// be reset efficiently.
    /// </summary>
    public virtual void SetWrapIfNotCachingTokenFilter(bool wrap)
    {
        this.wrapToCaching = wrap;
    }

    /// <summary>
    /// A threshold of number of characters to analyze. When a TokenStream based on term vectors with
    /// offsets and positions are supplied, this setting does not apply.
    /// </summary>
    protected internal void SetMaxDocCharsToAnalyze(int maxDocCharsToAnalyze)
    {
        this.maxDocCharsToAnalyze = maxDocCharsToAnalyze;
    }
}
