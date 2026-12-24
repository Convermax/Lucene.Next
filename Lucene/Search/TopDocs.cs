using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Represents hits returned by <see cref="IndexSearcher.Search(Query, int)"/>.
/// </summary>
public class TopDocs
{
    /// <summary>
    /// The total number of hits for the query.
    /// </summary>
    public TotalHits totalHits;
    /// <summary>
    /// The top hits for the query.
    /// </summary>
    public ScoreDoc[] scoreDocs;
    /// <summary>
    /// Internal comparator with shardIndex
    /// </summary>
    private static readonly IComparer<ScoreDoc> SHARD_INDEX_TIE_BREAKER = Comparator.ComparingInt<ScoreDoc>((d) => d.shardIndex);
    /// <summary>
    /// Internal comparator with docID
    /// </summary>
    private static readonly IComparer<ScoreDoc> DOC_ID_TIE_BREAKER = Comparator.ComparingInt<ScoreDoc>((d) => d.doc);
    /// <summary>
    /// Default comparator
    /// </summary>
    private static readonly IComparer<ScoreDoc> DEFAULT_TIE_BREAKER = SHARD_INDEX_TIE_BREAKER.ThenComparing(DOC_ID_TIE_BREAKER);
    /// <summary>
    /// Constructs a TopDocs.
    /// </summary>
    public TopDocs(TotalHits totalHits, ScoreDoc[] scoreDocs)
    {
        this.totalHits = totalHits;
        this.scoreDocs = scoreDocs;
    }

    // Refers to one hit:
    private sealed class ShardRef
    {
        // Which shard (index into shardHits[]):
        internal readonly int shardIndex;
        // Which hit within the shard:
        internal int hitIndex;
        internal ShardRef(int shardIndex)
        {
            this.shardIndex = shardIndex;
        }

        public override string ToString()
        {
            return "ShardRef(shardIndex=" + shardIndex + " hitIndex=" + hitIndex + ")";
        }
    }

    /// <summary>
    /// Use the tie breaker if provided. If tie breaker returns 0 signifying equal values, we use hit
    /// indices to tie break intra shard ties
    /// </summary>
    private static bool TieBreakLessThan(ShardRef first, ScoreDoc firstDoc, ShardRef second, ScoreDoc secondDoc, IComparer<ScoreDoc> tieBreaker)
    {
        if (Asserts.Enabled && !(tieBreaker != null))
            throw new InvalidOperationException("tieBreaker!=null");
        int value = tieBreaker.Compare(firstDoc, secondDoc);
        if (value == 0)
        {
            // Equal Values
            // Tie break in same shard: resolve however the
            // shard had resolved it:
            if (Asserts.Enabled && !(first.hitIndex != second.hitIndex))
                throw new InvalidOperationException("first.hitIndex!=second.hitIndex");
            return first.hitIndex < second.hitIndex;
        }

        return value < 0;
    }

    // LessThan that just sorts by relevance score, descending:
    private class ScoreLessThan /*: PriorityQueue<ShardRef>.LessThan<ShardRef>*/
    {
        private readonly ScoreDoc[][] shardHits;
        private readonly IComparer<ScoreDoc> tieBreakerComparator;
        public ScoreLessThan(TopDocs[] shardHits, IComparer<ScoreDoc> tieBreakerComparator)
        {
            this.shardHits = new ScoreDoc[shardHits.Length][];
            for (int shardIDX = 0; shardIDX < shardHits.Length; shardIDX++)
            {
                this.shardHits[shardIDX] = shardHits[shardIDX].scoreDocs;
            }

            this.tieBreakerComparator = tieBreakerComparator;
        }

        // Returns true if first is < second
        public bool LessThan(ShardRef first, ShardRef second)
        {
            if (Asserts.Enabled && !(first != second))
                throw new InvalidOperationException("first!=second");
            ScoreDoc firstScoreDoc = shardHits[first.shardIndex][first.hitIndex];
            ScoreDoc secondScoreDoc = shardHits[second.shardIndex][second.hitIndex];
            if (firstScoreDoc.score < secondScoreDoc.score)
            {
                return false;
            }
            else if (firstScoreDoc.score > secondScoreDoc.score)
            {
                return true;
            }
            else
            {
                return TieBreakLessThan(first, firstScoreDoc, second, secondScoreDoc, tieBreakerComparator);
            }
        }
    }

