using Lucene.Analysis;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.MatchHighlight;

/// <summary>
/// Utility class to compute a list of "match regions" for a given query, searcher and document(s)
/// using <see cref="IMatches"/> API.
/// </summary>
public class MatchRegionRetriever
{
    private readonly IList<LeafReaderContext> leaves;
    private readonly Weight weight;
    private readonly Dictionary<string, IOffsetsRetrievalStrategy> offsetStrategies;
    private readonly TreeSet<string> queryAffectedHighlightedFields;
    private readonly Predicate<string> shouldLoadStoredField;
    private readonly IndexSearcher searcher;

    /// <summary>
    /// A callback invoked for each document selected by the query. The callback receives a list of hit
    /// ranges, document field value accessor, the leaf reader and document ID of the document.
    /// </summary>
    public delegate void MatchOffsetsConsumer(int docId, LeafReader leafReader, int leafDocId, IFieldValueProvider fieldValueProvider, IDictionary<string, IList<OffsetRange>> hits);

    /// <summary>
    /// Access to field values of the highlighted document. See the <see cref="MatchRegionRetriever(IndexSearcher, Query, IOffsetsRetrievalStrategySupplier, Predicate{string}, Predicate{string})"/> constructor's documentation for
    /// guidelines on which fields are available through this interface.
    /// </summary>
    public interface IFieldValueProvider : IEnumerable<string>
    {
        /// <returns>Return a list of values for the provided field name or <c>null</c> if the field is
        ///     not loaded or does not exist for the field.</returns>
        IList<string> GetValues(string field);
    }

    /// <summary>
    /// This constructor uses the default offset strategy supplier from <see cref="ComputeOffsetRetrievalStrategies(IndexReader, Analyzer)"/>.
    /// </summary>
    /// <param name="searcher">The <see cref="IndexSearcher"/> used to execute the query. The index searcher's
    ///     <see cref="IndexSearcher.TaskExecutor">task executor</see> is also used for computing
    ///     highlights concurrently.</param>
    /// <param name="query">The query for which highlights should be returned.</param>
    /// <param name="analyzer">An analyzer that may be used to reprocess (retokenize) document fields in the
    ///     absence of position offsets in the index. Note that the analyzer must return tokens
    ///     (positions and offsets) identical to the ones stored in the index.</param>
    /// <param name="fieldsToLoadUnconditionally">A custom predicate that should return <c>true</c> for any
    ///     field that should be preloaded and made available through <see cref="IFieldValueProvider"/>,
    ///     regardless of whether the query affected the field or not. This predicate can be used to
    ///     load additional fields during field highlighting, making them available to <see cref="MatchOffsetsConsumer"/>s.</param>
    /// <param name="fieldsToLoadIfWithHits">A custom predicate that should return <c>true</c> for fields
    ///     that should be highlighted. Typically, this would always return <c>true</c> indicating any
    ///     field affected by the query should be highlighted. However, sometimes highlights may not be
    ///     needed: for example, if they affect fields that are only used for filtering purposes.
    ///     Returning <c>false</c> for such fields saves the costs of loading those fields into memory
    ///     and scanning through field matches.</param>
    public MatchRegionRetriever(IndexSearcher searcher, Query query, Analyzer analyzer, Predicate<string> fieldsToLoadUnconditionally, Predicate<string> fieldsToLoadIfWithHits) : this(searcher, query, ComputeOffsetRetrievalStrategies(searcher.IndexReader, analyzer), fieldsToLoadUnconditionally, fieldsToLoadIfWithHits)
    {
    }

