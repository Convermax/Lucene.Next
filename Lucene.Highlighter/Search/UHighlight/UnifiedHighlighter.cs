using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Queries.Spans;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// <para>
/// A Highlighter that can get offsets from either postings (<see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/>), term vectors (<see cref="FieldType.StoreTermVectorOffsets"/>), or via re-analyzing text.
/// </para>
/// <para>
/// This highlighter treats the single original document as the whole corpus, and then scores
/// individual passages as if they were documents in this corpus. It uses a <see cref="BreakIterator"/> to
/// find passages in the text; by default it breaks using <see cref="BreakIterator.GetSentenceInstance(Locale)">getSentenceInstance(Locale.ROOT)</see>. It then iterates in
/// parallel (merge sorting by offset) through the positions of all terms from the query, coalescing
/// those hits that occur in a single passage into a <see cref="Passage"/>, and then scores each Passage
/// using a separate <see cref="PassageScorer"/>. Passages are finally formatted into highlighted snippets
/// with a <see cref="PassageFormatter"/>.
/// </para>
/// <para>
/// You can customize the behavior by configuring a <see cref="Builder"/> (see <see cref="Builder(IndexSearcher, Analyzer)"/>), or by subclassing and overriding some methods. Some
/// important hooks:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="GetBreakIterator(string)"/>: Customize how the text is divided into passages.</description></item>
/// <item><description><see cref="GetScorer(string)"/>: Customize how passages are ranked.</description></item>
/// <item><description><see cref="GetFormatter(string)"/>: Customize how snippets are formatted.</description></item>
/// <item><description><see cref="GetPassageSortComparator(string)"/>: Customize how snippets are formatted.</description></item>
/// </list>
/// <para>
/// This is thread-safe.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class UnifiedHighlighter
{
    protected internal static readonly char MultivalSepChar = (char)0;

    public static readonly int DefaultMaxLength = 10000;

    public static readonly int DefaultCacheCharsThreshold = 524288; // ~ 1 MB (2 byte chars)

    protected static readonly ILabelledCharArrayMatcher[] ZeroLenAutomataArray = new ILabelledCharArrayMatcher[0];

    // Defaults used by the Builder.
    private static readonly bool DefaultEnableMultiTermQuery = true;
    private static readonly bool DefaultEnableHighlightPhrasesStrictly = true;
    private static readonly bool DefaultEnableWeightMatches = true;
    private static readonly bool DefaultEnableRelevancyOverSpeed = true;
    private static readonly Func<BreakIterator> DefaultBreakIterator = () => BreakIterator.GetSentenceInstance(Locale.Root);
    private static readonly PassageScorer DefaultPassageScorer = new PassageScorer();
    private static readonly PassageFormatter DefaultPassageFormatter = new DefaultPassageFormatter();
    private static readonly int DefaultMaxHighlightPassages = -1;
    private static readonly IComparer<Passage> DefaultPassageSortComparator = Comparer<Passage>.Create((a, b) => a.StartOffset.CompareTo(b.StartOffset));

    protected readonly IndexSearcher searcher; // if null, can only use highlightWithoutSearcher

    protected readonly Analyzer indexAnalyzer;

    // lazy initialized with double-check locking; protected so subclass can init
    protected volatile FieldInfos fieldInfos;

    private readonly Predicate<string> fieldMatcher;

    private readonly Func<string, HashSet<string>> maskedFieldsFunc;

    private readonly HashSet<HighlightFlag> flags;

    private readonly int maxLength;

    // BreakIterator is stateful so we use a Supplier factory method
    private readonly Func<BreakIterator> breakIterator;

    private readonly PassageScorer scorer;

    private readonly PassageFormatter formatter;

    private readonly int maxNoHighlightPassages;

    private readonly int cacheFieldValCharsThreshold;

    private readonly IComparer<Passage> passageSortComparator;

    /// <summary>
    /// Builder for UnifiedHighlighter.
    /// </summary>
    public class Builder
    {
        /// <summary>
        /// If null, can only use highlightWithoutSearcher.
        /// </summary>
        internal readonly IndexSearcher searcher;

        internal readonly Analyzer indexAnalyzer;
        internal Predicate<string> fieldMatcher;

        internal Func<string, HashSet<string>> maskedFieldsFunc;
        internal HashSet<HighlightFlag> flags;
        internal bool handleMultiTermQuery = DefaultEnableMultiTermQuery;
        internal bool highlightPhrasesStrictly = DefaultEnableHighlightPhrasesStrictly;
        internal bool passageRelevancyOverSpeed = DefaultEnableRelevancyOverSpeed;
        internal bool weightMatches = DefaultEnableWeightMatches;
        internal int maxLength = DefaultMaxLength;

        /// <summary>
        /// BreakIterator is stateful so we use a Supplier factory method.
        /// </summary>
        internal Func<BreakIterator> breakIterator = DefaultBreakIterator;

        internal PassageScorer scorer = DefaultPassageScorer;
        internal PassageFormatter formatter = DefaultPassageFormatter;
        internal int maxNoHighlightPassages = DefaultMaxHighlightPassages;
        internal int cacheFieldValCharsThreshold = DefaultCacheCharsThreshold;
        internal IComparer<Passage> passageSortComparator = DefaultPassageSortComparator;

        /// <summary>
        /// Constructor for UH builder which accepts <see cref="IndexSearcher"/> and <see cref="Analyzer"/> objects.
        /// <see cref="IndexSearcher"/> object can only be null when <see cref="HighlightWithoutSearcher(string, Query, string, int)"/> is used.
        /// </summary>
        /// <param name="searcher">- <see cref="IndexSearcher"/></param>
        /// <param name="indexAnalyzer">- <see cref="Analyzer"/></param>
        public Builder(IndexSearcher searcher, Analyzer indexAnalyzer)
        {
            this.searcher = searcher;
            this.indexAnalyzer = indexAnalyzer;
        }

        /// <summary>
        /// <para>
        /// User-defined set of <see cref="HighlightFlag"/> values which will override the flags set by <see cref="WithHandleMultiTermQuery(bool)"/>, <see cref="WithHighlightPhrasesStrictly(bool)"/>, <see cref="WithPassageRelevancyOverSpeed(bool)"/> and <see cref="WithWeightMatches(bool)"/>.
        /// </para>
        /// <para>
        /// Here the user can either specify the set of <see cref="HighlightFlag"/>s to be applied or use
        /// the boolean flags to populate final list of <see cref="HighlightFlag"/>s.
        /// </para>
        /// <para>
        /// The given flags are validated like the boolean options: <see cref="HighlightFlag.WeightMatches"/> is only applied if <see cref="HighlightFlag.MultiTermQuery"/>,
        /// <see cref="HighlightFlag.Phrases"/> and <see cref="HighlightFlag.PassageRelevancyOverSpeed"/> are also
        /// present, otherwise it is dropped.
        /// </para>
        /// </summary>
        /// <param name="values">- set of <see cref="HighlightFlag"/> values.</param>
        public virtual Builder WithFlags(HashSet<HighlightFlag> values)
        {
            this.flags = values;
            return this;
        }

        /// <summary>
        /// Here position sensitive queries (e.g. phrases and <see cref="SpanQuery"/>ies) are highlighted
        /// strictly based on query matches (slower) versus any/all occurrences of the underlying terms.
        /// By default it's enabled, but there's no overhead if such queries aren't used.
        /// </summary>
        public virtual Builder WithHighlightPhrasesStrictly(bool value)
        {
            this.highlightPhrasesStrictly = value;
            return this;
        }

        /// <summary>
        /// Here <see cref="Lucene.Search.MultiTermQuery"/> derivatives will be highlighted. By
        /// default it's enabled. MTQ highlighting can be expensive, particularly when using offsets in
        /// postings.
        /// </summary>
        public virtual Builder WithHandleMultiTermQuery(bool value)
        {
            this.handleMultiTermQuery = value;
            return this;
        }

        /// <summary>
        /// Passage relevancy is more important than speed. True by default.
        /// </summary>
        public virtual Builder WithPassageRelevancyOverSpeed(bool value)
        {
            this.passageRelevancyOverSpeed = value;
            return this;
        }

        /// <summary>
        /// Internally use the <see cref="Weight.GetMatches(LeafReaderContext, int)"/> API for highlighting. It's
        /// more accurate to the query, and the snippets can be a little different for phrases because
        /// the whole phrase is marked up instead of each word. The passage relevancy calculation can be
        /// different (maybe worse?) and it's slower when highlighting many fields. Use of this flag
        /// requires <see cref="HighlightFlag.MultiTermQuery"/> and <see cref="HighlightFlag.Phrases"/> and <see cref="HighlightFlag.PassageRelevancyOverSpeed"/>. True by default because those booleans are true
        /// by default.
        /// </summary>
        public virtual Builder WithWeightMatches(bool value)
        {
            this.weightMatches = value;
            return this;
        }

        /// <summary>
        /// The text to be highlight is effectively truncated by this length.
        /// </summary>
        public virtual Builder WithMaxLength(int value)
        {
            if (value < 0 || value == int.MaxValue)
            {
                // two reasons: no overflow problems in BreakIterator.preceding(offset+1),
                // our sentinel in the offsets queue uses this value to terminate.
                throw new ArgumentException("maxLength must be < Integer.MAX_VALUE");
            }

            this.maxLength = value;
            return this;
        }

        public virtual Builder WithBreakIterator(Func<BreakIterator> value)
        {
            this.breakIterator = value;
            return this;
        }

        public virtual Builder WithFieldMatcher(Predicate<string> value)
        {
            this.fieldMatcher = value;
            return this;
        }

        /// <summary>
        /// <para>
        /// Set up a function that given a field returns a set of masked fields whose matches are
        /// combined to highlight the given field. Masked fields should not include the original field.
        /// This is useful when you want to highlight a field based on matches from several fields.
        /// </para>
        /// <para>
        /// Note: All masked fields must share the same source as the field being highlighted,
        /// otherwise their offsets will not correspond to the highlighted field.
        /// </para>
        /// <para>
        /// Note: Only the field being highlighted must provide an original source value (e.g. through
        /// stored field), other masked fields don't need it.
        /// </para>
        /// </summary>
        public virtual Builder WithMaskedFieldsFunc(Func<string, HashSet<string>> maskedFieldsFunc)
        {
            this.maskedFieldsFunc = maskedFieldsFunc;
            return this;
        }

        public virtual Builder WithScorer(PassageScorer value)
        {
            this.scorer = value;
            return this;
        }

        public virtual Builder WithFormatter(PassageFormatter value)
        {
            this.formatter = value;
            return this;
        }

        public virtual Builder WithMaxNoHighlightPassages(int value)
        {
            this.maxNoHighlightPassages = value;
            return this;
        }

        public virtual Builder WithCacheFieldValCharsThreshold(int value)
        {
            this.cacheFieldValCharsThreshold = value;
            return this;
        }

        public virtual Builder WithPassageSortComparator(IComparer<Passage> value)
        {
            this.passageSortComparator = value;
            return this;
        }

        public virtual UnifiedHighlighter Build()
        {
            return new UnifiedHighlighter(this);
        }

        /// <summary>
        /// ... as passed in from the Builder constructor.
        /// </summary>
        public virtual IndexSearcher IndexSearcher => searcher;

        /// <summary>
        /// ... as passed in from the Builder constructor.
        /// </summary>
        public virtual Analyzer IndexAnalyzer => indexAnalyzer;

        public virtual HashSet<HighlightFlag> Flags => flags;
    }

    /// <summary>
    /// Creates a <see cref="Builder"/> object where <see cref="IndexSearcher"/> and <see cref="Analyzer"/> are not null.
    /// </summary>
    /// <param name="searcher">- a <see cref="IndexSearcher"/> object.</param>
    /// <param name="indexAnalyzer">- a <see cref="Analyzer"/> object.</param>
    /// <returns>a <see cref="Builder"/> object</returns>
    public static Builder GetBuilder(IndexSearcher searcher, Analyzer indexAnalyzer)
    {
        return new Builder(searcher, indexAnalyzer);
    }

    /// <summary>
    /// Creates a <see cref="Builder"/> object in which you can only use <see cref="UnifiedHighlighter.HighlightWithoutSearcher(string, Query, string, int)"/> for highlighting.
    /// </summary>
    /// <param name="indexAnalyzer">- a <see cref="Analyzer"/> object.</param>
    /// <returns>a <see cref="Builder"/> object</returns>
    public static Builder BuilderWithoutSearcher(Analyzer indexAnalyzer)
    {
        return new Builder(null, indexAnalyzer);
    }

    /// <summary>
    /// Constructs the highlighter with the given <see cref="Builder"/>.
    /// </summary>
    /// <param name="builder">- a <see cref="Builder"/> object.</param>
    public UnifiedHighlighter(Builder builder)
    {
        this.searcher = builder.searcher;
        this.indexAnalyzer = Objects.RequireNonNull(builder.indexAnalyzer, "indexAnalyzer is required (even if in some circumstances it isn't used)");
        this.flags = EvaluateFlags(builder);
        this.maxLength = builder.maxLength;
        this.breakIterator = builder.breakIterator;
        this.fieldMatcher = builder.fieldMatcher;
        this.maskedFieldsFunc = builder.maskedFieldsFunc;
        this.scorer = builder.scorer;
        this.formatter = builder.formatter;
        this.maxNoHighlightPassages = builder.maxNoHighlightPassages;
        this.cacheFieldValCharsThreshold = builder.cacheFieldValCharsThreshold;
        this.passageSortComparator = builder.passageSortComparator;
    }

    /// <summary>
    /// Extracts matching terms
    /// </summary>
    protected static HashSet<Term> ExtractTerms(Query query)
    {
        HashSet<Term> queryTerms = new HashSet<Term>();
        query.Visit(QueryVisitor.TermCollector(queryTerms));
        return queryTerms;
    }

    /// <summary>
    /// This method returns the set of of <see cref="HighlightFlag"/>s, which will be applied to the UH
    /// object. The output depends on the values provided to <see cref="Builder.WithHandleMultiTermQuery(bool)"/>, <see cref="Builder.WithHighlightPhrasesStrictly(bool)"/>, <see cref="Builder.WithPassageRelevancyOverSpeed(bool)"/> and <see cref="Builder.WithWeightMatches(bool)"/>.
    /// </summary>
    /// <param name="shouldHandleMultiTermQuery">- flag for adding Multi-term query</param>
    /// <param name="shouldHighlightPhrasesStrictly">- flag for adding phrase highlighting</param>
    /// <param name="shouldPassageRelevancyOverSpeed">- flag for adding passage relevancy</param>
    /// <param name="shouldEnableWeightMatches">- flag for enabling weight matches</param>
    /// <returns>a set of <see cref="HighlightFlag"/>s.</returns>
    protected virtual HashSet<HighlightFlag> EvaluateFlags(bool shouldHandleMultiTermQuery, bool shouldHighlightPhrasesStrictly, bool shouldPassageRelevancyOverSpeed, bool shouldEnableWeightMatches)
    {
        HashSet<HighlightFlag> highlightFlags = EnumSet<HighlightFlag>.NoneOf(typeof(HighlightFlag));
        if (shouldHandleMultiTermQuery)
        {
            highlightFlags.Add(HighlightFlag.MultiTermQuery);
        }

        if (shouldHighlightPhrasesStrictly)
        {
            highlightFlags.Add(HighlightFlag.Phrases);
        }

        if (shouldPassageRelevancyOverSpeed)
        {
            highlightFlags.Add(HighlightFlag.PassageRelevancyOverSpeed);
        }

        // Evaluate if WEIGHT_MATCHES can be added as a flag.
        bool applyWeightMatches = highlightFlags.Contains(HighlightFlag.MultiTermQuery) && highlightFlags.Contains(HighlightFlag.Phrases) && highlightFlags.Contains(HighlightFlag.PassageRelevancyOverSpeed) /* User can also opt-out of WEIGHT_MATCHES. */ && shouldEnableWeightMatches;

        if (applyWeightMatches)
        {
            highlightFlags.Add(HighlightFlag.WeightMatches);
        }

        return highlightFlags;
    }

    /// <summary>
    /// Evaluate the highlight flags. This is called only once when the Builder object is used to
    /// create a UH object.
    /// </summary>
    /// <param name="uhBuilder">- <see cref="Builder"/> object.</param>
    /// <returns><see cref="HighlightFlag"/>s.</returns>
    protected virtual HashSet<HighlightFlag> EvaluateFlags(Builder uhBuilder)
    {
        HashSet<HighlightFlag> builderFlags = uhBuilder.flags;
        if (builderFlags != null)
        {
            // Explicitly provided flags still go through the consistency checks of the boolean variant.
            return EvaluateFlags(builderFlags.Contains(HighlightFlag.MultiTermQuery), builderFlags.Contains(HighlightFlag.Phrases), builderFlags.Contains(HighlightFlag.PassageRelevancyOverSpeed), builderFlags.Contains(HighlightFlag.WeightMatches));
        }

        return EvaluateFlags(uhBuilder.handleMultiTermQuery, uhBuilder.highlightPhrasesStrictly, uhBuilder.passageRelevancyOverSpeed, uhBuilder.weightMatches);
    }

    /// <summary>
    /// Returns the predicate to use for extracting the query part that must be highlighted. By default
    /// only queries that target the current field are kept. (AKA requireFieldMatch)
    /// </summary>
    protected virtual Predicate<string> GetFieldMatcher(string field)
    {
        if (fieldMatcher != null)
        {
            return fieldMatcher;
        }
        else
        {
            // requireFieldMatch = true
            return qf => field.Equals(qf);
        }
    }

    protected virtual HashSet<string> GetMaskedFields(string field)
    {
        return maskedFieldsFunc == null ? null : maskedFieldsFunc(field);
    }

    /// <summary>
    /// Returns the <see cref="HighlightFlag"/>s applicable for the current UH instance.
    /// </summary>
    protected internal virtual HashSet<HighlightFlag> GetFlags(string field)
    {
        return flags;
    }

    /// <summary>
    /// The maximum content size to process. Content will be truncated to this size before
    /// highlighting. Typically snippets closer to the beginning of the document better summarize its
    /// content.
    /// </summary>
    public virtual int MaxLength => maxLength;

    /// <summary>
    /// <para>
    /// Returns the <see cref="BreakIterator"/> to use for dividing text into passages. This returns <see cref="BreakIterator.GetSentenceInstance(Locale)"/> by default; subclasses can override to customize.
    /// </para>
    /// <para>
    /// Note: this highlighter will call <see cref="BreakIterator.Preceding(int)"/> and <see cref="BreakIterator.Next()"/> many times on it. The default generic JDK implementation of <c>preceding</c> performs poorly.
    /// </para>
    /// </summary>
    protected virtual BreakIterator GetBreakIterator(string field)
    {
        return breakIterator();
    }

    /// <summary>
    /// Returns the <see cref="PassageScorer"/> to use for ranking passages.
    /// </summary>
    protected virtual PassageScorer GetScorer(string field)
    {
        return scorer;
    }

    /// <summary>
    /// Returns the <see cref="PassageFormatter"/> to use for formatting passages into highlighted snippets.
    /// </summary>
    protected internal virtual PassageFormatter GetFormatter(string field)
    {
        return formatter;
    }

    /// <summary>
    /// Returns the <see cref="IComparer{T}"/> to use for finally sorting passages.
    /// </summary>
    protected virtual IComparer<Passage> GetPassageSortComparator(string field)
    {
        return passageSortComparator;
    }

    /// <summary>
    /// Returns the number of leading passages (as delineated by the <see cref="BreakIterator"/>) when no
    /// highlights could be found. If it's less than 0 (the default) then this defaults to the <c>maxPassages</c> parameter given for each request. If this is 0 then the resulting highlight is
    /// null (not formatted).
    /// </summary>
    protected virtual int GetMaxNoHighlightPassages(string field)
    {
        return maxNoHighlightPassages;
    }

    /// <summary>
    /// Limits the amount of field value pre-fetching until this threshold is passed. The highlighter
    /// internally highlights in batches of documents sized on the sum field value length (in chars) of
    /// the fields to be highlighted (bounded by <see cref="MaxLength"/> for each field). By setting
    /// this to 0, you can force documents to be fetched and highlighted one at a time, which you
    /// usually shouldn't do. The default is 524288 chars which translates to about a megabyte.
    /// However, note that the highlighter sometimes ignores this and highlights one document at a time
    /// (without caching a bunch of documents in advance) when it can detect there's no point in it --
    /// such as when all fields will be highlighted via re-analysis as one example.
    /// </summary>
    public virtual int CacheFieldValCharsThreshold => cacheFieldValCharsThreshold;

    /// <summary>
    /// ... as passed in from constructor.
    /// </summary>
    public virtual IndexSearcher IndexSearcher => searcher;

    /// <summary>
    /// ... as passed in from constructor.
    /// </summary>
    public virtual Analyzer IndexAnalyzer => indexAnalyzer;

    /// <summary>
    /// Source of term offsets; essential for highlighting.
    /// </summary>
    public enum OffsetSource
    {
        Postings, TermVectors, Analysis, PostingsWithTermVectors, NoneNeeded
    }

    /// <summary>
    /// <para>
    /// Determine the offset source for the specified field. The default algorithm is as follows:
    /// </para>
    /// <list type="number">
    /// <item><description>This calls <see cref="GetFieldInfo(string)"/>. Note this returns null if there is no searcher
    ///       or if the field isn't found there.</description></item>
    /// <item><description>If there's a field info it has <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/> then <see cref="OffsetSource.Postings"/>
    ///       is returned.</description></item>
    /// <item><description>If there's a field info and <see cref="FieldInfo.HasTermVectors"/> then <see cref="OffsetSource.TermVectors"/> is returned (note we can't check here if the TV has offsets;
    ///       if there isn't then an exception will get thrown down the line).</description></item>
    /// <item><description>Fall-back: <see cref="OffsetSource.Analysis"/> is returned.</description></item>
    /// </list>
    /// <para>
    /// Note that the highlighter sometimes switches to something else based on the query, such as
    /// if you have <see cref="OffsetSource.PostingsWithTermVectors"/> but in fact don't need term
    /// vectors.
    /// </para>
    /// </summary>
    protected virtual OffsetSource GetOffsetSource(string field)
    {
        FieldInfo fieldInfo = GetFieldInfo(field);
        if (fieldInfo != null)
        {
            if (fieldInfo.IndexOptions == IndexOptions.DocsAndFreqsAndPositionsAndOffsets)
            {
                return fieldInfo.HasTermVectors ? OffsetSource.PostingsWithTermVectors : OffsetSource.Postings;
            }

            if (fieldInfo.HasTermVectors)
            { // unfortunately we can't also check if the TV has offsets
                return OffsetSource.TermVectors;
            }
        }

        return OffsetSource.Analysis;
    }

    /// <summary>
    /// Called by the default implementation of <see cref="GetOffsetSource(string)"/>. If there is no
    /// searcher then we simply always return null.
    /// </summary>
    protected virtual FieldInfo GetFieldInfo(string field)
    {
        if (searcher == null)
        {
            return null;
        }
        // Need thread-safety for lazy-init but lets avoid 'synchronized' by using double-check locking
        // idiom
        FieldInfos fieldInfos = this.fieldInfos; // note: it's volatile; read once
        if (fieldInfos == null)
        {
            lock (this)
            {
                fieldInfos = this.fieldInfos;
                if (fieldInfos == null)
                {
                    fieldInfos = FieldInfos.GetMergedFieldInfos(searcher.IndexReader);
                    this.fieldInfos = fieldInfos;
                }
            }
        }

        return fieldInfos.GetFieldInfo(field);
    }

    /// <summary>
    /// Highlights the top passages from a single field.
    /// </summary>
    /// <param name="field">field name to highlight. Must have a stored string value and also be indexed with
    ///     offsets.</param>
    /// <param name="query">query to highlight.</param>
    /// <param name="topDocs">TopDocs containing the summary result documents to highlight.</param>
    /// <returns>Array of formatted snippets corresponding to the documents in <c>topDocs</c>. If
    ///     no highlights were found for a document, the first sentence for the field will be returned.</returns>
    /// <exception cref="IOException">if an I/O error occurred during processing</exception>
    /// <exception cref="ArgumentException">if <c>field</c> was indexed without <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/></exception>
    public virtual string[] Highlight(string field, Query query, TopDocs topDocs)
    {
        return Highlight(field, query, topDocs, 1);
    }

    /// <summary>
    /// Highlights the top-N passages from a single field.
    /// </summary>
    /// <param name="field">field name to highlight. Must have a stored string value.</param>
    /// <param name="query">query to highlight.</param>
    /// <param name="topDocs">TopDocs containing the summary result documents to highlight.</param>
    /// <param name="maxPassages">The maximum number of top-N ranked passages used to form the highlighted
    ///     snippets.</param>
    /// <returns>Array of formatted snippets corresponding to the documents in <c>topDocs</c>. If
    ///     no highlights were found for a document, the first <c>maxPassages</c> sentences from the
    ///     field will be returned.</returns>
    /// <exception cref="IOException">if an I/O error occurred during processing</exception>
    /// <exception cref="ArgumentException">if <c>field</c> was indexed without <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/></exception>
    public virtual string[] Highlight(string field, Query query, TopDocs topDocs, int maxPassages)
    {
        Dictionary<string, string[]> res = HighlightFields(new string[] { field }, query, topDocs, new int[] { maxPassages });
        return res.GetValueOrDefault(field);
    }

    /// <summary>
    /// <para>
    /// Highlights the top passages from multiple fields.
    /// </para>
    /// <para>
    /// Conceptually, this behaves as a more efficient form of:
    /// </para>
    /// <code>
    /// Map m = new HashMap();
    /// for (String field : fields) {
    /// m.put(field, highlight(field, query, topDocs));
    /// }
    /// return m;
    /// </code>
    /// </summary>
    /// <param name="fields">field names to highlight. Must have a stored string value.</param>
    /// <param name="query">query to highlight.</param>
    /// <param name="topDocs">TopDocs containing the summary result documents to highlight.</param>
    /// <returns>Map keyed on field name, containing the array of formatted snippets corresponding to
    ///     the documents in <c>topDocs</c>. If no highlights were found for a document, the
    ///     first sentence from the field will be returned.</returns>
    /// <exception cref="IOException">if an I/O error occurred during processing</exception>
    /// <exception cref="ArgumentException">if <c>field</c> was indexed without <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/></exception>
    public virtual Dictionary<string, string[]> HighlightFields(string[] fields, Query query, TopDocs topDocs)
    {
        int[] maxPassages = new int[fields.Length];
        Arrays.Fill(maxPassages, 1);
        return HighlightFields(fields, query, topDocs, maxPassages);
    }

    /// <summary>
    /// <para>
    /// Highlights the top-N passages from multiple fields.
    /// </para>
    /// <para>
    /// Conceptually, this behaves as a more efficient form of:
    /// </para>
    /// <code>
    /// Map m = new HashMap();
    /// for (String field : fields) {
    /// m.put(field, highlight(field, query, topDocs, maxPassages));
    /// }
    /// return m;
    /// </code>
    /// </summary>
    /// <param name="fields">field names to highlight. Must have a stored string value.</param>
    /// <param name="query">query to highlight.</param>
    /// <param name="topDocs">TopDocs containing the summary result documents to highlight.</param>
    /// <param name="maxPassages">The maximum number of top-N ranked passages per-field used to form the
    ///     highlighted snippets.</param>
    /// <returns>Map keyed on field name, containing the array of formatted snippets corresponding to
    ///     the documents in <c>topDocs</c>. If no highlights were found for a document, the
    ///     first <c>maxPassages</c> sentences from the field will be returned.</returns>
    /// <exception cref="IOException">if an I/O error occurred during processing</exception>
    /// <exception cref="ArgumentException">if <c>field</c> was indexed without <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/></exception>
    public virtual Dictionary<string, string[]> HighlightFields(string[] fields, Query query, TopDocs topDocs, int[] maxPassages)
    {
        ScoreDoc[] scoreDocs = topDocs.ScoreDocs;
        int[] docids = new int[scoreDocs.Length];
        for (int i = 0; i < docids.Length; i++)
        {
            docids[i] = scoreDocs[i].Doc;
        }

        return HighlightFields(fields, query, docids, maxPassages);
    }

    /// <summary>
    /// Highlights the top-N passages from multiple fields, for the provided int[] docids.
    /// </summary>
    /// <param name="fieldsIn">field names to highlight. Must have a stored string value.</param>
    /// <param name="query">query to highlight.</param>
    /// <param name="docidsIn">containing the document IDs to highlight.</param>
    /// <param name="maxPassagesIn">The maximum number of top-N ranked passages per-field used to form the
    ///     highlighted snippets.</param>
    /// <returns>Map keyed on field name, containing the array of formatted snippets corresponding to
    ///     the documents in <c>docidsIn</c>. If no highlights were found for a document, the
    ///     first <c>maxPassages</c> from the field will be returned.</returns>
    /// <exception cref="IOException">if an I/O error occurred during processing</exception>
    /// <exception cref="ArgumentException">if <c>field</c> was indexed without <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/></exception>
    public virtual Dictionary<string, string[]> HighlightFields(string[] fieldsIn, Query query, int[] docidsIn, int[] maxPassagesIn)
    {
        Dictionary<string, string[]> snippets = new Dictionary<string, string[]>();
        foreach (KeyValuePair<string, object[]> ent in HighlightFieldsAsObjects(fieldsIn, query, docidsIn, maxPassagesIn).GetEntrySet())
        {
            object[] snippetObjects = ent.Value;
            string[] snippetStrings = new string[snippetObjects.Length];
            snippets.Put(ent.Key, snippetStrings);
            for (int i = 0; i < snippetObjects.Length; i++)
            {
                object snippet = snippetObjects[i];
                if (snippet != null)
                {
                    snippetStrings[i] = snippet.ToString();
                }
            }
        }

        return snippets;
    }

    /// <summary>
    /// Expert: highlights the top-N passages from multiple fields, for the provided int[] docids, to
    /// custom Object as returned by the <see cref="PassageFormatter"/>. Use this API to render to something
    /// other than String.
    /// </summary>
    /// <param name="fieldsIn">field names to highlight. Must have a stored string value.</param>
    /// <param name="query">query to highlight.</param>
    /// <param name="docIdsIn">containing the document IDs to highlight.</param>
    /// <param name="maxPassagesIn">The maximum number of top-N ranked passages per-field used to form the
    ///     highlighted snippets.</param>
    /// <returns>Map keyed on field name, containing the array of formatted snippets corresponding to
    ///     the documents in <c>docIdsIn</c>. If no highlights were found for a document, the
    ///     first <c>maxPassages</c> from the field will be returned.</returns>
    /// <exception cref="IOException">if an I/O error occurred during processing</exception>
    /// <exception cref="ArgumentException">if <c>field</c> was indexed without <see cref="IndexOptions.DocsAndFreqsAndPositionsAndOffsets"/></exception>
    protected internal virtual Dictionary<string, object[]> HighlightFieldsAsObjects(string[] fieldsIn, Query query, int[] docIdsIn, int[] maxPassagesIn)
    {
        if (fieldsIn.Length < 1)
        {
            throw new ArgumentException("fieldsIn must not be empty");
        }

        if (fieldsIn.Length != maxPassagesIn.Length)
        {
            throw new ArgumentException("invalid number of maxPassagesIn");
        }

        if (searcher == null)
        {
            throw new InvalidOperationException("This method requires that an indexSearcher was passed in the " + "constructor.  Perhaps you mean to call highlightWithoutSearcher?");
        }

        // Sort docs & fields for sequential i/o

        // Sort doc IDs w/ index to original order: (copy input arrays since we sort in-place)
        int[] docIds = new int[docIdsIn.Length];
        int[] docInIndexes = new int[docIds.Length]; // fill in ascending order; points into docIdsIn[]
        CopyAndSortDocIdsWithIndex(docIdsIn, docIds, docInIndexes); // latter 2 are "out" params

        // Sort fields w/ maxPassages pair: (copy input arrays since we sort in-place)
        string[] fields = new string[fieldsIn.Length];
        int[] maxPassages = new int[maxPassagesIn.Length];
        CopyAndSortFieldsWithMaxPassages(fieldsIn, maxPassagesIn, fields, maxPassages); // latter 2 are "out" params

        // Init field highlighters (where most of the highlight logic lives, and on a per field basis)
        HashSet<Term> queryTerms = ExtractTerms(query);
        FieldHighlighter[] fieldHighlighters = new FieldHighlighter[fields.Length];
        int numTermVectors = 0;
        int numPostings = 0;
        for (int f = 0; f < fields.Length; f++)
        {
            FieldHighlighter fieldHighlighter = GetFieldHighlighter(fields[f], query, queryTerms, maxPassages[f]);
            fieldHighlighters[f] = fieldHighlighter;

            switch (fieldHighlighter.OffsetSource)
            {
                case OffsetSource.TermVectors:
                    numTermVectors++;
                    break;
                case OffsetSource.Postings:
                    numPostings++;
                    break;
                case OffsetSource.PostingsWithTermVectors:
                    numTermVectors++;
                    numPostings++;
                    break;
                case OffsetSource.Analysis:
                case OffsetSource.NoneNeeded:
                default:
                    // do nothing
                    break;
            }
        }

        int cacheCharsThreshold = CalculateOptimalCacheCharsThreshold(numTermVectors, numPostings);

        IndexReader indexReaderWithTermVecCache = (numTermVectors >= 2) ? TermVectorReusingLeafReader.Wrap(searcher.IndexReader) : null;

        // [fieldIdx][docIdInIndex] of highlightDoc result
        object[][] highlightDocsInByField = new object[fields.Length][];

        for (int row = 0; row < highlightDocsInByField.Length; row++)
        {
            highlightDocsInByField[row] = new object[docIds.Length];
        }
        // Highlight in doc batches determined by loadFieldValues (consumes from docIdIter)
        DocIdSetIterator docIdIter = AsDocIdSetIterator(docIds);
        for (int batchDocIdx = 0; batchDocIdx < docIds.Length;)
        {
            // Load the field values of the first batch of document(s) (note: commonly all docs are in
            // this batch)
            IList<string[]> fieldValsByDoc = LoadFieldValues(fields, docIdIter, cacheCharsThreshold);
            //    the size of the above list is the size of the batch (num of docs in the batch)

            // Highlight in per-field order first, then by doc (better I/O pattern)
            for (int fieldIdx = 0; fieldIdx < fields.Length; fieldIdx++)
            {
                object[] resultByDocIn = highlightDocsInByField[fieldIdx]; // parallel to docIdsIn
                FieldHighlighter fieldHighlighter = fieldHighlighters[fieldIdx];
                for (int docIdx = batchDocIdx; docIdx - batchDocIdx < fieldValsByDoc.Count; docIdx++)
                {
                    int docId = docIds[docIdx]; // sorted order
                    string content = fieldValsByDoc[docIdx - batchDocIdx][fieldIdx];
                    if (content == null)
                    {
                        continue;
                    }

                    IndexReader indexReader = (fieldHighlighter.OffsetSource == OffsetSource.TermVectors && indexReaderWithTermVecCache != null) ? indexReaderWithTermVecCache : searcher.IndexReader;
                    LeafReader leafReader;
                    if (indexReader is LeafReader lr)
                    {
                        leafReader = lr;
                    }
                    else
                    {
                        IList<LeafReaderContext> leaves = indexReader.Leaves;
                        LeafReaderContext leafReaderContext = leaves[ReaderUtil.GetSubIndex(docId, leaves)];
                        leafReader = leafReaderContext.Reader;
                        docId -= leafReaderContext.DocBase; // adjust 'doc' to be within this leaf reader
                    }

                    int docInIndex = docInIndexes[docIdx]; // original input order
                    if (Asserts.Enabled && !(resultByDocIn[docInIndex] == null))
                        throw new InvalidOperationException("resultByDocIn[docInIndex]==null");
                    resultByDocIn[docInIndex] = fieldHighlighter.HighlightFieldForDoc(leafReader, docId, content.ToString());
                }
            }

            batchDocIdx += fieldValsByDoc.Count;
        }

        IOUtils.Dispose(indexReaderWithTermVecCache); // FYI won't close underlying reader
        if (Asserts.Enabled && !(docIdIter.DocID == DocIdSetIterator.NoMoreDocs || docIdIter.NextDoc() == DocIdSetIterator.NoMoreDocs))
            throw new InvalidOperationException("docIdIter.DocID==DocIdSetIterator.NoMoreDocs||docIdIter.NextDoc()==DocIdSetIterator.NoMoreDocs");

        // TODO reconsider the return type; since this is an "advanced" method, lets not return a Map?
        // Notice the only
        //    caller simply iterates it to build another structure.

        // field -> object highlights parallel to docIdsIn
        Dictionary<string, object[]> resultMap = new Dictionary<string, object[]>(fields.Length);
        for (int f = 0; f < fields.Length; f++)
        {
            resultMap.Put(fields[f], highlightDocsInByField[f]);
        }

        return resultMap;
    }

    /// <summary>
    /// When cacheCharsThreshold is 0, loadFieldValues() only fetches one document at a time. We
    /// override it to be 0 in two circumstances:
    /// </summary>
    private int CalculateOptimalCacheCharsThreshold(int numTermVectors, int numPostings)
    {
        if (numPostings == 0 && numTermVectors == 0)
        {
            // (1) When all fields are ANALYSIS there's no point in caching a batch of documents
            // because no other info on disk is needed to highlight it.
            return 0;
        }
        else if (numTermVectors >= 2)
        {
            // (2) When two or more fields have term vectors, given the field-then-doc algorithm, the
            // underlying term
            // vectors will be fetched in a terrible access pattern unless we highlight a doc at a time
            // and use a special
            // current-doc TV cache.  So we do that.  Hopefully one day TVs will be improved to make this
            // pointless.
            return 0;
        }
        else
        {
            return CacheFieldValCharsThreshold;
        }
    }

    private void CopyAndSortFieldsWithMaxPassages(string[] fieldsIn, int[] maxPassagesIn, string[] fields, int[] maxPassages)
    {
        Array.Copy(fieldsIn, 0, fields, 0, fieldsIn.Length);
        Array.Copy(maxPassagesIn, 0, maxPassages, 0, maxPassagesIn.Length);
        new AnonymousInPlaceMergeSorter(fields, maxPassages).Sort(0, fields.Length);
    }

    private sealed class AnonymousInPlaceMergeSorter(string[] fields, int[] maxPassages) : InPlaceMergeSorter
    {
        protected override void Swap(int i, int j)
        {
            string tmp = fields[i];
            fields[i] = fields[j];
            fields[j] = tmp;
            int tmp2 = maxPassages[i];
            maxPassages[i] = maxPassages[j];
            maxPassages[j] = tmp2;
        }

        protected override int Compare(int i, int j)
        {
            return string.Compare(fields[i], fields[j], StringComparison.Ordinal);
        }
    }

    private void CopyAndSortDocIdsWithIndex(int[] docIdsIn, int[] docIds, int[] docInIndexes)
    {
        Array.Copy(docIdsIn, 0, docIds, 0, docIdsIn.Length);
        for (int i = 0; i < docInIndexes.Length; i++)
        {
            docInIndexes[i] = i;
        }

        new AnonymousInPlaceMergeSorter1(docIds, docInIndexes).Sort(0, docIds.Length);
    }

    private sealed class AnonymousInPlaceMergeSorter1(int[] docIds, int[] docInIndexes) : InPlaceMergeSorter
    {
        protected override void Swap(int i, int j)
        {
            int tmp = docIds[i];
            docIds[i] = docIds[j];
            docIds[j] = tmp;
            tmp = docInIndexes[i];
            docInIndexes[i] = docInIndexes[j];
            docInIndexes[j] = tmp;
        }

        protected override int Compare(int i, int j)
        {
            return docIds[i].CompareTo(docIds[j]);
        }
    }

    /// <summary>
    /// Highlights text passed as a parameter. This requires the <see cref="IndexSearcher"/> provided to this
    /// highlighter is null. This use-case is more rare. Naturally, the mode of operation will be
    /// <see cref="OffsetSource.Analysis"/>. The result of this method is whatever the <see cref="PassageFormatter"/> returns. For the <see cref="DefaultPassageFormatter"/> and assuming <c>content</c>
    /// has non-zero length, the result will be a non-null string -- so it's safe to call <see cref="object.ToString()"/> on it in that case.
    /// </summary>
    /// <param name="field">field name to highlight (as found in the query).</param>
    /// <param name="query">query to highlight.</param>
    /// <param name="content">text to highlight.</param>
    /// <param name="maxPassages">The maximum number of top-N ranked passages used to form the highlighted
    ///     snippets.</param>
    /// <returns>result of the <see cref="PassageFormatter"/> -- probably a String. Might be null.</returns>
    /// <exception cref="IOException">if an I/O error occurred during processing</exception>
    // TODO make content a List? and return a List? and ensure getEmptyHighlight is never invoked
    // multiple times?
    public virtual object HighlightWithoutSearcher(string field, Query query, string content, int maxPassages)
    {
        if (this.searcher != null)
        {
            throw new InvalidOperationException("highlightWithoutSearcher should only be called on a " + GetType().GetSimpleName() + " without an IndexSearcher.");
        }

        Objects.RequireNonNull(content, "content is required");
        HashSet<Term> queryTerms = ExtractTerms(query);
        return GetFieldHighlighter(field, query, queryTerms, maxPassages).HighlightFieldForDoc(null, -1, content);
    }

    protected virtual FieldHighlighter GetFieldHighlighter(string field, Query query, HashSet<Term> allTerms, int maxPassages)
    {
        HashSet<string> maskedFields = GetMaskedFields(field);
        FieldOffsetStrategy fieldOffsetStrategy;
        if (maskedFields == null || maskedFields.IsEmpty())
        {
            UHComponents components = GetHighlightComponents(field, query, allTerms);
            OffsetSource offsetSource = GetOptimizedOffsetSource(components);
            fieldOffsetStrategy = GetOffsetStrategy(offsetSource, components);
        }
        else
        {
            IList<FieldOffsetStrategy> fieldsOffsetStrategies = new List<FieldOffsetStrategy>(maskedFields.Count + 1);
            foreach (string maskedField in maskedFields)
            {
                UHComponents maskedComponents = GetHighlightComponents(maskedField, query, allTerms);
                OffsetSource maskedOffsetSource = GetOptimizedOffsetSource(maskedComponents);
                fieldsOffsetStrategies.Add(GetOffsetStrategy(maskedOffsetSource, maskedComponents));
            }
            // adding original field as well
            UHComponents components = GetHighlightComponents(field, query, allTerms);
            OffsetSource offsetSource = GetOptimizedOffsetSource(components);
            fieldsOffsetStrategies.Add(GetOffsetStrategy(offsetSource, components));

            fieldOffsetStrategy = new MultiFieldsOffsetStrategy(fieldsOffsetStrategies);
        }

        return NewFieldHighlighter(field, fieldOffsetStrategy, new SplittingBreakIterator(GetBreakIterator(field), UnifiedHighlighter.MultivalSepChar), GetScorer(field), maxPassages, GetMaxNoHighlightPassages(field), GetFormatter(field), GetPassageSortComparator(field));
    }

    protected virtual FieldHighlighter NewFieldHighlighter(string field, FieldOffsetStrategy fieldOffsetStrategy, BreakIterator breakIterator, PassageScorer passageScorer, int maxPassages, int maxNoHighlightPassages, PassageFormatter passageFormatter, IComparer<Passage> passageSortComparator)
    {
        return new FieldHighlighter(field, fieldOffsetStrategy, breakIterator, passageScorer, maxPassages, maxNoHighlightPassages, passageFormatter, passageSortComparator);
    }

    protected virtual UHComponents GetHighlightComponents(string field, Query query, HashSet<Term> allTerms)
    {
        Predicate<string> fieldMatcher = GetFieldMatcher(field);
        HashSet<HighlightFlag> highlightFlags = GetFlags(field);
        PhraseHelper phraseHelper = GetPhraseHelper(field, query, highlightFlags);
        bool queryHasUnrecognizedPart = HasUnrecognizedQuery(fieldMatcher, query);
        BytesRef[] terms = null;
        ILabelledCharArrayMatcher[] automata = null;
        if (!highlightFlags.Contains(HighlightFlag.WeightMatches) || !queryHasUnrecognizedPart)
        {
            terms = FilterExtractedTerms(fieldMatcher, allTerms);
            automata = GetAutomata(field, query, highlightFlags);
        } // otherwise don't need to extract

        return new UHComponents(field, fieldMatcher, query, terms, phraseHelper, automata, queryHasUnrecognizedPart, highlightFlags);
    }

    protected virtual bool HasUnrecognizedQuery(Predicate<string> fieldMatcher, Query query)
    {
        bool[] hasUnknownLeaf = new bool[1];
        query.Visit(new AnonymousQueryVisitor(hasUnknownLeaf, fieldMatcher));
        return hasUnknownLeaf[0];
    }

    private sealed class AnonymousQueryVisitor(bool[] hasUnknownLeaf, Predicate<string> fieldMatcher) : QueryVisitor
    {
        public override bool AcceptField(string field)
        {
            // checking hasUnknownLeaf is a trick to exit early
            return hasUnknownLeaf[0] == false && fieldMatcher(field);
        }

        public override void VisitLeaf(Query query)
        {
            if (MultiTermHighlighting.CanExtractAutomataFromLeafQuery(query) == false)
            {
                if (!(query is MatchAllDocsQuery || query is MatchNoDocsQuery))
                {
                    hasUnknownLeaf[0] = true;
                }
            }
        }
    }

    protected static BytesRef[] FilterExtractedTerms(Predicate<string> fieldMatcher, HashSet<Term> queryTerms)
    {
        // Strip off the redundant field and sort the remaining terms
        SortedSet<BytesRef> filteredTerms = new TreeSet<BytesRef>();
        foreach (Term term in queryTerms)
        {
            if (fieldMatcher(term.Field))
            {
                filteredTerms.Add(term.Bytes);
            }
        }

        return filteredTerms.ToArray();
    }

    protected virtual PhraseHelper GetPhraseHelper(string field, Query query, HashSet<HighlightFlag> highlightFlags)
    {
        bool useWeightMatchesIter = highlightFlags.Contains(HighlightFlag.WeightMatches);
        if (useWeightMatchesIter)
        {
            return PhraseHelper.None; // will be handled by Weight.matches which always considers phrases
        }

        bool highlightPhrasesStrictly = highlightFlags.Contains(HighlightFlag.Phrases);
        bool handleMultiTermQuery = highlightFlags.Contains(HighlightFlag.MultiTermQuery);
        return highlightPhrasesStrictly ? new PhraseHelper(query, field, GetFieldMatcher(field), this.RequiresRewrite, this.PreSpanQueryRewrite, !handleMultiTermQuery) : PhraseHelper.None;
    }

    protected virtual ILabelledCharArrayMatcher[] GetAutomata(string field, Query query, HashSet<HighlightFlag> highlightFlags)
    {
        // do we "eagerly" look in span queries for automata here, or do we not and let PhraseHelper
        // handle those?
        // if don't highlight phrases strictly,
        bool lookInSpan = !highlightFlags.Contains(HighlightFlag.Phrases) /* no PhraseHelper */ || highlightFlags.Contains(HighlightFlag.WeightMatches); // Weight.Matches will find all

        return highlightFlags.Contains(HighlightFlag.MultiTermQuery) ? MultiTermHighlighting.ExtractAutomata(query, GetFieldMatcher(field), lookInSpan) : ZeroLenAutomataArray;
    }

    protected virtual OffsetSource GetOptimizedOffsetSource(UHComponents components)
    {
        OffsetSource offsetSource = GetOffsetSource(components.Field);

        // null automata means unknown, so assume a possibility
        bool mtqOrRewrite = components.Automata == null || components.Automata.Length > 0 || components.PhraseHelper.WillRewrite() || components.HasUnrecognizedQueryPart;

        // null terms means unknown, so assume something to highlight
        if (mtqOrRewrite == false && components.Terms != null && components.Terms.Length == 0)
        {
            return OffsetSource.NoneNeeded; // nothing to highlight
        }

        switch (offsetSource)
        {
            case OffsetSource.Postings:
                if (mtqOrRewrite)
                { // may need to see scan through all terms for the highlighted document
                    // efficiently
                    return OffsetSource.Analysis;
                }

                break;
            case OffsetSource.PostingsWithTermVectors:
                if (mtqOrRewrite == false)
                {
                    return OffsetSource.Postings; // We don't need term vectors
                }

                break;
            case OffsetSource.Analysis:
            case OffsetSource.TermVectors:
            case OffsetSource.NoneNeeded:
            default:
                // stick with the original offset source
                break;
        }

        return offsetSource;
    }

    protected virtual FieldOffsetStrategy GetOffsetStrategy(OffsetSource offsetSource, UHComponents components)
    {
        switch (offsetSource)
        {
            case OffsetSource.Analysis:
                if (!components.PhraseHelper.HasPositionSensitivity() && !components.HighlightFlags.Contains(HighlightFlag.PassageRelevancyOverSpeed) && !components.HighlightFlags.Contains(HighlightFlag.WeightMatches))
                {
                    // skip using a memory index since it's pure term filtering
                    return new TokenStreamOffsetStrategy(components, IndexAnalyzer);
                }
                else
                {
                    return new MemoryIndexOffsetStrategy(components, IndexAnalyzer);
                }

            case OffsetSource.NoneNeeded:
                return NoOpOffsetStrategy.Instance;
            case OffsetSource.TermVectors:
                return new TermVectorOffsetStrategy(components);
            case OffsetSource.Postings:
                return new PostingsOffsetStrategy(components);
            case OffsetSource.PostingsWithTermVectors:
                return new PostingsWithTermVectorsOffsetStrategy(components);
            default:
                throw new ArgumentException("Unrecognized offset source " + offsetSource);
        }
    }

    /// <summary>
    /// When highlighting phrases accurately, we need to know which <see cref="SpanQuery"/>'s need to have
    /// <see cref="Query.Rewrite(IndexSearcher)"/> called on them. It helps performance to avoid it if it's
    /// not needed. This method will be invoked on all SpanQuery instances recursively. If you have
    /// custom SpanQuery queries then override this to check instanceof and provide a definitive
    /// answer. If the query isn't your custom one, simply return null to have the default rules apply,
    /// which govern the ones included in Lucene.
    /// </summary>
    protected virtual bool? RequiresRewrite(SpanQuery spanQuery)
    {
        return null;
    }

    /// <summary>
    /// When highlighting phrases accurately, we may need to handle custom queries that aren't
    /// supported in the <see cref="Lucene.Search.Highlight.WeightedSpanTermExtractor"/> as called
    /// by the <c>PhraseHelper</c>. Should custom query types be needed, this method should be
    /// overridden to return a collection of queries if appropriate, or null if nothing to do. If the
    /// query is not custom, simply returning null will allow the default rules to apply.
    /// </summary>
    /// <param name="query">Query to be highlighted</param>
    /// <returns>A Collection of Query object(s) if needs to be rewritten, otherwise null.</returns>
    protected virtual ICollection<Query> PreSpanQueryRewrite(Query query)
    {
        return null;
    }

    private DocIdSetIterator AsDocIdSetIterator(int[] sortedDocIds)
    {
        return new AnonymousDocIdSetIterator(sortedDocIds);
    }

    private sealed class AnonymousDocIdSetIterator(int[] sortedDocIds) : DocIdSetIterator
    {
        internal int idx = -1;

        public override int DocID
        {
            get
            {
                if (idx < 0 || idx >= sortedDocIds.Length)
                {
                    return NoMoreDocs;
                }

                return sortedDocIds[idx];
            }
        }

        public override int NextDoc()
        {
            idx++;
            return DocID;
        }

        public override int Advance(int target)
        {
            return base.SlowAdvance(target); // won't be called, so whatever
        }

        public override long Cost
        {
            get
            {
                return Math.Max(0, sortedDocIds.Length - (idx + 1)); // remaining docs
            }
        }
    }

    /// <summary>
    /// Loads the String values for each docId by field to be highlighted. By default this loads from
    /// stored fields by the same name as given, but a subclass can change the source. The returned
    /// Strings must be identical to what was indexed (at least for postings or term-vectors offset
    /// sources). This method must load fields for at least one document from the given <see cref="DocIdSetIterator"/> but need not return all of them; by default the character lengths are summed
    /// and this method will return early when <c>cacheCharsThreshold</c> is exceeded. Specifically if
    /// that number is 0, then only one document is fetched no matter what. Values in the array of
    /// <see cref="string"/> will be null if no value was found.
    /// </summary>
    protected virtual IList<string[]> LoadFieldValues(string[] fields, DocIdSetIterator docIter, int cacheCharsThreshold)
    {
        IList<string[]> docListOfFields = new List<string[]>(cacheCharsThreshold == 0 ? 1 : (int)Math.Min(64, docIter.Cost));

        LimitedStoredFieldVisitor visitor = NewLimitedStoredFieldsVisitor(fields);
        StoredFields storedFields = searcher.GetStoredFields();
        int sumChars = 0;
        do
        {
            int docId = docIter.NextDoc();
            if (docId == DocIdSetIterator.NoMoreDocs)
            {
                break;
            }

            visitor.Init();
            storedFields.VisitDocument(docId, visitor);
            string[] valuesByField = visitor.GetValuesByField();
            docListOfFields.Add(valuesByField);
            foreach (string val in valuesByField)
            {
                sumChars += (val == null ? 0 : val.Length);
            }
        }
        while (sumChars <= cacheCharsThreshold && cacheCharsThreshold != 0);
        return docListOfFields;
    }

    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected virtual LimitedStoredFieldVisitor NewLimitedStoredFieldsVisitor(string[] fields)
    {
        return new LimitedStoredFieldVisitor(fields, MultivalSepChar, MaxLength);
    }

    /// <summary>
    /// Fetches stored fields for highlighting. Uses a multi-val separator char and honors a max length
    /// to retrieve.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    protected internal class LimitedStoredFieldVisitor : StoredFieldVisitor
    {
        protected readonly string[] fields;
        protected readonly char valueSeparator;
        protected readonly int maxLength;
        protected object[] values; // starts off as string; may become StringBuilder.
        protected int currentField;

        public LimitedStoredFieldVisitor(string[] fields, char valueSeparator, int maxLength)
        {
            this.fields = fields;
            this.valueSeparator = valueSeparator;
            this.maxLength = maxLength;
        }

        internal virtual void Init()
        {
            values = new object[fields.Length];
            currentField = -1;
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            if (Asserts.Enabled && !(currentField >= 0))
                throw new InvalidOperationException("currentField>=0");
            Objects.RequireNonNull(value, "String value should not be null");
            object curValue = values[currentField];
            if (curValue == null)
            {
                // question: if truncate due to maxLength, should we try and avoid keeping the other chars
                // in-memory on
                //  the backing char[]?
                values[currentField] = value.SubstringFromTo(0, Math.Min(maxLength, value.Length)); // note: may return 'this'
                return;
            }

            int curLength = curValue is StringBuilder existingSb ? existingSb.Length : ((string)curValue).Length;
            int lengthBudget = maxLength - curLength;
            if (lengthBudget <= 0)
            {
                return;
            }

            StringBuilder curValueBuilder;
            if (curValue is StringBuilder sb)
            {
                curValueBuilder = sb;
            }
            else
            {
                // upgrade String to StringBuilder. Choose a good initial size.
                curValueBuilder = new StringBuilder(curLength + Math.Min(lengthBudget, value.Length + 256));
                curValueBuilder.Append((string)curValue);
            }

            curValueBuilder.Append(valueSeparator);
            curValueBuilder.AppendFromTo(value, 0, Math.Min(lengthBudget - 1, value.Length));
            values[currentField] = curValueBuilder;
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            currentField = Array.BinarySearch(fields, fieldInfo.Name, StringComparer.Ordinal);
            if (currentField < 0)
            {
                return Status.No;
            }

            object curVal = values[currentField];
            int curLen = curVal is StringBuilder sb ? sb.Length : curVal is string s ? s.Length : 0;
            if (curVal != null && curLen >= maxLength)
            {
                return fields.Length == 1 ? Status.Stop : Status.No;
            }

            return Status.Yes;
        }

        internal virtual string[] GetValuesByField()
        {
            string[] result = new string[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                result[i] = values[i]?.ToString();
            }

            return result;
        }
    }

    /// <summary>
    /// Wraps an IndexReader that remembers/caches the last call to <see cref="TermVectors.Get(int)"/> so
    /// that if the next call has the same ID, then it is reused. If TV's were column-stride (like
    /// doc-values), there would be no need for this.
    /// </summary>
    private class TermVectorReusingLeafReader : FilterLeafReader
    {
        internal static IndexReader Wrap(IndexReader reader)
        {
            LeafReader[] leafReaders = reader.Leaves.Select(x => (LeafReader)new TermVectorReusingLeafReader(x.Reader)).ToArray();
            return new AnonymousBaseCompositeReader(leafReaders);
        }

        private sealed class AnonymousBaseCompositeReader(LeafReader[] leafReaders) : BaseCompositeReader<IndexReader>(leafReaders, null)
        {
            protected override void DoClose()
            { // don't close the underlying reader
            }

            public override ICacheHelper ReaderCacheHelper => null;
        }

        private int lastDocId = -1;
        private Fields tvFields;

        internal TermVectorReusingLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override TermVectors GetTermVectors()
        {
            TermVectors orig = @in.GetTermVectors();
            return new AnonymousTermVectors(this, orig);
        }

        private sealed class AnonymousTermVectors(TermVectorReusingLeafReader pclass, TermVectors orig) : TermVectors
        {
            public override Fields Get(int docID)
            {
                if (docID != pclass.lastDocId)
                {
                    pclass.lastDocId = docID;
                    pclass.tvFields = orig.Get(docID);
                }

                return pclass.tvFields;
            }
        }

        public override ICacheHelper CoreCacheHelper => null;

        public override ICacheHelper ReaderCacheHelper => null;
    }

    /// <summary>
    /// Flags for controlling highlighting behavior.
    /// </summary>
    public enum HighlightFlag
    {
        /// <seealso cref="Builder.WithHighlightPhrasesStrictly(bool)"/>
        Phrases, /**
     * @see Builder#withHandleMultiTermQuery(boolean)
     */ MultiTermQuery, /**
     * @see Builder#withPassageRelevancyOverSpeed(boolean)
     */ PassageRelevancyOverSpeed, /**
     * @see Builder#withWeightMatches(boolean)
     */ WeightMatches /* TODO: useQueryBoosts */
    }
}
