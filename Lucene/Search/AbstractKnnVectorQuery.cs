using Lucene.Codecs.Lucene90;
using Lucene.Index;
using Lucene.Search.Knn;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Uses <see cref="Lucene.Codecs.KnnVectorsReader.Search(string, byte[], KnnCollector, AcceptDocs)"/> to perform nearest neighbour search.
/// </para>
/// <para>
/// This query also allows for performing a kNN search subject to a filter. In this case, it first
/// executes the filter for each leaf, then chooses a strategy dynamically:
/// </para>
/// <list type="bullet">
/// <item><description>If the filter cost is less than k, just execute an exact search</description></item>
/// <item><description>Otherwise run a kNN search subject to the filter</description></item>
/// <item><description>If the kNN search visits too many vectors without completing, stop and run an exact search</description></item>
/// </list>
/// </summary>
public abstract class AbstractKnnVectorQuery : Query
{
    private static readonly TopDocs NO_RESULTS = TopDocsCollector<ScoreDoc>.EMPTY_TOPDOCS;
    // Constant controlling the degree of additional result exploration done during
    // pro-rata search of segments.
    private static readonly int LAMBDA = 16;
    protected internal readonly string field;
    protected internal readonly int k;
    protected internal readonly Query filter;
    protected internal readonly KnnSearchStrategy searchStrategy;
    internal AbstractKnnVectorQuery(string field, int k, Query filter, KnnSearchStrategy searchStrategy)
    {
        this.field = Objects.RequireNonNull(field, "field");
        this.k = k;
        if (k < 1)
        {
            throw new ArgumentException("k must be at least 1, got: " + k);
        }

        this.filter = filter;
        this.searchStrategy = searchStrategy;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        IndexReader reader = indexSearcher.GetIndexReader();
        Weight filterWeight;
        if (filter != null)
        {
            // rewrite inner filter query first to determine if its a match all
            // or match no docs query, so we can skip the knn search
            Query rewrittenFilter = filter.Rewrite(indexSearcher);
            if (rewrittenFilter.GetType() == typeof(MatchNoDocsQuery))
            {
                // If the filter is a match no docs query, we can also skip it
                return rewrittenFilter;
            }

            if (rewrittenFilter.GetType() != typeof(MatchAllDocsQuery))
            {
                BooleanQuery booleanQuery = new BooleanQuery.Builder().Add(filter, BooleanClause.Occur.FILTER).Add(new FieldExistsQuery(field), BooleanClause.Occur.FILTER).Build();
                Query rewritten = indexSearcher.Rewrite(booleanQuery);
                if (rewritten.GetType() == typeof(MatchNoDocsQuery))
                {
                    return rewritten;
                }

                filterWeight = rewritten.CreateWeight(indexSearcher, ScoreMode.COMPLETE_NO_SCORES, 1F);
            }
            else
            {
                // If the filter is a match all docs query, we can skip it
                filterWeight = null;
            }
        }
        else
        {
            filterWeight = null;
        }

        KnnCollectorManager knnCollectorManager = GetKnnCollectorManager(k, indexSearcher);
        OptimisticKnnCollectorManager optimisticCollectorManager = new OptimisticKnnCollectorManager(k, knnCollectorManager);
        TimeLimitingKnnCollectorManager timeLimitingKnnCollectorManager = new TimeLimitingKnnCollectorManager(optimisticCollectorManager, indexSearcher.GetTimeout());
        TaskExecutor taskExecutor = indexSearcher.GetTaskExecutor();
        IList<LeafReaderContext> leafReaderContexts = new List<LeafReaderContext>(reader.Leaves());
        IList<Callable<TopDocs>> tasks = new List<Callable<TopDocs>>(leafReaderContexts.Count);
        foreach (LeafReaderContext context in leafReaderContexts)
        {
            tasks.Add(() => SearchLeaf(context, filterWeight, timeLimitingKnnCollectorManager));
        }

        Dictionary<int, TopDocs> perLeafResults = new Dictionary<int, TopDocs>();
        TopDocs topK = RunSearchTasks(tasks, taskExecutor, perLeafResults, leafReaderContexts);
        int reentryCount = 0;
        if (topK.scoreDocs.Length > 0 && perLeafResults.Count > 1 && knnCollectorManager.IsOptimistic() && topK.totalHits.relation == TotalHits.Relation.EQUAL_TO)
        {
            float minTopKScore = topK.scoreDocs[topK.scoreDocs.Length - 1].score;
            TimeLimitingKnnCollectorManager knnCollectorManagerPhase2 = new TimeLimitingKnnCollectorManager(new ReentrantKnnCollectorManager(GetKnnCollectorManager(k, indexSearcher), perLeafResults, this), indexSearcher.GetTimeout());
            IEnumerator<LeafReaderContext> ctxIter = leafReaderContexts.GetEnumerator();
            List<LeafReaderContext> toRemove = new List<LeafReaderContext>();
            while (ctxIter.MoveNext())
            {
                LeafReaderContext ctx = ctxIter.Current;
                TopDocs perLeaf = perLeafResults[ctx.ord];
                if (perLeaf.scoreDocs.Length > 0 && perLeaf.scoreDocs[perLeaf.scoreDocs.Length - 1].score >= minTopKScore)
                {
                    // All this leaf's hits are at or above the global topK min score; explore it further
                    ++reentryCount;
                    tasks.Add(() => SearchLeaf(ctx, filterWeight, knnCollectorManagerPhase2));
                }
                else
                {
                    // This leaf is tapped out; discard the context from the active list so we maintain
                    // correspondence between tasks and leaves
                    toRemove.Add(ctxIter.Current);
                }
            }

            foreach (LeafReaderContext item in toRemove)
            {
                leafReaderContexts.Remove(item);
            }

            if (Asserts.Enabled && !(leafReaderContexts.Count == tasks.Count))
                throw new InvalidOperationException("leafReaderContexts.Count==tasks.Count");
            if (Asserts.Enabled && !(perLeafResults.Count == reader.Leaves().Count))
                throw new InvalidOperationException("perLeafResults.Count==reader.Leaves().Count");
            if (tasks.Count > 0)
            {
                topK = RunSearchTasks(tasks, taskExecutor, perLeafResults, leafReaderContexts);
            }
        }

        if (topK.scoreDocs.Length == 0)
        {
            return new MatchNoDocsQuery("No documents matched the nearest-neighbor search");
        }

        return DocAndScoreQuery.CreateDocAndScoreQuery(reader, topK, reentryCount, NoMatchExplainer(topK, filterWeight));
    }

