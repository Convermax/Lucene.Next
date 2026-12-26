using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.NGram;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Search.Suggest.Analyzing;

// TODO:
//   - a PostingsFormat that stores super-high-freq terms as
//     a bitset should be a win for the prefix terms?
//     (LUCENE-5052)
//   - we could offer a better integration with
//     DocumentDictionary and NRT?  so that your suggester
//     "automatically" keeps in sync w/ your index

/// <summary>
/// <para>
/// Analyzes the input text and then suggests matches based on prefix matches to any tokens in the
/// indexed text. This also highlights the tokens that match.
/// </para>
/// <para>
/// This suggester supports payloads. Matches are sorted only by the suggest weight; it would be
/// nice to support blended score + weight sort in the future. This means this suggester best applies
/// when there is a strong a-priori ranking of all the suggestions.
/// </para>
/// <para>
/// This suggester supports contexts, including arbitrary binary terms.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class AnalyzingInfixSuggester : Lookup, IDisposable
{
    /// <summary>
    /// edgegrams for searching short prefixes without Prefix Query that's controlled by <see cref="minPrefixChars"/>
    /// </summary>
    protected static readonly string TextgramsFieldName = "textgrams";

    /// <summary>
    /// Field name used for the indexed text.
    /// </summary>
    protected static readonly string TextFieldName = "text";

    /// <summary>
    /// Field name used for the indexed text, as a StringField, for exact lookup.
    /// </summary>
    protected static readonly string ExactTextFieldName = "exacttext";

    /// <summary>
    /// Field name used for the indexed context, as a StringField and a SortedSetDocValuesField, for
    /// filtering.
    /// </summary>
    protected static readonly string ContextsFieldName = "contexts";

    /// <summary>
    /// Analyzer used at search time
    /// </summary>
    protected readonly Analyzer queryAnalyzer;

    /// <summary>
    /// Analyzer used at index time
    /// </summary>
    protected readonly Analyzer indexAnalyzer;

    private readonly Directory dir;
    internal readonly int minPrefixChars;

    private readonly bool allTermsRequired;
    private readonly bool highlight;

    private readonly bool commitOnBuild;
    private readonly bool closeIndexWriterOnBuild;

    /// <summary>
    /// Used for ongoing NRT additions/updates. May be null depending on <c>closeIndexWriterOnBuild</c> constructor arg
    /// </summary>
    protected IndexWriter writer;

    /// <summary>
    /// Used to manage concurrent access to writer
    /// </summary>
    protected readonly object writerLock = new object();

    /// <summary>
    /// <see cref="IndexSearcher"/> used for lookups. May be null if <see cref="Directory"/> did not exist on
    /// instantiation and neither <see cref="Build"/>, <see cref="Add"/>, or <see cref="Update"/> have been called
    /// </summary>
    protected SearcherManager searcherMgr;

    /// <summary>
    /// Used to manage concurrent access to searcherMgr
    /// </summary>
    protected readonly ReentrantReadWriteLock searcherMgrLock = new ReentrantReadWriteLock();

    private readonly ReentrantReadWriteLock.ReadLock searcherMgrReadLock;
    private readonly ReentrantReadWriteLock.WriteLock searcherMgrWriteLock;

    /// <summary>
    /// Default minimum number of leading characters before PrefixQuery is used (4).
    /// </summary>
    public static readonly int DefaultMinPrefixChars = 4;

    /// <summary>
    /// Default boolean clause option for multiple terms matching (all terms required).
    /// </summary>
    public static readonly bool DefaultAllTermsRequired = true;

    /// <summary>
    /// Default highlighting option.
    /// </summary>
    public static readonly bool DefaultHighlight = true;

    /// <summary>
    /// Default option to close the IndexWriter once the index has been built.
    /// </summary>
    protected static readonly bool DefaultCloseIndexwriterOnBuild = true;

    /// <summary>
    /// How we sort the postings and search results.
    /// </summary>
    private static readonly Sort Sort = new Sort(new SortField("weight", SortFieldType.Long, true));

    /// <summary>
    /// Create a new instance, loading from a previously built AnalyzingInfixSuggester directory, if it
    /// exists. This directory must be private to the infix suggester (i.e., not an external Lucene
    /// index). Note that <see cref="Dispose"/> will also close the provided directory.
    /// </summary>
    public AnalyzingInfixSuggester(Directory dir, Analyzer analyzer) : this(dir, analyzer, analyzer, DefaultMinPrefixChars, false, DefaultAllTermsRequired, DefaultHighlight)
    {
    }

    /// <summary>
    /// Create a new instance, loading from a previously built AnalyzingInfixSuggester directory, if it
    /// exists. This directory must be private to the infix suggester (i.e., not an external Lucene
    /// index). Note that <see cref="Dispose"/> will also close the provided directory.
    /// </summary>
    /// <param name="minPrefixChars">Minimum number of leading characters before PrefixQuery is used (default
    ///     4). Prefixes shorter than this are indexed as character ngrams (increasing index size but
    ///     making lookups faster).</param>
    /// <param name="commitOnBuild">Call commit after the index has finished building. This would persist the
    ///     suggester index to disk and future instances of this suggester can use this pre-built
    ///     dictionary.</param>
    public AnalyzingInfixSuggester(Directory dir, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int minPrefixChars, bool commitOnBuild) : this(dir, indexAnalyzer, queryAnalyzer, minPrefixChars, commitOnBuild, DefaultAllTermsRequired, DefaultHighlight)
    {
    }

    /// <summary>
    /// Create a new instance, loading from a previously built AnalyzingInfixSuggester directory, if it
    /// exists. This directory must be private to the infix suggester (i.e., not an external Lucene
    /// index). Note that <see cref="Dispose"/> will also close the provided directory.
    /// </summary>
    /// <param name="minPrefixChars">Minimum number of leading characters before PrefixQuery is used (default
    ///     4). Prefixes shorter than this are indexed as character ngrams (increasing index size but
    ///     making lookups faster).</param>
    /// <param name="commitOnBuild">Call commit after the index has finished building. This would persist the
    ///     suggester index to disk and future instances of this suggester can use this pre-built
    ///     dictionary.</param>
    /// <param name="allTermsRequired">All terms in the suggest query must be matched.</param>
    /// <param name="highlight">Highlight suggest query in suggestions.</param>
    public AnalyzingInfixSuggester(Directory dir, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int minPrefixChars, bool commitOnBuild, bool allTermsRequired, bool highlight) : this(dir, indexAnalyzer, queryAnalyzer, minPrefixChars, commitOnBuild, allTermsRequired, highlight, DefaultCloseIndexwriterOnBuild)
    {
    }

    /// <summary>
    /// Create a new instance, loading from a previously built AnalyzingInfixSuggester directory, if it
    /// exists. This directory must be private to the infix suggester (i.e., not an external Lucene
    /// index). Note that <see cref="Dispose"/> will also close the provided directory.
    /// </summary>
    /// <param name="minPrefixChars">Minimum number of leading characters before PrefixQuery is used (default
    ///     4). Prefixes shorter than this are indexed as character ngrams (increasing index size but
    ///     making lookups faster).</param>
    /// <param name="commitOnBuild">Call commit after the index has finished building. This would persist the
    ///     suggester index to disk and future instances of this suggester can use this pre-built
    ///     dictionary.</param>
    /// <param name="allTermsRequired">All terms in the suggest query must be matched.</param>
    /// <param name="highlight">Highlight suggest query in suggestions.</param>
    /// <param name="closeIndexWriterOnBuild">If true, the IndexWriter will be closed after the index has
    ///     finished building.</param>
    public AnalyzingInfixSuggester(Directory dir, Analyzer indexAnalyzer, Analyzer queryAnalyzer, int minPrefixChars, bool commitOnBuild, bool allTermsRequired, bool highlight, bool closeIndexWriterOnBuild)
    {
        if (minPrefixChars < 0)
        {
            throw new ArgumentException("minPrefixChars must be >= 0; got: " + minPrefixChars);
        }

        this.queryAnalyzer = queryAnalyzer;
        this.indexAnalyzer = indexAnalyzer;
        this.dir = dir;
        this.minPrefixChars = minPrefixChars;
        this.commitOnBuild = commitOnBuild;
        this.allTermsRequired = allTermsRequired;
        this.highlight = highlight;
        this.closeIndexWriterOnBuild = closeIndexWriterOnBuild;
        searcherMgrReadLock = searcherMgrLock.GetReadLock();
        searcherMgrWriteLock = searcherMgrLock.GetWriteLock();

        if (DirectoryReader.IndexExists(dir))
        {
            // Already built; open it:
            searcherMgr = new SearcherManager(dir, null);
        }
    }

    private void SetAndCloseOldSearcherManager(SearcherManager newSearcherMgr)
    {
        searcherMgrWriteLock.Lock();
        try
        {
            SearcherManager oldSearcherMgr = searcherMgr;
            searcherMgr = newSearcherMgr;
            if (oldSearcherMgr != null)
            {
                oldSearcherMgr.Dispose();
            }
        }
        finally
        {
            searcherMgrWriteLock.Unlock();
        }
    }

    /// <summary>
    /// Override this to customize index settings, e.g. which codec to use.
    /// </summary>
    protected virtual IndexWriterConfig GetIndexWriterConfig(Analyzer indexAnalyzer, OpenMode openMode)
    {
        IndexWriterConfig iwc = new IndexWriterConfig(indexAnalyzer);
        iwc.OpenMode = openMode;

        // This way all merged segments will be sorted at
        // merge time, allow for per-segment early termination
        // when those segments are searched:
        iwc.IndexSort = Sort;

        return iwc;
    }

    /// <summary>
    /// Subclass can override to choose a specific <see cref="Directory"/> implementation.
    /// </summary>
    protected virtual Directory GetDirectory(FileSystemInfo path)
    {
        return FSDirectory.Open(path);
    }

    public override void Build(IInputIterator iter)
    {
        lock (writerLock)
        {
            if (writer != null)
            {
                writer.Dispose();
                writer = null;
            }

            try
            {
                // First pass: build a temporary normal Lucene index,
                // just indexing the suggestions as they iterate:
                writer = new IndexWriter(dir, GetIndexWriterConfig(GramAnalyzer, OpenMode.Create));
                // long t0 = System.nanoTime();

                // TODO: use threads?
                BytesRef text;
                while ((text = iter.Next()) != null)
                {
                    BytesRef payload;
                    if (iter.HasPayloads())
                    {
                        payload = iter.Payload();
                    }
                    else
                    {
                        payload = null;
                    }

                    Add(text, iter.Contexts(), iter.Weight(), payload);
                }

                // System.out.println("initial indexing time: " + ((System.nanoTime()-t0)/1000000) + "
                // msec");
                if (commitOnBuild || closeIndexWriterOnBuild)
                {
                    Commit();
                }

                SetAndCloseOldSearcherManager(new SearcherManager(writer, null));
            }
            catch (Exception)
            {
                if (writer != null)
                {
                    writer.Rollback();
                    writer = null;
                }

                throw;
            }

            if (closeIndexWriterOnBuild)
            {
                writer.Dispose();
                writer = null;
            }
        }
    }

    /// <summary>
    /// Commits all pending changes made to this suggester to disk.
    /// </summary>
    /// <seealso cref="IndexWriter.Commit"/>
    public virtual void Commit()
    {
        if (writer == null)
        {
            if (searcherMgr == null || closeIndexWriterOnBuild == false)
            {
                throw new InvalidOperationException("Cannot commit on an closed writer. Add documents first");
            }
            // else no-op: writer was committed and closed after the index was built, so commit is
            // unnecessary
        }
        else
        {
            writer.Commit();
        }
    }

    private Analyzer GramAnalyzer => new AnonymousAnalyzerWrapper(this);

    private sealed class AnonymousAnalyzerWrapper(AnalyzingInfixSuggester pclass) : AnalyzerWrapper(Analyzer.PerFieldReuseStrategy)
    {
        protected override Analyzer GetWrappedAnalyzer(string fieldName)
        {
            return pclass.indexAnalyzer;
        }

        protected override TokenStreamComponents WrapComponents(string fieldName, TokenStreamComponents components)
        {
            if (Asserts.Enabled && !(!(fieldName.Equals(TextgramsFieldName) && pclass.minPrefixChars == 0)))
                throw new InvalidOperationException("no need \"textgrams\" when minPrefixChars=" + pclass.minPrefixChars);
            if (fieldName.Equals(TextgramsFieldName) && pclass.minPrefixChars > 0)
            {
                // TODO: should use an EdgeNGramTokenFilterFactory here
                TokenFilter filter = new EdgeNGramTokenFilter(components.GetTokenStream(), 1, pclass.minPrefixChars, false);
                return new TokenStreamComponents(components.Source, filter);
            }
            else
            {
                return components;
            }
        }
    }

    private void EnsureOpen()
    {
        lock (writerLock)
        {
            if (writer == null)
            {
                if (DirectoryReader.IndexExists(dir))
                {
                    // Already built; open it:
                    writer = new IndexWriter(dir, GetIndexWriterConfig(GramAnalyzer, OpenMode.Append));
                }
                else
                {
                    writer = new IndexWriter(dir, GetIndexWriterConfig(GramAnalyzer, OpenMode.Create));
                }

                SetAndCloseOldSearcherManager(new SearcherManager(writer, null));
            }
        }
    }

    /// <summary>
    /// Adds a new suggestion. Be sure to use <see cref="Update"/> instead if you want to replace a previous
    /// suggestion. After adding or updating a batch of new suggestions, you must call <see cref="Refresh"/>
    /// in the end in order to see the suggestions in <see cref="Lookup"/>
    /// </summary>
    public virtual void Add(BytesRef text, HashSet<BytesRef> contexts, long weight, BytesRef payload)
    {
        EnsureOpen();
        writer.AddDocument(BuildDocument(text, contexts, weight, payload));
    }

    /// <summary>
    /// Updates a previous suggestion, matching the exact same text as before. Use this to change the
    /// weight or payload of an already added suggestion. If you know this text is not already present
    /// you can use <see cref="Add"/> instead. After adding or updating a batch of new suggestions, you must
    /// call <see cref="Refresh"/> in the end in order to see the suggestions in <see cref="Lookup"/>
    /// </summary>
    public virtual void Update(BytesRef text, HashSet<BytesRef> contexts, long weight, BytesRef payload)
    {
        EnsureOpen();
        writer.UpdateDocument(new Term(ExactTextFieldName, text.Utf8ToString()), BuildDocument(text, contexts, weight, payload));
    }

    private Document BuildDocument(BytesRef text, HashSet<BytesRef> contexts, long weight, BytesRef payload)
    {
        string textString = text.Utf8ToString();
        Document doc = new Document();
        FieldType ft = TextFieldType;
        doc.Add(new Field(TextFieldName, textString, ft));
        if (minPrefixChars > 0)
        {
            doc.Add(new Field(TextgramsFieldName, textString, ft));
        }

        doc.Add(new StringField(ExactTextFieldName, textString, Field.Store.No));
        doc.Add(new BinaryDocValuesField(TextFieldName, text));
        doc.Add(new NumericDocValuesField("weight", weight));
        if (payload != null)
        {
            doc.Add(new BinaryDocValuesField("payloads", payload));
        }

        if (contexts != null)
        {
            foreach (BytesRef context in contexts)
            {
                doc.Add(new StringField(ContextsFieldName, context, Field.Store.No));
                doc.Add(new SortedSetDocValuesField(ContextsFieldName, context));
            }
        }

        return doc;
    }

    /// <summary>
    /// Reopens the underlying searcher; it's best to "batch up" many additions/updates, and then call
    /// refresh once in the end.
    /// </summary>
    public virtual void Refresh()
    {
        if (searcherMgr == null)
        {
            throw new InvalidOperationException("suggester was not built");
        }

        if (writer != null)
        {
            searcherMgr.MaybeRefreshBlocking();
        }
        // else no-op: writer was committed and closed after the index was built
        //             and before searchMgr was constructed, so refresh is unnecessary
    }

    /// <summary>
    /// Subclass can override this method to change the field type of the text field e.g. to change the
    /// index options
    /// </summary>
    protected virtual FieldType TextFieldType
    {
        get
        {
            FieldType ft = new FieldType(TextField.TypeNotStored);
            ft.IndexOptions = IndexOptions.Docs;
            ft.OmitNorms = true;
            return ft;
        }
    }

    public override IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, bool onlyMorePopular, int num)
    {
        return DoLookup(key, contexts, num, allTermsRequired, highlight);
    }

    /// <summary>
    /// Lookup, without any context.
    /// </summary>
    public virtual IList<LookupResult> DoLookup(string key, int num, bool allTermsRequired, bool doHighlight)
    {
        return DoLookup(key, (BooleanQuery)null, num, allTermsRequired, doHighlight);
    }

    /// <summary>
    /// Lookup, with context but without booleans. Context booleans default to SHOULD, so each
    /// suggestion must have at least one of the contexts.
    /// </summary>
    public virtual IList<LookupResult> DoLookup(string key, HashSet<BytesRef> contexts, int num, bool allTermsRequired, bool doHighlight)
    {
        return DoLookup(key, ToQuery(contexts), num, allTermsRequired, doHighlight);
    }

    /// <summary>
    /// This is called if the last token isn't ended (e.g. user did not type a space after it). Return
    /// an appropriate Query clause to add to the BooleanQuery.
    /// </summary>
    protected virtual Query GetLastTokenQuery(string token)
    {
        if (token.Length < minPrefixChars)
        {
            // The leading ngram was directly indexed:
            return new TermQuery(new Term(TextgramsFieldName, token));
        }

        return new PrefixQuery(new Term(TextFieldName, token));
    }

    /// <summary>
    /// Retrieve suggestions, specifying whether all terms must match (<c>allTermsRequired</c>) and
    /// whether the hits should be highlighted (<c>doHighlight</c>).
    /// </summary>
    public virtual IList<LookupResult> DoLookup(string key, Dictionary<BytesRef, Occur> contextInfo, int num, bool allTermsRequired, bool doHighlight)
    {
        return DoLookup(key, ToQuery(contextInfo), num, allTermsRequired, doHighlight);
    }

    private BooleanQuery ToQuery(Dictionary<BytesRef, Occur> contextInfo)
    {
        if (contextInfo == null || contextInfo.IsEmpty())
        {
            return null;
        }

        BooleanQuery.Builder contextFilter = new BooleanQuery.Builder();
        foreach (KeyValuePair<BytesRef, Occur> entry in contextInfo.GetEntrySet())
        {
            AddContextToQuery(contextFilter, entry.Key, entry.Value);
        }

        return contextFilter.Build();
    }

    private BooleanQuery ToQuery(HashSet<BytesRef> contextInfo)
    {
        if (contextInfo == null || contextInfo.IsEmpty())
        {
            return null;
        }

        BooleanQuery.Builder contextFilter = new BooleanQuery.Builder();
        foreach (BytesRef context in contextInfo)
        {
            AddContextToQuery(contextFilter, context, Occur.Should);
        }

        return contextFilter.Build();
    }

    /// <summary>
    /// This method is handy as we do not need access to internal fields such as CONTEXTS_FIELD_NAME in
    /// order to build queries However, here may not be its best location.
    /// </summary>
    /// <param name="query">an instance of @See <see cref="BooleanQuery"/></param>
    /// <param name="context">the context</param>
    /// <param name="clause">one of <see cref="Occur"/></param>
    public virtual void AddContextToQuery(BooleanQuery.Builder query, BytesRef context, Occur clause)
    {
        // NOTE: we "should" wrap this in
        // ConstantScoreQuery, or maybe send this as a
        // Filter instead to search.

        // TODO: if we had a BinaryTermField we could fix
        // this "must be valid ut8f" limitation:
        query.Add(new TermQuery(new Term(ContextsFieldName, context)), clause);
    }

    /// <summary>
    /// This is an advanced method providing the capability to send down to the suggester any arbitrary
    /// lucene query to be used to filter the result of the suggester
    /// </summary>
    /// <param name="key">the keyword being looked for</param>
    /// <param name="contextQuery">an arbitrary Lucene query to be used to filter the result of the suggester.
    ///     <see cref="AddContextToQuery"/> could be used to build this contextQuery.</param>
    /// <param name="num">number of items to return</param>
    /// <param name="allTermsRequired">all searched terms must match or not</param>
    /// <param name="doHighlight">if true, the matching term will be highlighted in the search result</param>
    /// <returns>the result of the suggester</returns>
    /// <exception cref="IOException">f the is IO exception while reading data from the index</exception>
    public override IList<LookupResult> DoLookup(string key, BooleanQuery contextQuery, int num, bool allTermsRequired, bool doHighlight)
    {
        if (searcherMgr == null)
        {
            throw new InvalidOperationException("suggester was not built");
        }

        Occur occur;
        if (allTermsRequired)
        {
            occur = Occur.Must;
        }
        else
        {
            occur = Occur.Should;
        }

        BooleanQuery.Builder query;
        HashSet<string> matchedTokens;
        string prefixToken = null;

        using (TokenStream ts = queryAnalyzer.GetTokenStream("", new StringReader(key.ToString())))
        {
            // long t0 = System.currentTimeMillis();
            ts.Reset();
            ICharTermAttribute termAtt = ts.AddAttribute<ICharTermAttribute>();
            IOffsetAttribute offsetAtt = ts.AddAttribute<IOffsetAttribute>();
            string lastToken = null;
            query = new BooleanQuery.Builder();
            int maxEndOffset = -1;
            matchedTokens = new HashSet<string>();
            while (ts.IncrementToken())
            {
                if (lastToken != null)
                {
                    matchedTokens.Add(lastToken);
                    query.Add(new TermQuery(new Term(TextFieldName, lastToken)), occur);
                }

                lastToken = termAtt.ToString();
                if (lastToken != null)
                {
                    maxEndOffset = Math.Max(maxEndOffset, offsetAtt.EndOffset);
                }
            }

            ts.End();

            if (lastToken != null)
            {
                Query lastQuery;
                if (maxEndOffset == offsetAtt.EndOffset)
                {
                    // Use PrefixQuery (or the ngram equivalent) when
                    // there was no trailing discarded chars in the
                    // string (e.g. whitespace), so that if query does
                    // not end with a space we show prefix matches for
                    // that token:
                    lastQuery = GetLastTokenQuery(lastToken);
                    prefixToken = lastToken;
                }
                else
                {
                    // Use TermQuery for an exact match if there were
                    // trailing discarded chars (e.g. whitespace), so
                    // that if query ends with a space we only show
                    // exact matches for that term:
                    matchedTokens.Add(lastToken);
                    lastQuery = new TermQuery(new Term(TextFieldName, lastToken));
                }

                if (lastQuery != null)
                {
                    query.Add(lastQuery, occur);
                }
            }

            if (contextQuery != null)
            {
                bool allMustNot = true;
                foreach (BooleanClause clause in contextQuery.Clauses)
                {
                    if (clause.Occur != Occur.MustNot)
                    {
                        allMustNot = false;
                        break;
                    }
                }

                if (allMustNot)
                {
                    // All are MUST_NOT: add the contextQuery to the main query instead (not as sub-query)
                    foreach (BooleanClause clause in contextQuery.Clauses)
                    {
                        query.Add(clause);
                    }
                }
                else if (allTermsRequired == false)
                {
                    // We must carefully upgrade the query clauses to MUST:
                    BooleanQuery.Builder newQuery = new BooleanQuery.Builder();
                    newQuery.Add(query.Build(), Occur.Must);
                    newQuery.Add(contextQuery, Occur.Must);
                    query = newQuery;
                }
                else
                {
                    // Add contextQuery as sub-query
                    query.Add(contextQuery, Occur.Must);
                }
            }
        }

        // TODO: we could allow blended sort here, combining
        // weight w/ score.  Now we ignore score and sort only
        // by weight:
        Query finalQuery = FinishQuery(query, allTermsRequired);

        // System.out.println("finalQuery=" + finalQuery);

        // Sort by weight, descending:
        IList<LookupResult> results = null;
        SearcherManager mgr;
        IndexSearcher searcher;
        searcherMgrReadLock.Lock();
        try
        {
            mgr = searcherMgr; // acquire & release on same SearcherManager, via local reference
            searcher = mgr.Acquire();
        }
        finally
        {
            searcherMgrReadLock.Unlock();
        }

        try
        {
            TopFieldCollectorManager c = new TopFieldCollectorManager(Sort, num, null, 1);
            // System.out.println("got searcher=" + searcher);
            TopFieldDocs hits = searcher.Search(finalQuery, c);

            // Slower way if postings are not pre-sorted by weight:
            // hits = searcher.search(query, null, num, SORT);
            results = CreateResults(searcher, hits, num, key, doHighlight, matchedTokens, prefixToken);
        }
        finally
        {
            mgr.Release(searcher);
        }

        // System.out.println((System.currentTimeMillis() - t0) + " ms for infix suggest");
        // System.out.println(results);
        return results;
    }

    /// <summary>
    /// Create the results based on the search hits. Can be overridden by subclass to add particular
    /// behavior (e.g. weight transformation). Note that there is no prefix token (the <c>prefixToken</c> argument will be null) whenever the final token in the incoming request was in
    /// fact finished (had trailing characters, such as white-space).
    /// </summary>
    /// <exception cref="IOException">If there are problems reading fields from the underlying Lucene index.</exception>
    protected virtual IList<LookupResult> CreateResults(IndexSearcher searcher, TopFieldDocs hits, int num, string charSequence, bool doHighlight, HashSet<string> matchedTokens, string prefixToken)
    {
        IList<LeafReaderContext> leaves = searcher.IndexReader.Leaves;
        IList<LookupResult> results = new List<LookupResult>();
        BinaryDocValues textDV = null;
        BinaryDocValues payloadsDV = null;
        int previousDoc = int.MaxValue;
        for (int i = 0; i < hits.ScoreDocs.Length; i++)
        {
            FieldDoc fd = (FieldDoc)hits.ScoreDocs[i];
            // Java gets them anew for each hit. That is only necessary to go back: in a segment the hits lie in the order of their weight
            if (fd.Doc < previousDoc)
            {
                textDV = MultiDocValues.GetBinaryValues(searcher.IndexReader, TextFieldName);
                // This will just be null if app didn't pass payloads to build():
                // TODO: maybe just stored fields?  they compress...
                payloadsDV = MultiDocValues.GetBinaryValues(searcher.IndexReader, "payloads");
            }

            previousDoc = fd.Doc;
            textDV.AdvanceExact(fd.Doc);
            BytesRef term = textDV.BinaryValue;
            string text = term.Utf8ToString();
            long score = (long)fd.Fields.GetValue(0);

            BytesRef payload;
            if (payloadsDV != null)
            {
                if (payloadsDV.AdvanceExact(fd.Doc))
                {
                    payload = BytesRef.DeepCopyOf(payloadsDV.BinaryValue);
                }
                else
                {
                    payload = new BytesRef(BytesRef.EmptyBytes);
                }
            }
            else
            {
                payload = null;
            }

            // Must look up sorted-set by segment:
            int segment = ReaderUtil.GetSubIndex(fd.Doc, leaves);
            SortedSetDocValues contextsDV = leaves[segment].Reader.GetSortedSetDocValues(ContextsFieldName);
            HashSet<BytesRef> contexts;
            if (contextsDV != null)
            {
                contexts = new HashSet<BytesRef>();
                int targetDocID = fd.Doc - leaves[segment].DocBase;
                if (contextsDV.Advance(targetDocID) == targetDocID)
                {
                    for (int j = 0; j < contextsDV.DocValueCount; j++)
                    {
                        BytesRef context = BytesRef.DeepCopyOf(contextsDV.LookupOrd(contextsDV.NextOrd()));
                        contexts.Add(context);
                    }
                }
            }
            else
            {
                contexts = null;
            }

            LookupResult result;

            if (doHighlight)
            {
                result = new LookupResult(text, Highlight(text, matchedTokens, prefixToken), score, payload, contexts);
            }
            else
            {
                result = new LookupResult(text, score, payload, contexts);
            }

            results.Add(result);
        }

        return results;
    }

    /// <summary>
    /// Subclass can override this to tweak the Query before searching.
    /// </summary>
    protected virtual Query FinishQuery(BooleanQuery.Builder @in, bool allTermsRequired)
    {
        return @in.Build();
    }

    /// <summary>
    /// Override this method to customize the Object representing a single highlighted suggestions; the
    /// result is set on each <see cref="Lucene.Search.Suggest.Lookup.LookupResult.HighlightKey"/>
    /// member.
    /// </summary>
    protected virtual object Highlight(string text, HashSet<string> matchedTokens, string prefixToken)
    {
        using (TokenStream ts = queryAnalyzer.GetTokenStream("text", new StringReader(text)))
        {
            ICharTermAttribute termAtt = ts.AddAttribute<ICharTermAttribute>();
            IOffsetAttribute offsetAtt = ts.AddAttribute<IOffsetAttribute>();
            ts.Reset();
            StringBuilder sb = new StringBuilder(text.Length + 16);
            // Java makes a string of each token. Few of them match
            HashSet<string>.AlternateLookup<ReadOnlySpan<char>> matched = matchedTokens.GetAlternateLookup<ReadOnlySpan<char>>();
            int upto = 0;
            while (ts.IncrementToken())
            {
                ReadOnlySpan<char> token = termAtt.Span;
                int startOffset = offsetAtt.StartOffset;
                int endOffset = offsetAtt.EndOffset;
                if (upto < startOffset)
                {
                    AddNonMatch(sb, text.SubstringFromTo(upto, startOffset));
                    upto = startOffset;
                }
                else if (upto > startOffset)
                {
                    continue;
                }

                if (matched.Contains(token))
                {
                    // Token matches.
                    AddWholeMatch(sb, text.SubstringFromTo(startOffset, endOffset), token.ToString());
                    upto = endOffset;
                }
                else if (prefixToken != null && token.StartsWith(prefixToken, StringComparison.Ordinal))
                {
                    AddPrefixMatch(sb, text.SubstringFromTo(startOffset, endOffset), token.ToString(), prefixToken);
                    upto = endOffset;
                }
            }

            ts.End();
            int finalEndOffset = offsetAtt.EndOffset;
            if (upto < finalEndOffset)
            {
                AddNonMatch(sb, text.Substring(upto));
            }

            return sb.ToString();
        }
    }

    /// <summary>
    /// Called while highlighting a single result, to append a non-matching chunk of text from the
    /// suggestion to the provided fragments list.
    /// </summary>
    /// <param name="sb">The <c>StringBuilder</c> to append to</param>
    /// <param name="text">The text chunk to add</param>
    protected virtual void AddNonMatch(StringBuilder sb, string text)
    {
        sb.Append(text);
    }

    /// <summary>
    /// Called while highlighting a single result, to append the whole matched token to the provided
    /// fragments list.
    /// </summary>
    /// <param name="sb">The <c>StringBuilder</c> to append to</param>
    /// <param name="surface">The surface form (original) text</param>
    /// <param name="analyzed">The analyzed token corresponding to the surface form text</param>
    protected virtual void AddWholeMatch(StringBuilder sb, string surface, string analyzed)
    {
        sb.Append("<b>");
        sb.Append(surface);
        sb.Append("</b>");
    }

    /// <summary>
    /// Called while highlighting a single result, to append a matched prefix token, to the provided
    /// fragments list.
    /// </summary>
    /// <param name="sb">The <c>StringBuilder</c> to append to</param>
    /// <param name="surface">The fragment of the surface form (indexed during <see cref="Build"/>, corresponding
    ///     to this match</param>
    /// <param name="analyzed">The analyzed token that matched</param>
    /// <param name="prefixToken">The prefix of the token that matched</param>
    protected internal virtual void AddPrefixMatch(StringBuilder sb, string surface, string analyzed, string prefixToken)
    {
        // TODO: apps can try to invert their analysis logic
        // here, e.g. downcase the two before checking prefix:
        if (prefixToken.Length >= surface.Length)
        {
            AddWholeMatch(sb, surface, analyzed);
            return;
        }

        sb.Append("<b>");
        sb.AppendFromTo(surface, 0, prefixToken.Length);
        sb.Append("</b>");
        sb.Append(surface.Substring(prefixToken.Length));
    }

    public override bool Store(DataOutput @in)
    {
        return false;
    }

    public override bool Load(DataInput @out)
    {
        return false;
    }

    public virtual void Dispose()
    {
        if (searcherMgr != null)
        {
            searcherMgr.Dispose();
            searcherMgr = null;
        }

        if (writer != null)
        {
            writer.Dispose();
            writer = null;
        }

        if (dir != null)
        {
            dir.Dispose();
        }
    }

    public override long RamBytesUsed => 0L;

    public override long Count
    {
        get
        {
            if (searcherMgr == null)
            {
                return 0;
            }

            SearcherManager mgr;
            IndexSearcher searcher;
            searcherMgrReadLock.Lock();
            try
            {
                mgr = searcherMgr; // acquire & release on same SearcherManager, via local reference
                searcher = mgr.Acquire();
            }
            finally
            {
                searcherMgrReadLock.Unlock();
            }

            try
            {
                return searcher.IndexReader.NumDocs;
            }
            finally
            {
                mgr.Release(searcher);
            }
        }
    }
}
