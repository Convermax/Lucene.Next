using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A Query that re-scores another Query with a <see cref="DoubleValuesSource"/> function and cut-off the
/// results at top N. Unlike <see cref="Rescorer"/> which does rescoring at post-collection phase, this
/// Query does the rescoring at rewrite() phase. The reason it operates in rewrite phase is to be
/// compatible with KNN vector query, where the results are collected upfront, but it can work with
/// any type of Query. Unlike or <c>FunctionScoreQuery</c>, this Query will work even with the
/// no-scoring <see cref="ScoreMode"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class RescoreTopNQuery : Query
{
    /// <summary>
    /// Number of candidates whose loads are kept in flight while rescoring. Large enough to cover the
    /// queue depth a block device needs to reach its peak read rate, small enough that the buffer does
    /// not grow with the rescoring set.
    /// </summary>
    private static readonly int PREFETCH_WINDOW = 128;

    private readonly int n;
    private readonly Query query;
    private readonly DoubleValuesSource valuesSource;
    /// <summary>
    /// Execute the inner Query, re-score using a customizable DoubleValueSource and trim down the
    /// result to k
    /// </summary>
    /// <param name="query">the query to execute as initial phase</param>
    /// <param name="valuesSource">the double value source to re-score</param>
    /// <param name="n">the number of documents to find</param>
    /// <exception cref="ArgumentException">if <c>n</c> is less than 1</exception>
    public RescoreTopNQuery(Query query, DoubleValuesSource valuesSource, int n)
    {
        if (n < 1)
        {
            throw new ArgumentException("n must be >= 1");
        }

        this.query = query;
        this.valuesSource = valuesSource;
        this.n = n;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        DoubleValuesSource rewrittenValueSource = valuesSource.Rewrite(indexSearcher);
        IndexReader reader = indexSearcher.GetIndexReader();
        Query rewritten = indexSearcher.Rewrite(query);
        Weight weight = indexSearcher.CreateWeight(rewritten, ScoreMode.COMPLETE_NO_SCORES, 1.0F);
        HitQueue queue = new HitQueue(n, false);
        // A value source that reads the inner scorer's score must be consumed at the scorer's current
        // position, so those cannot be prefetched ahead and are scored as we go.
        int originalCount = valuesSource.NeedsScores() ? RescoreInline(reader, weight, rewrittenValueSource, queue) : RescoreWithPrefetch(reader, weight, rewrittenValueSource, queue);
        if (queue.Size() == 0)
        {
            return new MatchNoDocsQuery("No documents to rescore");
        }

        int i = 0;
        ScoreDoc[] scoreDocs = new ScoreDoc[queue.Size()];
        foreach (ScoreDoc topDoc in queue)
        {
            scoreDocs[i++] = topDoc;
        }

        TopDocs topDocs = new TopDocs(new TotalHits(originalCount, TotalHits.Relation.EQUAL_TO), scoreDocs);
        return DocAndScoreQuery.CreateDocAndScoreQuery(reader, topDocs, 0);
    }

    private int RescoreInline(IndexReader reader, Weight weight, DoubleValuesSource rewrittenValueSource, HitQueue queue)
    {
        int originalCount = 0;
        foreach (var leaf in reader.Leaves())
        {
            Scorer innerScorer = weight.Scorer(leaf);
            if (innerScorer == null)
            {
                continue;
            }

            DoubleValues rescores = rewrittenValueSource.GetValues(leaf, GetDoubleValues(innerScorer));
            DocIdSetIterator iterator = innerScorer.GetEnumerator();
            while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                RescoreInto(queue, rescores, leaf.docBase, iterator.DocID());

                originalCount++;
            }
        }

        return originalCount;
    }

    /// <summary>
    /// <para>
    /// Starts the loads for the candidates ahead of the scoring position, so that more than one read
    /// is in flight when the values live on slow storage.
    /// </para>
    /// <para>
    /// Candidates are held in a fixed-size ring rather than buffered in full: a rerank shortlist
    /// can be large, and its size is a function of the query rather than of the index. Each iteration
    /// issues the prefetch for one candidate and, once the ring is full, scores the oldest one, which
    /// by then has had a whole window of candidates' worth of time to load. That keeps <see cref="PREFETCH_WINDOW"/> reads in flight from end to end instead of draining every time a batch is
    /// scored. The ring spans segments, because a shortlist is spread over all of them and a
    /// segment-at-a-time window would go idle at every boundary.
    /// </para>
    /// <para>
    /// Only doc ids are buffered, never values.
    /// </para>
    /// </summary>
    private int RescoreWithPrefetch(IndexReader reader, Weight weight, DoubleValuesSource rewrittenValueSource, HitQueue queue)
    {
        IList<LeafReaderContext> leaves = reader.Leaves();
        DoubleValues[] leafValues = new DoubleValues[leaves.Count];
        PrefetchRing ring = new PrefetchRing(PREFETCH_WINDOW);

        int originalCount = 0;
        for (int i = 0; i < leaves.Count; i++)
        {
            LeafReaderContext leaf = leaves[i];
            Scorer innerScorer = weight.Scorer(leaf);
            if (innerScorer == null)
            {
                continue;
            }

            DoubleValues rescores = rewrittenValueSource.GetValues(leaf, null);
            leafValues[i] = rescores;
            DocIdSetIterator iterator = innerScorer.GetEnumerator();
            while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                int docId = iterator.DocID();
                // Issue the load first, so that the new read is in flight while we block on the oldest one.
                rescores.Prefetch(docId);
                if (ring.IsFull())
                {
                    ScoreOldest(ring, leaves, leafValues, queue);
                    originalCount++;
                }

                ring.Append(i, docId);
            }
        }

        while (ring.IsEmpty() == false)
        {
            ScoreOldest(ring, leaves, leafValues, queue);
            originalCount++;
        }

        return originalCount;
    }

    /// <summary>
    /// Scores the candidate that has been in the ring longest, and so has had the most time to load,
    /// then drops it.
    /// </summary>
    private static void ScoreOldest(PrefetchRing ring, IList<LeafReaderContext> leaves, DoubleValues[] leafValues, HitQueue queue)
    {
        int leafOrd = ring.OldestLeaf();
        RescoreInto(queue, leafValues[leafOrd], leaves[leafOrd].docBase, ring.OldestDoc());
        ring.RemoveOldest();
    }

    /// <summary>
    /// Fixed-size FIFO of the candidates whose loads have been issued but whose scores have not been
    /// read yet. Holds doc ids and the segment they belong to, never values, and never grows with the
    /// size of the rescoring set.
    /// </summary>
    private sealed class PrefetchRing
    {
        private readonly int[] docs;
        private readonly int[] leafOrds;
        private int head;
        private int size;

        internal PrefetchRing(int capacity)
        {
            this.docs = new int[capacity];
            this.leafOrds = new int[capacity];
        }

        internal bool IsFull()
        {
            return size == docs.Length;
        }

        internal bool IsEmpty()
        {
            return size == 0;
        }

        /// <summary>
        /// Adds a candidate. A window may straddle segments, so the segment travels with the doc id.
        /// </summary>
        internal void Append(int leafOrd, int doc)
        {
            if (Asserts.Enabled && !(IsFull() == false))
                throw new InvalidOperationException("ring is full");
            int tail = (head + size) % docs.Length;
            docs[tail] = doc;
            leafOrds[tail] = leafOrd;
            size++;
        }

        internal int OldestDoc()
        {
            if (Asserts.Enabled && !(IsEmpty() == false))
                throw new InvalidOperationException("ring is empty");
            return docs[head];
        }

        internal int OldestLeaf()
        {
            if (Asserts.Enabled && !(IsEmpty() == false))
                throw new InvalidOperationException("ring is empty");
            return leafOrds[head];
        }

        internal void RemoveOldest()
        {
            if (Asserts.Enabled && !(IsEmpty() == false))
                throw new InvalidOperationException("ring is empty");
            head = (head + 1) % docs.Length;
            size--;
        }
    }

    private static void RescoreInto(HitQueue queue, DoubleValues values, int docBase, int docId)
    {
        if (values.AdvanceExact(docId))
        {
            queue.InsertWithOverflow(new ScoreDoc(docBase + docId, (float)values.DoubleValue()));
        }
        else
        {
            queue.InsertWithOverflow(new ScoreDoc(docBase + docId, 0F));
        }
    }

    private DoubleValues GetDoubleValues(Scorer innerScorer)
    {
        // if the value source doesn't need document score to compute value, return null
        if (valuesSource.NeedsScores() == false)
        {
            return null;
        }

        return DoubleValuesSource.FromScorer(innerScorer);
    }

    public override int GetHashCode()
    {
        int result = valuesSource.GetHashCode();
        result = 31 * result + Objects.Hash(query, n);
        return result;
    }

    public override bool Equals(Query o)
    {
        if (this == o)
            return true;
        if (o == null || GetType() != o.GetType())
            return false;
        RescoreTopNQuery that = (RescoreTopNQuery)o;
        return Objects.Equals(query, that.query) && Objects.Equals(valuesSource, that.valuesSource) && n == that.n;
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor);
    }

    public override string ToString(string field)
    {
        return GetType().GetSimpleName() + ":" + query.ToString(field) + ":" + valuesSource.ToString() + "[" + n + "]";
    }

    /// <summary>
    /// Utility method to create a new RescoreTopNQuery which uses full-precision vectors for
    /// rescoring.
    /// </summary>
    /// <param name = "in">the inner Query to rescore</param>
    /// <param name = "targetVector">the target vector to compute score</param>
    /// <param name = "field">the vector field to compute score</param>
    /// <param name = "n">the number of results to keep</param>
    /// <returns>the RescoreTopNQuery</returns>
    public static Query CreateFullPrecisionRescorerQuery(Query @in, float[] targetVector, string field, int n)
    {
        DoubleValuesSource valueSource = new FullPrecisionFloatVectorSimilarityValuesSource(targetVector, field);
        return new RescoreTopNQuery(@in, valueSource, n);
    }

    /// <summary>
    /// Utility method to create a new RescoreTopNQuery which uses half-precision (FLOAT16) vectors for
    /// rescoring.
    /// </summary>
    /// <param name = "in">the inner Query to rescore</param>
    /// <param name = "targetVector">the target vector to compute score, as FLOAT16 bit patterns</param>
    /// <param name = "field">the vector field to compute score</param>
    /// <param name = "n">the number of results to keep</param>
    /// <returns>the RescoreTopNQuery</returns>
    public static Query CreateFullPrecisionRescorerQuery(Query @in, short[] targetVector, string field, int n)
    {
        DoubleValuesSource valuesSource = new FullPrecisionFloat16VectorSimilarityValuesSource(targetVector, field);
        return new RescoreTopNQuery(@in, valuesSource, n);
    }

    /// <summary>
    /// <para>
    /// Creates a <c>RescoreTopNQuery</c> that computes top N results using multi-vector similarity
    /// comparisons against a late interaction field.
    /// </para>
    /// <para>
    /// Note: This query computes late interaction field similarity for the entire match-set of
    /// wrapped query, and returns a new query with only top-N hits in the match-set. This is typically
    /// useful in combining a query's results with other queries for hybrid search. To simply rerank
    /// the top N hits without scoring entire match-set, see <see cref="LateInteractionRescorer"/>.
    /// </para>
    /// </summary>
    /// <param name="in">the inner Query to rescore</param>
    /// <param name="n">number of results to keep</param>
    /// <param name="fieldName">the <c>Lucene.document.LateInteractionField</c> for recomputing
    ///     top N hits</param>
    /// <param name="queryVector">query multi-vector to use for similarity comparisons</param>
    /// <param name="vectorSimilarityFunction">function to use for vector similarity comparisons.</param>
    public static Query CreateLateInteractionQuery(Query @in, int n, string fieldName, float[][] queryVector, VectorSimilarityFunction vectorSimilarityFunction)
    {
        LateInteractionFloatValuesSource valuesSource = new LateInteractionFloatValuesSource(fieldName, queryVector, vectorSimilarityFunction);
        return new RescoreTopNQuery(@in, valuesSource, n);
    }
}