    /// <param name="searcher">The <see cref="IndexSearcher"/> used to execute the query. The index searcher's
    ///     <see cref="IndexSearcher.TaskExecutor">task executor</see> is also used for computing
    ///     highlights concurrently.</param>
    /// <param name="query">The query for which matches should be retrieved. The query should be rewritten
    ///     against the provided searcher.</param>
    /// <param name="fieldOffsetStrategySupplier">A custom supplier of per-field <see cref="IOffsetsRetrievalStrategy"/> instances.</param>
    /// <param name="fieldsToLoadUnconditionally">A custom predicate that should return <c>true</c> for any
    ///     field that should be preloaded and made available through <see cref="IFieldValueProvider"/>,
    ///     regardless of whether the query affected the field or not. This predicate can be used to
    ///     load additional fields during field highlighting, making them available to <see cref="MatchOffsetsConsumer"/>s.</param>
    /// <param name="fieldsToLoadIfWithHits">A custom predicate that should return <c>true</c> for fields
    ///     that should be highlighted. Typically, this would always return <c>true</c> indicating any
    ///     field affected by the query should be highlighted. However, sometimes highlights may not be
    ///     needed: for example, if they affect fields that are only used for filtering purposes.
    ///     Returning <c>false</c> for such fields saves the costs of loading those fields into memory
    ///     and scanning through field matches.</param>
    public MatchRegionRetriever(IndexSearcher searcher, Query query, IOffsetsRetrievalStrategySupplier fieldOffsetStrategySupplier, Predicate<string> fieldsToLoadUnconditionally, Predicate<string> fieldsToLoadIfWithHits)
    {
        this.searcher = searcher;
        leaves = searcher.IndexReader.Leaves;
        if (Asserts.Enabled && !CheckOrderConsistency(leaves))
            throw new InvalidOperationException("CheckOrderConsistency(leaves)");

        // We need full scoring mode so that we can receive matches from all sub-clauses
        // (no optimizations in Boolean queries take place).
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 0);

        // Compute a subset of fields affected by this query and for which highlights should be
        // returned, so that we don't load or scan fields that are irrelevant.
        queryAffectedHighlightedFields = new TreeSet<string>();
        query.Visit(new AnonymousQueryVisitor(this, fieldsToLoadIfWithHits));

        // Compute value offset retrieval strategy for all affected fields.
        offsetStrategies = new Dictionary<string, IOffsetsRetrievalStrategy>();
        foreach (string field in queryAffectedHighlightedFields)
        {
            offsetStrategies.Put(field, fieldOffsetStrategySupplier(field));
        }