    private class ShardRefLessThan /*: PriorityQueue<ShardRef>.LessThan<ShardRef> */
    {
        // These are really FieldDoc instances:
        internal readonly ScoreDoc[][] shardHits;
        internal readonly FieldComparator[] comparators;
        internal readonly int[] reverseMul;
        internal readonly IComparer<ScoreDoc> tieBreaker;
        internal ShardRefLessThan(Sort sort, TopDocs[] shardHits, IComparer<ScoreDoc> tieBreaker)
        {
            this.shardHits = new ScoreDoc[shardHits.Length][];
            this.tieBreaker = tieBreaker;
            for (int shardIDX = 0; shardIDX < shardHits.Length; shardIDX++)
            {
                ScoreDoc[] shard = shardHits[shardIDX].scoreDocs;
                // System.out.println("  init shardIdx=" + shardIDX + " hits=" + shard);
                if (shard != null)
                {
                    this.shardHits[shardIDX] = shard;
                    // Fail gracefully if API is misused:
                    for (int hitIDX = 0; hitIDX < shard.Length; hitIDX++)
                    {
                        ScoreDoc sd = shard[hitIDX];
                        if (!(sd is FieldDoc))
                        {
                            throw new ArgumentException("shard " + shardIDX + " was not sorted by the provided Sort (expected FieldDoc but got ScoreDoc)");
                        }

                        FieldDoc fd = (FieldDoc)sd;
                        if (fd.fields == null)
                        {
                            throw new ArgumentException("shard " + shardIDX + " did not set sort field values (FieldDoc.fields is null)");
                        }
                    }
                }
            }

            SortField[] sortFields = sort.GetSort();
            comparators = new FieldComparator[sortFields.Length];
            reverseMul = new int[sortFields.Length];
            for (int compIDX = 0; compIDX < sortFields.Length; compIDX++)
            {
                SortField sortField = sortFields[compIDX];
                comparators[compIDX] = sortField.GetComparator(1, Pruning.NONE);
                reverseMul[compIDX] = sortField.GetReverse() ? -1 : 1;
            }
        }

        // Returns true if first is < second
        public bool LessThan(ShardRef first, ShardRef second)
        {
            if (Asserts.Enabled && !(first != second))
                throw new InvalidOperationException("first!=second");
            FieldDoc firstFD = (FieldDoc)shardHits[first.shardIndex][first.hitIndex];
            FieldDoc secondFD = (FieldDoc)shardHits[second.shardIndex][second.hitIndex];
            for (int compIDX = 0; compIDX < comparators.Length; compIDX++)
            {
                FieldComparator comp = comparators[compIDX];
                int cmp = reverseMul[compIDX] * comp.CompareValues(firstFD.fields.GetValue(compIDX), secondFD.fields.GetValue(compIDX));
                if (cmp != 0)
                {
                    // System.out.println("    return " + (cmp < 0));
                    return cmp < 0;
                }
            }

            return TieBreakLessThan(first, firstFD, second, secondFD, tieBreaker);
        }
    }

    /// <summary>
    /// Returns a new TopDocs, containing topN results across the provided TopDocs, sorting by score.
    /// Each <see cref="TopDocs"/> instance must be sorted.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="Merge(int, int, TopDocs[])"/>
    public static TopDocs Merge(int topN, TopDocs[] shardHits)
    {
        return Merge(0, topN, shardHits);
    }

    /// <summary>
    /// <para>
    /// Same as <see cref="Merge(int, TopDocs[])"/> but also ignores the top <c>start</c> top docs. This is
    /// typically useful for pagination.
    /// </para>
    /// <para>
    /// docIDs are expected to be in consistent pattern i.e. either all ScoreDocs have their
    /// shardIndex set, or all have them as -1 (signifying that all hits belong to same searcher)
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static TopDocs Merge(int start, int topN, TopDocs[] shardHits)
    {
        return MergeAux(null, start, topN, shardHits, DEFAULT_TIE_BREAKER);
    }

    /// <summary>
    /// <para>
    /// Same as above, but accepts the passed in tie breaker
    /// </para>
    /// <para>
    /// docIDs are expected to be in consistent pattern i.e. either all ScoreDocs have their
    /// shardIndex set, or all have them as -1 (signifying that all hits belong to same searcher)
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static TopDocs Merge(int start, int topN, TopDocs[] shardHits, IComparer<ScoreDoc> tieBreaker)
    {
        return MergeAux(null, start, topN, shardHits, tieBreaker);
    }