    /// <summary>
    /// Builds the explainer for documents this query did not collect, capturing minTopKScore.
    /// </summary>
    private DocAndScoreQuery.NoMatchExplainer NoMatchExplainer(TopDocs topK, Weight filterWeight)
    {
        // topK is score-descending, so the lowest collected score is the last entry.
        float minTopKScore = topK.scoreDocs[topK.scoreDocs.Length - 1].score;
        return (context, doc, topN) => ExplainNotCollected(context, doc, topN, filterWeight, minTopKScore);
    }

    /// <summary>
    /// Explains why a doc was not collected, by recomputing its score. null when no vectors.
    /// </summary>
    private Explanation ExplainNotCollected(LeafReaderContext context, int doc, int topN, Weight filterWeight, float minTopKScore)
    {
        string prefix = "Not in top " + topN + " doc(s): ";
        FieldInfo fi = context.Reader().GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0)
        {
            return null;
        }

        VectorScorer vectorScorer = CreateVectorScorer(context, fi);
        if (vectorScorer == null)
        {
            return null;
        }

        if (vectorScorer.GetEnumerator().Advance(doc) != doc)
        {
            return Explanation.NoMatch(prefix + "no vector value in field \"" + field + "\"");
        }

        if (filterWeight != null && DocPassesFilter(filterWeight, context, doc) == false)
        {
            return Explanation.NoMatch(prefix + "excluded by filter");
        }

        float score = vectorScorer.Score();
        if (score < minTopKScore)
        {
            return Explanation.NoMatch(prefix + "score " + JavaText.Format(score) + " < minimum top-K score " + JavaText.Format(minTopKScore));
        }