        shouldLoadStoredField = field =>
        {
            return fieldsToLoadUnconditionally(field) || queryAffectedHighlightedFields.Contains(field);
        };
    }

    private sealed class AnonymousQueryVisitor(MatchRegionRetriever pclass, Predicate<string> fieldsToLoadIfWithHits) : QueryVisitor
    {
        public override bool AcceptField(string field)
        {
            if (fieldsToLoadIfWithHits(field))
            {
                pclass.queryAffectedHighlightedFields.Add(field);
            }

            return false;
        }
    }

    /// <summary>
    /// Processes <see cref="TopDocs"/> with reasonable defaults. See variants of this method for low-level
    /// tuning parameters.
    /// </summary>
    /// <param name="topDocs">Search results.</param>
    /// <param name="consumer">A streaming consumer for document-hits pairs.</param>
    /// <seealso cref="HighlightDocuments(PrimitiveIterator.OfInt, MatchOffsetsConsumer, Func{string, int}, int, int)"/>
    public virtual void HighlightDocuments(TopDocs topDocs, MatchOffsetsConsumer consumer)
    {
        int[] sortedDocIds = topDocs.ScoreDocs.Select(scoreDoc => scoreDoc.Doc).Order().ToArray();
        HighlightDocuments(new ArrayIntIterator(sortedDocIds), consumer, _ => int.MaxValue);
    }

    private sealed class ArrayIntIterator(int[] values) : PrimitiveIterator.OfInt
    {
        private int index;

        public override bool HasNext() => index < values.Length;

        public override int NextInt() => values[index++];
    }

    /// <summary>
    /// Low-level, high-efficiency method for highlighting large numbers of documents at once.
    /// </summary>
    /// <param name="docIds">A stream of <i>sorted</i> document identifiers for which hit ranges should be
    ///     returned.</param>
    /// <param name="consumer">A streaming consumer for document-hits pairs.</param>
    /// <param name="maxHitsPerField">A predicate that should, for the provided field, return the maximum
    ///     number of hit regions to consider when scoring passages. The predicate should return <see cref="int.MaxValue"/> for all hits to be considered, although typically 3-10 hits are
    ///     sufficient and lead to performance savings in long fields with large numbers of hit ranges.</param>
    /// <seealso cref="HighlightDocuments(PrimitiveIterator.OfInt, MatchOffsetsConsumer, Func{string, int}, int, int)"/>
    public virtual void HighlightDocuments(PrimitiveIterator.OfInt docIds, MatchOffsetsConsumer consumer, Func<string, int> maxHitsPerField)
    {
        // Typically enough to saturate a single processing thread and be large enough to
        // compensate for overhead of concurrency.
        const int DefaultMaxBlockSize = 50;
        HighlightDocuments(docIds, consumer, maxHitsPerField, DefaultMaxBlockSize, Math.Max(1, Environment.ProcessorCount - 1));
    }

    /// <summary>
    /// <para>
    /// Low-level, high-efficiency method for highlighting large numbers of documents at once.
    /// </para>
    /// <para>
    /// Document IDs are grouped into sequential "blocks". For each block, highlights are computed
    /// (this can use parallel threads, if <see cref="IndexSearcher.TaskExecutor"/>) can execute tasks
    /// in parallel. Finally, processed highlights are passed to the <c>consumer</c>.
    /// </para>
    /// </summary>
    /// <param name="docIds">A stream of <i>sorted</i> document identifiers for which hit ranges should be
    ///     returned.</param>
    /// <param name="consumer">A streaming consumer for document-query hits pairs. This consumer will be
    ///     called sequentially, with document ordering corresponding to that of the query results.</param>
    /// <param name="maxHitsPerField">A predicate that should, for the provided field, return the maximum
    ///     number of hit regions to consider when scoring passages. The predicate should return <see cref="int.MaxValue"/> for all hits to be considered, although typically 3-10 hits are
    ///     sufficient and lead to performance savings in long fields with large numbers of hit ranges.</param>
    /// <param name="maxBlockSize">The maximum size of a single contiguous "block" of documents. Each block
    ///     can be processed in parallel, using the index searcher's task executor.</param>
    /// <param name="maxBlocksProcessedInParallel">Maximum number of queued document "blocks"; when reached,
    ///     the queue is processed (possibly concurrently) and then passed to the <c>consumer</c>. Set
    ///     this value to <c>1</c> to process blocks sequentially.</param>
    public virtual void HighlightDocuments(PrimitiveIterator.OfInt docIds, MatchOffsetsConsumer consumer, Func<string, int> maxHitsPerField, int maxBlockSize, int maxBlocksProcessedInParallel)
    {
        if (leaves.IsEmpty())
        {
            return;
        }

        List<Func<DocHighlightData[]>> blockQueue = new List<Func<DocHighlightData[]>>();

        TaskExecutor taskExecutor = searcher.TaskExecutor;
        IOConsumer<List<Func<DocHighlightData[]>>> drainQueue;
        if (maxBlocksProcessedInParallel == 1)
        {
            // Sequential, own-thread processing.
            drainQueue = queue =>
            {
                foreach (var callable in queue)
                {
                    try
                    {
                        ProcessBlock(callable(), consumer);
                    }
                    catch (Exception e) when (!e.IsBad())
                    {
                        throw new IOException(e.Message, e);
                    }
                }

                queue.Clear();
            };
        }
        else
        {
            // Potentially concurrent processing via IndexSearcher's TaskExecutor.
            drainQueue = queue =>
            {
                foreach (var highlightData in taskExecutor.InvokeAll(queue))
                {
                    ProcessBlock(highlightData, consumer);
                }

                queue.Clear();
            };
        }

        // Collect blocks.
        int previousDocId = -1;
        int[] block = new int[maxBlockSize];
        int blockPos = 0;
        while (docIds.HasNext())
        {
            int docId = docIds.NextInt();
            if (docId < previousDocId)
            {
                throw new Exception("Input document IDs must be sorted (increasing).");
            }

            previousDocId = docId;

            block[blockPos++] = docId;
            if (blockPos >= maxBlockSize || !docIds.HasNext())
            {
                int[] idBlock = ArrayUtil.CopyOfSubArray(block, 0, blockPos);
                blockQueue.Add(() => PrepareBlock(idBlock, maxHitsPerField));
                blockPos = 0;

                if (blockQueue.Count >= maxBlocksProcessedInParallel)
                {
                    drainQueue(blockQueue);
                }
            }
        }

        // Finalize any remaining blocks.
        if (!blockQueue.IsEmpty())
        {
            drainQueue(blockQueue);
        }
    }

    private record DocHighlightData(int DocId, LeafReader LeafReader, int LeafDocId, IFieldValueProvider FieldValueProvider, IDictionary<string, IList<OffsetRange>> Hits)
    {
    }

    private DocHighlightData[] PrepareBlock(int[] idBlock, Func<string, int> maxHitsPerField)
    {
        DocHighlightData[] docData = new DocHighlightData[idBlock.Length];

        IEnumerator<LeafReaderContext> ctx = leaves.GetEnumerator();
        LeafReaderContext currentContext = ctx.Next();
        LeafReader reader = currentContext.Reader;

        for (int i = 0; i < idBlock.Length; i++)
        {
            int docId = idBlock[i];

            while (docId >= currentContext.DocBase + reader.MaxDoc)
            {
                currentContext = ctx.Next();
                reader = currentContext.Reader;
            }

            int contextRelativeDocId = docId - currentContext.DocBase;

            var fieldVisitor = new StoredFieldsVisitor(shouldLoadStoredField);
            StoredFields storedFields = reader.GetStoredFields();
            storedFields.VisitDocument(contextRelativeDocId, fieldVisitor);

            IDictionary<string, IList<OffsetRange>> highlights = new TreeMap<string, IList<OffsetRange>>();
            HighlightDocument(currentContext, contextRelativeDocId, fieldVisitor, maxHitsPerField, highlights);

            docData[i] = new DocHighlightData(docId, reader, contextRelativeDocId, fieldVisitor, highlights);
        }

        return docData;
    }

    private void ProcessBlock(DocHighlightData[] docHighlightData, MatchOffsetsConsumer consumer)
    {
        foreach (var data in docHighlightData)
        {
            consumer(data.DocId, data.LeafReader, data.LeafDocId, data.FieldValueProvider, data.Hits);
        }
    }

    /// <summary>
    /// Low-level method for retrieving hit ranges for a single document. This method can be used with
    /// custom document <see cref="IFieldValueProvider"/>.
    /// </summary>
    public virtual void HighlightDocument(LeafReaderContext leafReaderContext, int contextDocId, IFieldValueProvider doc, Func<string, int> maxHitsPerField, IDictionary<string, IList<OffsetRange>> outputHighlights)
    {
        if (queryAffectedHighlightedFields.IsEmpty)
        {
            return;
        }

        IMatches matches = weight.GetMatches(leafReaderContext, contextDocId);
        if (matches == null)
        {
            return;
        }

        foreach (string field in queryAffectedHighlightedFields)
        {
            IMatchesIterator matchesIterator = matches.GetMatches(field);
            if (matchesIterator == null || matchesIterator == MatchesUtils.MatchWithNoTerms)
            {
                // No matches on this field, even though the field was part of the query. This may be
                // possible
                // with complex queries that source non-text fields (have no "hit regions" in any textual
                // representation). Skip.
            }
            else
            {
                IOffsetsRetrievalStrategy offsetStrategy = offsetStrategies.GetValueOrDefault(field);
                if (offsetStrategy == null)
                {
                    throw new IOException("Non-empty matches but no offset retrieval strategy for field: " + field);
                }

                var @delegate = offsetStrategy;

                // Limit the number of hits so that we're not extracting dozens just to trim them to a few
                // in the end.
                int maxHits = maxHitsPerField(field);
                if (maxHits != int.MaxValue)
                {
                    offsetStrategy = new DelegateOffsetsRetrievalStrategy((matchesIterator1, doc1) => @delegate.Get(new MatchesIteratorWithLimit(matchesIterator1, maxHits), doc1));
                }

                IList<OffsetRange> ranges = offsetStrategy.Get(matchesIterator, doc);
                if (!ranges.IsEmpty())
                {
                    outputHighlights.Put(field, ranges);
                }
            }
        }
    }

    private class MatchesIteratorWithLimit : FilterMatchesIterator
    {
        private int limit;

        public MatchesIteratorWithLimit(IMatchesIterator matchesIterator, int limit) : base(matchesIterator)
        {
            if (limit < 0)
            {
                throw new ArgumentException();
            }

            this.limit = limit;
        }

        public override bool Next()
        {
            if (limit == 0)
            {
                return false;
            }

            limit--;
            return base.Next();
        }
    }

    private bool CheckOrderConsistency(IList<LeafReaderContext> leaves)
    {
        for (int i = 1; i < leaves.Count; i++)
        {
            LeafReaderContext prev = leaves[i - 1];
            LeafReaderContext next = leaves[i];
            if (Asserts.Enabled && !(prev.DocBase <= next.DocBase))
                throw new InvalidOperationException("prev.DocBase<=next.DocBase");
            if (Asserts.Enabled && !(prev.DocBase + prev.Reader.MaxDoc == next.DocBase))
                throw new InvalidOperationException("prev.DocBase+prev.Reader.MaxDoc==next.DocBase");
        }

        return true;
    }

    /// <summary>
    /// Compute default strategies for retrieving offsets from <see cref="IMatchesIterator"/> instances for a
    /// set of given fields.
    /// </summary>
    public static IOffsetsRetrievalStrategySupplier ComputeOffsetRetrievalStrategies(IndexReader reader, Analyzer analyzer)
    {
        FieldInfos fieldInfos = FieldInfos.GetMergedFieldInfos(reader);
        return field =>
        {
            FieldInfo fieldInfo = fieldInfos.GetFieldInfo(field);
            if (fieldInfo == null)
            {
                return new DelegateOffsetsRetrievalStrategy((_, _) =>
                {
                    throw new IOException("FieldInfo is null for field: " + field);
                });
            }

            switch (fieldInfo.IndexOptions)
            {
                case IndexOptions.DocsAndFreqsAndPositionsAndOffsets:
                    return new OffsetsFromMatchIterator(field, new OffsetsFromPositions(field, analyzer));

                case IndexOptions.DocsAndFreqsAndPositions:
                    return new OffsetsFromPositions(field, analyzer);

                case IndexOptions.DocsAndCustomFreqs:
                case IndexOptions.DocsAndFreqs:
                case IndexOptions.Docs:
                    // By default retrieve offsets from individual tokens
                    // retrieved by the analyzer (possibly narrowed down to
                    // only those terms that the query hinted at when passed
                    // a QueryVisitor.
                    //
                    // Alternative strategies are also possible and may make sense
                    // depending on the use case (OffsetsFromValues, for example).
                    return new OffsetsFromTokens(field, analyzer);

                case IndexOptions.None:
                default:
                    return new DelegateOffsetsRetrievalStrategy((_, _) =>
                    {
                        throw new IOException("Field is indexed without positions and/or offsets: " + field + ", " + fieldInfo.IndexOptions);
                    });
            }
        };
    }

    private sealed class DelegateOffsetsRetrievalStrategy(Func<IMatchesIterator, IFieldValueProvider, IList<OffsetRange>> fn) : IOffsetsRetrievalStrategy
    {
        public IList<OffsetRange> Get(IMatchesIterator matchesIterator, IFieldValueProvider doc) => fn(matchesIterator, doc);
    }

    private class StoredFieldsVisitor : StoredFieldVisitor, IFieldValueProvider
    {
        private readonly Predicate<string> needsField;
        private readonly LinkedHashMap<string, IList<string>> fieldValues = new LinkedHashMap<string, IList<string>>();

        public StoredFieldsVisitor(Predicate<string> shouldLoadStoredField)
        {
            this.needsField = shouldLoadStoredField;
        }

        public override Status NeedsField(FieldInfo fieldInfo)
        {
            return needsField(fieldInfo.Name) ? Status.Yes : Status.No;
        }

        public IList<string> GetValues(string field)
        {
            return fieldValues.TryGetValue(field, out IList<string> values) ? values : ListUtils.Of<string>();
        }

        public override void StringField(FieldInfo fieldInfo, string value)
        {
            AddField(fieldInfo, value);
        }

        public override void IntField(FieldInfo fieldInfo, int value)
        {
            AddField(fieldInfo, JavaText.Format(value));
        }

        public override void LongField(FieldInfo fieldInfo, long value)
        {
            AddField(fieldInfo, JavaText.Format(value));
        }

        public override void FloatField(FieldInfo fieldInfo, float value)
        {
            AddField(fieldInfo, JavaText.Format(value));
        }

        public override void DoubleField(FieldInfo fieldInfo, double value)
        {
            AddField(fieldInfo, JavaText.Format(value));
        }

        private void AddField(FieldInfo field, string value)
        {
            if (!fieldValues.TryGetValue(field.Name, out IList<string> list))
            {
                list = new List<string>();
                fieldValues[field.Name] = list;
            }
            list.Add(value);
        }

        public IEnumerator<string> GetEnumerator()
        {
            return fieldValues.Keys.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