    /// <summary>
    /// Returns a new TopFieldDocs, containing topN results across the provided TopFieldDocs, sorting
    /// by the specified <see cref="Sort"/>. Each of the TopDocs must have been sorted by the same Sort, and
    /// sort field values must have been filled.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    /// <seealso cref="Merge(Sort, int, int, TopFieldDocs[])"/>
    public static TopFieldDocs Merge(Sort sort, int topN, TopFieldDocs[] shardHits)
    {
        return Merge(sort, 0, topN, shardHits);
    }

    /// <summary>
    /// <para>
    /// Same as <see cref="Merge(Sort, int, TopFieldDocs[])"/> but also ignores the top <c>start</c> top
    /// docs. This is typically useful for pagination.
    /// </para>
    /// <para>
    /// docIDs are expected to be in consistent pattern i.e. either all ScoreDocs have their
    /// shardIndex set, or all have them as -1 (signifying that all hits belong to same searcher)
    /// </para>
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static TopFieldDocs Merge(Sort sort, int start, int topN, TopFieldDocs[] shardHits)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must be non-null when merging field-docs");
        }

        return (TopFieldDocs)MergeAux(sort, start, topN, shardHits, DEFAULT_TIE_BREAKER);
    }

    /// <summary>
    /// Pass in a custom tie breaker for ordering results
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public static TopFieldDocs Merge(Sort sort, int start, int topN, TopFieldDocs[] shardHits, IComparer<ScoreDoc> tieBreaker)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must be non-null when merging field-docs");
        }

        return (TopFieldDocs)MergeAux(sort, start, topN, shardHits, tieBreaker);
    }

    /// <summary>
    /// Auxiliary method used by the <see cref="Merge(int, TopDocs[])"/> impls. A sort value of null is used to indicate
    /// that docs should be sorted by score.
    /// </summary>
    private static TopDocs MergeAux(Sort sort, int start, int size, TopDocs[] shardHits, IComparer<ScoreDoc> tieBreaker)
    {
        PriorityQueue<ShardRef> queue;
        if (sort == null)
        {
            queue = new PriorityQueue<ShardRef>(shardHits.Length, new ScoreLessThan(shardHits, tieBreaker).LessThan);
        }
        else
        {
            queue = new PriorityQueue<ShardRef>(shardHits.Length, new ShardRefLessThan(sort, shardHits, tieBreaker).LessThan);
        }

        long totalHitCount = 0;
        TotalHits.Relation totalHitsRelation = TotalHits.Relation.EQUAL_TO;
        int availHitCount = 0;
        for (int shardIDX = 0; shardIDX < shardHits.Length; shardIDX++)
        {
            TopDocs shard = shardHits[shardIDX];
            // totalHits can be non-zero even if no hits were
            // collected, when searchAfter was used:
            totalHitCount += shard.totalHits.value;
            // If any hit count is a lower bound then the merged
            // total hit count is a lower bound as well
            if (shard.totalHits.relation == TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO)
            {
                totalHitsRelation = TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO;
            }

            if (shard.scoreDocs != null && shard.scoreDocs.Length > 0)
            {
                availHitCount += shard.scoreDocs.Length;
                queue.Add(new ShardRef(shardIDX));
            }
        }

        ScoreDoc[] hits;
        bool unsetShardIndex = false;
        if (availHitCount <= start)
        {
            hits = new ScoreDoc[0];
        }
        else
        {
            hits = new ScoreDoc[Math.Min(size, availHitCount - start)];
            int requestedResultWindow = start + size;
            int numIterOnHits = Math.Min(availHitCount, requestedResultWindow);
            int hitUpto = 0;
            while (hitUpto < numIterOnHits)
            {
                if (Asserts.Enabled && !(queue.Size() > 0))
                    throw new InvalidOperationException("queue.Count>0");
                ShardRef @ref = queue.Top();
                ScoreDoc hit = shardHits[@ref.shardIndex].scoreDocs[@ref.hitIndex++];
                // Irrespective of whether we use shard indices for tie breaking or not, we check for
                // consistent
                // order in shard indices to defend against potential bugs
                if (hitUpto > 0)
                {
                    if (unsetShardIndex != (hit.shardIndex == -1))
                    {
                        throw new ArgumentException("Inconsistent order of shard indices");
                    }
                }

                unsetShardIndex |= hit.shardIndex == -1;
                if (hitUpto >= start)
                {
                    hits[hitUpto - start] = hit;
                }

                hitUpto++;
                if (@ref.hitIndex < shardHits[@ref.shardIndex].scoreDocs.Length)
                {
                    // Not done with this these TopDocs yet:
                    queue.UpdateTop();
                }
                else
                {
                    queue.Pop();
                }
            }
        }

        TotalHits totalHits = new TotalHits(totalHitCount, totalHitsRelation);
        if (sort == null)
        {
            return new TopDocs(totalHits, hits);
        }
        else
        {
            return new TopFieldDocs(totalHits, hits, sort.GetSort());
        }
    }

    private record ShardIndexAndDoc(int shardIndex, int doc)
    {
    }

    /// <summary>
    /// <para>
    /// Reciprocal Rank Fusion method.
    /// </para>
    /// <para>
    /// This method combines different search results into a single ranked list by combining their
    /// ranks. This is especially well suited when combining hits computed via different methods, whose
    /// score distributions are hardly comparable.
    /// </para>
    /// </summary>
    /// <param name="topN">the top N results to be returned</param>
    /// <param name="k">a constant determines how much influence documents in individual rankings have on the
    ///     final result. A higher value gives lower rank documents more influence. k should be greater
    ///     than or equal to 1.</param>
    /// <param name="hits">a list of TopDocs to apply RRF on</param>
    /// <returns>a TopDocs contains the top N ranked results.</returns>
    public static TopDocs Rrf(int topN, int k, TopDocs[] hits)
    {
        if (topN < 1)
        {
            throw new ArgumentException("topN must be >= 1, got " + topN);
        }

        if (k < 1)
        {
            throw new ArgumentException("k must be >= 1, got " + k);
        }

        bool? shardIndexSet = null;
        foreach (TopDocs topDocs in hits)
        {
            foreach (ScoreDoc scoreDoc in topDocs.scoreDocs)
            {
                bool thisShardIndexSet = scoreDoc.shardIndex != -1;
                if (shardIndexSet == null)
                {
                    shardIndexSet = thisShardIndexSet;
                }
                else if (shardIndexSet.Value != thisShardIndexSet)
                {
                    throw new ArgumentException("All hits must either have their ScoreDoc#shardIndex set, or unset (-1), not a mix of both.");
                }
            }
        }

        // Compute the rrf score as a double to reduce accuracy loss due to floating-point arithmetic.
        Dictionary<ShardIndexAndDoc, double> rrfScore = new Dictionary<ShardIndexAndDoc, double>();
        long totalHitCount = 0;
        foreach (TopDocs topDoc in hits)
        {
            // A document is a hit globally if it is a hit for any of the top docs, so we compute the
            // total hit count as the max total hit count.
            totalHitCount = Math.Max(totalHitCount, topDoc.totalHits.value);
            for (int i = 0; i < topDoc.scoreDocs.Length; ++i)
            {
                ScoreDoc scoreDoc = topDoc.scoreDocs[i];
                int rank = i + 1;
                double rrfScoreContribution = 1D / checked(k + rank);
                rrfScore.Compute(new ShardIndexAndDoc(scoreDoc.shardIndex, scoreDoc.doc), (_, score) => (score == null ? 0 : score) + rrfScoreContribution);
            }
        }

        IList<KeyValuePair<ShardIndexAndDoc, double>> rrfScoreRank = new List<KeyValuePair<ShardIndexAndDoc, double>>(rrfScore.EntrySet());
        rrfScoreRank.Sort(Map.Entry.ComparingByValue<ShardIndexAndDoc, double>().Reversed().ThenComparing(Map.Entry.ComparingByKey<ShardIndexAndDoc, double>(Comparator.ComparingInt<ShardIndexAndDoc>(v => v.doc))).ThenComparing(Map.Entry.ComparingByKey<ShardIndexAndDoc, double>(Comparator.ComparingInt<ShardIndexAndDoc>(v => v.shardIndex))));
        ScoreDoc[] rrfScoreDocs = new ScoreDoc[Math.Min(topN, rrfScoreRank.Count)];
        for (int i = 0; i < rrfScoreDocs.Length; i++)
        {
            KeyValuePair<ShardIndexAndDoc, double> entry = rrfScoreRank[i];
            int doc = entry.GetKey().doc;
            int shardIndex = entry.GetKey().shardIndex;
            float score = entry.GetValue().FloatValue();
            rrfScoreDocs[i] = new ScoreDoc(doc, score, shardIndex);
        }

        TotalHits totalHits = new TotalHits(totalHitCount, TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO);
        return new TopDocs(totalHits, rrfScoreDocs);
    }
}