        // Score meets the cutoff but the doc was not collected (tie-break, recall miss, or rescoring).
        return Explanation.NoMatch(prefix + "score " + JavaText.Format(score) + " >= minimum top-K score " + JavaText.Format(minTopKScore) + " (tie-break or approximate-search miss)");
    }

    private static bool DocPassesFilter(Weight filterWeight, LeafReaderContext context, int doc)
    {
        Scorer scorer = filterWeight.Scorer(context);
        if (scorer == null)
        {
            return false;
        }

        TwoPhaseIterator twoPhase = scorer.TwoPhaseIterator();
        if (twoPhase != null)
        {
            return twoPhase.Approximation().Advance(doc) == doc && twoPhase.Matches();
        }

        return scorer.GetEnumerator().Advance(doc) == doc;
    }

    private TopDocs RunSearchTasks(IList<Callable<TopDocs>> tasks, TaskExecutor taskExecutor, Dictionary<int, TopDocs> perLeafResults, IList<LeafReaderContext> leafReaderContexts)
    {
        IList<TopDocs> taskResults = taskExecutor.InvokeAll(tasks);
        for (int i = 0; i < taskResults.Count; i++)
        {
            perLeafResults.Put(leafReaderContexts[i].ord, taskResults[i]);
        }

        tasks.Clear();
        // Merge sort the results
        return MergeLeafResults(perLeafResults.Values().ToArray());
    }

    protected virtual TopDocs SearchLeaf(LeafReaderContext ctx, Weight filterWeight, TimeLimitingKnnCollectorManager timeLimitingKnnCollectorManager)
    {
        TopDocs results = GetLeafResults(ctx, filterWeight, timeLimitingKnnCollectorManager);
        if (ctx.docBase > 0)
        {
            foreach (ScoreDoc scoreDoc in results.scoreDocs)
            {
                scoreDoc.doc += ctx.docBase;
            }
        }

        return results;
    }

    private TopDocs GetLeafResults(LeafReaderContext ctx, Weight filterWeight, TimeLimitingKnnCollectorManager timeLimitingKnnCollectorManager)
    {
        LeafReader reader = ctx.Reader();
        Bits liveDocs = reader.GetLiveDocs();
        if (filterWeight == null)
        {
            AcceptDocs liveacceptDocs = AcceptDocs.FromLiveDocs(liveDocs, reader.MaxDoc());
            return ApproximateSearch(ctx, liveacceptDocs, int.MaxValue, timeLimitingKnnCollectorManager);
        }

        AcceptDocs acceptDocs = AcceptDocs.FromIteratorSupplier(() =>
        {
            Scorer scorer = filterWeight.Scorer(ctx);
            if (scorer == null)
            {
                return DocIdSetIterator.Empty();
            }
            else
            {
                return scorer.GetEnumerator();
            }
        }, liveDocs, reader.MaxDoc());
        int cost = acceptDocs.Cost();
        QueryTimeout queryTimeout = timeLimitingKnnCollectorManager.GetQueryTimeout();
        int perLeafTopK;
        // ctx.parent could be null if this is a MemoryIndex
        if (ctx.parent != null)
        {
            float leafProportion = ctx.Reader().MaxDoc() / (float)ctx.parent.Reader().MaxDoc();
            perLeafTopK = PerLeafTopKCalculation(k, leafProportion); // We don't have a good way to estimate perLeafTopK here, so just do approximate search
        }
        else
        {
            perLeafTopK = k;
        }

        if (cost <= perLeafTopK)
        {
            // If there are <= perLeafTopK possible matches, short-circuit and perform exact search, since
            // HNSW must always visit at least perLeafTopK documents
            return ExactSearch(ctx, acceptDocs.GetEnumerator(), queryTimeout);
        }

        // Perform the approximate kNN search
        // We pass cost + 1 here to account for the edge case when we explore exactly cost vectors
        TopDocs results = ApproximateSearch(ctx, acceptDocs, cost + 1, timeLimitingKnnCollectorManager);
        if ((results.totalHits.relation == TotalHits.Relation.EQUAL_TO && results.scoreDocs.Length >= perLeafTopK) || (queryTimeout != null && queryTimeout()))
        {
            return results;
        }
        else
        {
            // We stopped the kNN search because it visited too many nodes, so fall back to exact search
            return ExactSearch(ctx, acceptDocs.GetEnumerator(), queryTimeout);
        }
    }

    protected internal virtual KnnCollectorManager GetKnnCollectorManager(int k, IndexSearcher searcher)
    {
        return new TopKnnCollectorManager(k, searcher);
    }

    internal class OptimisticKnnCollectorManager : KnnCollectorManager
    {
        private readonly int k;
        private readonly KnnCollectorManager @delegate;
        internal OptimisticKnnCollectorManager(int k, KnnCollectorManager @delegate)
        {
            this.k = k;
            this.@delegate = @delegate;
        }

        public virtual KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
        {
            // The delegate supports optimistic collection
            // ctx.parent could be null if this is a MemoryIndex
            if (@delegate.IsOptimistic() && context.parent != null)
            {
                float leafProportion = context.Reader().MaxDoc() / (float)context.parent.Reader().MaxDoc();
                int perLeafTopK = PerLeafTopKCalculation(k, leafProportion);
                // if we divided by zero above, leafProportion can be NaN and then this would be 0
                if (Asserts.Enabled && !(perLeafTopK > 0))
                    throw new InvalidOperationException("perLeafTopK>0");
                return @delegate.NewOptimisticCollector(visitedLimit, searchStrategy, context, perLeafTopK);
            }

            // We don't support optimistic collection, so just do regular execution path
            return @delegate.NewCollector(visitedLimit, searchStrategy, context);
        }
    }

    /*
     * Returns perLeafTopK, the expected number (K * leafProportion) of hits in a leaf with the given
     * proportion of the entire index, plus three standard deviations of a binomial distribution. Math
     * says there is a 95% probability that this segment's contribution to the global top K hits are
     * <= perLeafTopK.
     */
    private static int PerLeafTopKCalculation(int k, float leafProportion)
    {
        return (int)Math.Max(1, k * leafProportion + LAMBDA * Math.Sqrt(k * leafProportion * (1 - leafProportion)));
    }

    protected internal abstract TopDocs ApproximateSearch(LeafReaderContext context, AcceptDocs acceptDocs, int visitedLimit, KnnCollectorManager knnCollectorManager);
    internal abstract VectorScorer CreateVectorScorer(LeafReaderContext context, FieldInfo fi);
    // We allow this to be overridden so that tests can check what search strategy is used
    protected internal virtual TopDocs ExactSearch(LeafReaderContext context, DocIdSetIterator acceptIterator, QueryTimeout queryTimeout)
    {
        FieldInfo fi = context.Reader().GetFieldInfos().FieldInfo(field);
        if (fi == null || fi.GetVectorDimension() == 0)
        {
            // The field does not exist or does not index vectors
            return NO_RESULTS;
        }

        VectorScorer vectorScorer = CreateVectorScorer(context, fi);
        if (vectorScorer == null)
        {
            return NO_RESULTS;
        }

        int queueSize = Math.Min(k, checked((int)acceptIterator.Cost()));
        HitQueue queue = new HitQueue(queueSize, true);
        TotalHits.Relation relation = TotalHits.Relation.EQUAL_TO;
        ScoreDoc topDoc = queue.Top();
        DocAndFloatFeatureBuffer buffer = new DocAndFloatFeatureBuffer();
        VectorScorer.BulkClass bulkScorer = vectorScorer.Bulk(acceptIterator);
        for (float maxScore = bulkScorer.NextDocsAndScores(DocIdSetIterator.NO_MORE_DOCS, null, buffer); buffer.size > 0; maxScore = bulkScorer.NextDocsAndScores(DocIdSetIterator.NO_MORE_DOCS, null, buffer))
        {
            // Mark results as partial if timeout is met
            if (queryTimeout != null && queryTimeout())
            {
                relation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
                break;
            }

            if (maxScore < topDoc.score)
            {
                // all the scores in this batch are too low, skip
                continue;
            }

            for (int i = 0; i < buffer.size; i++)
            {
                float score = buffer.features[i];
                int doc = buffer.docs[i];
                if (score > topDoc.score)
                {
                    topDoc.score = score;
                    topDoc.doc = doc;
                    topDoc = queue.UpdateTop();
                }
            }
        }

        // Remove any remaining sentinel values
        while (queue.Size() > 0 && queue.Top().score < 0)
        {
            queue.Pop();
        }

        ScoreDoc[] topScoreDocs = new ScoreDoc[queue.Size()];
        for (int i = topScoreDocs.Length - 1; i >= 0; i--)
        {
            topScoreDocs[i] = queue.Pop();
        }

        TotalHits totalHits = new TotalHits(acceptIterator.Cost(), relation);
        return new TopDocs(totalHits, topScoreDocs);
    }

    /// <summary>
    /// <para>
    /// Merges all segment-level kNN results to get the index-level kNN results.
    /// </para>
    /// <para>
    /// The default implementation delegates to <see cref="TopDocs.Merge(int, TopDocs[])"/> to find the
    /// overall top <c>K</c>, which requires input results to be sorted.
    /// </para>
    /// <para>
    /// This method is useful for reading and / or modifying the final results as needed.
    /// </para>
    /// </summary>
    /// <param name="perLeafResults">array of segment-level kNN results.</param>
    /// <returns>index-level kNN results (no constraint on their ordering).</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected internal virtual TopDocs MergeLeafResults(TopDocs[] perLeafResults)
    {
        return TopDocs.Merge(k, perLeafResults);
    }

    // forked from SeededKnnVectorQuery.SeededCollectorManager
    private class ReentrantKnnCollectorManager : KnnCollectorManager
    {
        internal readonly KnnCollectorManager knnCollectorManager;
        internal readonly Dictionary<int, TopDocs> perLeafResults;
        internal ReentrantKnnCollectorManager(KnnCollectorManager knnCollectorManager, Dictionary<int, TopDocs> perLeafResults, AbstractKnnVectorQuery pclass)
        {
            this.pclass = pclass;
            this.knnCollectorManager = knnCollectorManager;
            this.perLeafResults = perLeafResults;
        }

        public virtual KnnCollector NewCollector(int visitLimit, KnnSearchStrategy searchStrategy, LeafReaderContext ctx)
        {
            KnnCollector delegateCollector = knnCollectorManager.NewCollector(visitLimit, searchStrategy, ctx);
            TopDocs seedTopDocs = perLeafResults[ctx.ord];
            VectorScorer scorer = this.pclass.CreateVectorScorer(ctx, ctx.Reader().GetFieldInfos().FieldInfo(this.pclass.field));
            if (seedTopDocs.totalHits.value == 0 || scorer == null)
            {
                // shouldn't happen - we only come here when there are results
                if (Asserts.Enabled && !false)
                    throw new InvalidOperationException("false");
                // on the other hand, it should be safe to return no results?
                return delegateCollector;
            }

            DocIdSetIterator vectorIterator = scorer.GetEnumerator();
            // Handle sparse
            if (vectorIterator is IndexedDISI indexedDISI)
            {
                vectorIterator = IndexedDISI.AsDocIndexIterator(indexedDISI);
            }

            // Most underlying iterators are indexed, so we can map the seed docs to the vector docs
            if (vectorIterator is KnnVectorValues.DocIndexIterator indexIterator)
            {
                DocIdSetIterator seedDocs = new SeededKnnVectorQuery.MappedDISI(indexIterator, new SeededKnnVectorQuery.TopDocsDISI(seedTopDocs, ctx));
                return knnCollectorManager.NewCollector(visitLimit, new KnnSearchStrategy.Seeded(seedDocs, seedTopDocs.scoreDocs.Length, searchStrategy), ctx);
            }

            // could lead to an infinite loop if this ever happens
            if (Asserts.Enabled && !false)
                throw new InvalidOperationException("false");
            return delegateCollector;
        }

        private readonly AbstractKnnVectorQuery pclass;
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(field))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || !SameClassAs(o))
            return false;
        AbstractKnnVectorQuery that = (AbstractKnnVectorQuery)o;
        return k == that.k && Objects.Equals(field, that.field) && Objects.Equals(filter, that.filter) && Objects.Equals(searchStrategy, that.searchStrategy);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(field.GetHashCode(), k, filter?.GetHashCode() ?? 0);
    }

    /// <summary>
    /// </summary>
    /// <returns>the knn vector field where the knn vector search happens.</returns>
    public virtual string GetField()
    {
        return field;
    }

    /// <summary>
    /// </summary>
    /// <returns>the max number of results the KnnVector search returns.</returns>
    public virtual int GetK()
    {
        return k;
    }

    /// <summary>
    /// </summary>
    /// <returns>the filter that is executed before the KnnVector search happens. Only the results
    ///     accepted by this filter are returned by the KnnVector search.</returns>
    public virtual Query GetFilter()
    {
        return filter;
    }

    public virtual KnnSearchStrategy GetSearchStrategy()
    {
        return searchStrategy;
    }
}
