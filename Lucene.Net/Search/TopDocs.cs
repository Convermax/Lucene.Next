using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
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
    private static readonly IComparer<ScoreDoc> SHARD_INDEX_TIE_BREAKER = Comparator.ComparingInt(((d) => d.shardIndex));
    /// <summary>
    /// Internal comparator with docID
    /// </summary>
    private static readonly IComparer<ScoreDoc> DOC_ID_TIE_BREAKER = Comparator.ComparingInt(((d) => d.doc));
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
    internal static bool TieBreakLessThan(ShardRef first, ScoreDoc firstDoc, ShardRef second, ScoreDoc secondDoc, IComparer<ScoreDoc> tieBreaker)
    {
        if (!(tieBreaker != null))
            Debug.Fail("tieBreaker!=null");
        int value = tieBreaker.Compare(firstDoc, secondDoc);
        if (value == 0)
        {
            // Equal Values
            // Tie break in same shard: resolve however the
            // shard had resolved it:
            if (!(first.hitIndex != second.hitIndex))
                Debug.Fail("first.hitIndex!=second.hitIndex");
            return first.hitIndex < second.hitIndex;
        }

        return value < 0;
    }

    // Specialized MergeSortQueue that just merges by
    // relevance score, descending:
    private class ScoreMergeSortQueue : PriorityQueue<ShardRef>
    {
        internal readonly ScoreDoc[][] shardHits;
        internal readonly IComparer<ScoreDoc> tieBreakerComparator;
        public ScoreMergeSortQueue(TopDocs[] shardHits, IComparer<ScoreDoc> tieBreakerComparator) : base(shardHits.Length)
        {
            this.shardHits = new ScoreDoc[shardHits.Length][];
            for (int shardIDX = 0; shardIDX < shardHits.Length; shardIDX++)
            {
                this.shardHits[shardIDX] = shardHits[shardIDX].scoreDocs;
            }

            this.tieBreakerComparator = tieBreakerComparator;
        }

        // Returns true if first is < second
        public override bool LessThan(ShardRef first, ShardRef second)
        {
            if (!(first != second))
                Debug.Fail("first!=second");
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

    private class MergeSortQueue : PriorityQueue<ShardRef>
    {
        // These are really FieldDoc instances:
        internal readonly ScoreDoc[][] shardHits;
        internal readonly FieldComparator<object>[] comparators;
        internal readonly int[] reverseMul;
        internal readonly IComparer<ScoreDoc> tieBreaker;
        public MergeSortQueue(Sort sort, TopDocs[] shardHits, IComparer<ScoreDoc> tieBreaker) : base(shardHits.Length)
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

                        FieldDoc fd = (FieldDoc)(sd);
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
        public override bool LessThan(ShardRef first, ShardRef second)
        {
            if (!(first != second))
                Debug.Fail("first!=second");
            FieldDoc firstFD = (FieldDoc)(shardHits[first.shardIndex][first.hitIndex]);
            FieldDoc secondFD = (FieldDoc)(shardHits[second.shardIndex][second.hitIndex]);
            for (int compIDX = 0; compIDX < comparators.Length; compIDX++)
            {
                FieldComparator comp = comparators[compIDX];
                int cmp = reverseMul[compIDX] * comp.CompareValues(firstFD.fields[compIDX], secondFD.fields[compIDX]);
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
    /// Each {@link TopDocs} instance must be sorted.
    /// </summary>
    /// <remarks>
    /// @see#merge(int, int, TopDocs[])
    /// @lucene.experimental
    /// </remarks>
    public static TopDocs Merge(int topN, TopDocs[] shardHits)
    {
        return Merge(0, topN, shardHits);
    }

    /// <summary>
    /// Same as {@link #merge(int, TopDocs[])} but also ignores the top {@code start} top docs. This is
    /// typically useful for pagination.
    /// 
    /// <p>docIDs are expected to be in consistent pattern i.e. either all ScoreDocs have their
    /// shardIndex set, or all have them as -1 (signifying that all hits belong to same searcher)
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public static TopDocs Merge(int start, int topN, TopDocs[] shardHits)
    {
        return MergeAux(null, start, topN, shardHits, DEFAULT_TIE_BREAKER);
    }

    /// <summary>
    /// Same as above, but accepts the passed in tie breaker
    /// 
    /// <p>docIDs are expected to be in consistent pattern i.e. either all ScoreDocs have their
    /// shardIndex set, or all have them as -1 (signifying that all hits belong to same searcher)
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public static TopDocs Merge(int start, int topN, TopDocs[] shardHits, IComparer<ScoreDoc> tieBreaker)
    {
        return MergeAux(null, start, topN, shardHits, tieBreaker);
    }

    /// <summary>
    /// Returns a new TopFieldDocs, containing topN results across the provided TopFieldDocs, sorting
    /// by the specified {@link Sort}. Each of the TopDocs must have been sorted by the same Sort, and
    /// sort field values must have been filled.
    /// </summary>
    /// <remarks>
    /// @see#merge(Sort, int, int, TopFieldDocs[])
    /// @lucene.experimental
    /// </remarks>
    public static TopFieldDocs Merge(Sort sort, int topN, TopFieldDocs[] shardHits)
    {
        return Merge(sort, 0, topN, shardHits);
    }

    /// <summary>
    /// Same as {@link #merge(Sort, int, TopFieldDocs[])} but also ignores the top {@code start} top
    /// docs. This is typically useful for pagination.
    /// 
    /// <p>docIDs are expected to be in consistent pattern i.e. either all ScoreDocs have their
    /// shardIndex set, or all have them as -1 (signifying that all hits belong to same searcher)
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public static TopFieldDocs Merge(Sort sort, int start, int topN, TopFieldDocs[] shardHits)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must be non-null when merging field-docs");
        }

        return (TopFieldDocs)(MergeAux(sort, start, topN, shardHits, DEFAULT_TIE_BREAKER));
    }

    /// <summary>
    /// Pass in a custom tie breaker for ordering results
    /// </summary>
    /// <remarks>@lucene.experimental</remarks>
    public static TopFieldDocs Merge(Sort sort, int start, int topN, TopFieldDocs[] shardHits, IComparer<ScoreDoc> tieBreaker)
    {
        if (sort == null)
        {
            throw new ArgumentException("sort must be non-null when merging field-docs");
        }

        return (TopFieldDocs)(MergeAux(sort, start, topN, shardHits, tieBreaker));
    }

    /// <summary>
    /// Auxiliary method used by the {@link #merge} impls. A sort value of null is used to indicate
    /// that docs should be sorted by score.
    /// </summary>
    private static TopDocs MergeAux(Sort sort, int start, int size, TopDocs[] shardHits, IComparer<ScoreDoc> tieBreaker)
    {
        PriorityQueue<ShardRef> queue;
        if (sort == null)
        {
            queue = new ScoreMergeSortQueue(shardHits, tieBreaker);
        }
        else
        {
            queue = new MergeSortQueue(sort, shardHits, tieBreaker);
        }

        long totalHitCount = 0;
        TotalHits.Relation totalHitsRelation = TotalHits.Relation.EQUAL_TO;
        int availHitCount = 0;
        for (int shardIDX = 0; shardIDX < shardHits.Length; shardIDX++)
        {
            TopDocs shard = shardHits[shardIDX];
            // totalHits can be non-zero even if no hits were
            // collected, when searchAfter was used:
            totalHitCount += shard.totalHits.Value();
            // If any hit count is a lower bound then the merged
            // total hit count is a lower bound as well
            if (shard.totalHits.Relation() == TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO)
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
                if (!(queue.Count() > 0))
                    Debug.Fail("queue.Count>0");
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
}
