using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// <para>
/// Tests for <see cref="DiversifyingNearestChildrenKnnCollector"/>.
/// </para>
/// <para>
/// Correctness tests verify behaviour of the collector in various scenarios, including edge
/// cases.
/// </para>
/// </summary>
public class TestDiversifyingNearestChildrenKnnCollectorPerformance : LuceneTestCase
{
    /// <summary>
    /// Builds a BitSet whose set bits are the parent doc ids in a contiguous block-join layout.
    /// </summary>
    private static BitSet ParentBitSet(int numParents, int childrenPerParent)
    {
        int[] parentDocIds = new int[numParents];
        for (int p = 1; p <= numParents; p++)
        {
            // layout: [child_0 … child_{C-1}, parent_C], repeated
            // e.g. with 3 children per parent: [0,1,2,3, 4,5,6,7, 8,9,10,11, ...] → parent doc ids are
            // 3,7,11,...
            parentDocIds[p - 1] = p * (childrenPerParent + 1) - 1;
        }

        int totalDocs = numParents * (childrenPerParent + 1); // children + 1 parent per block
        return BitSet.Of(new TestToParentJoinKnnResults.IntArrayDocIdSetIterator(parentDocIds, numParents), totalDocs + 1);
    }

    /// <summary>
    /// Collects all children in order and returns topDocs.
    /// </summary>
    private static TopDocs CollectAll(int k, BitSet parents, int[] childIds, float[] scores)
    {
        DiversifyingNearestChildrenKnnCollector collector = new DiversifyingNearestChildrenKnnCollector(k, int.MaxValue, parents);
        for (int i = 0; i < childIds.Length; i++)
        {
            collector.Collect(childIds[i], scores[i]);
        }

        return collector.GetTopDocs();
    }

    private int[] BuildChildIds(int numParents, int childrenPerParent)
    {
        int totalChildren = numParents * childrenPerParent;
        int[] childIds = new int[totalChildren];
        for (int childIndex = 0; childIndex < childrenPerParent; childIndex++)
        {
            childIds[childIndex] = childIndex;
        }

        for (int childIndex = childrenPerParent; childIndex < totalChildren; childIndex++)
        {
            int parentCounter = childIndex / childrenPerParent;
            int previousParentDocId = (parentCounter) * (childrenPerParent + 1) - 1;
            int offset = (childIndex + 1) % childrenPerParent;
            if (offset == 0)
            {
                offset = childrenPerParent;
            }

            childIds[childIndex] = previousParentDocId + offset;
        }

        return childIds;
    }

    private float[] BuildChildScores(int numParents, int childrenPerParent)
    {
        int totalChildren = numParents * childrenPerParent;
        float[] scores = new float[totalChildren];
        for (int childIndex = 0; childIndex < totalChildren; childIndex++)
        {
            scores[childIndex] = (childIndex + 1) * 0.1F;
        }

        return scores;
    }

    public virtual void TestCollect_shouldReturnSameAsBruteForceOrdering()
    {
        int numParents = 200;
        int childrenPerParent = 10;
        BitSet parents = ParentBitSet(numParents, childrenPerParent);

        int totalChildren = numParents * childrenPerParent;
        int[] childIds = BuildChildIds(numParents, childrenPerParent);
        float[] scores = BuildChildScores(numParents, childrenPerParent);

        // Brute-force: best (child, score) per parent, sorted by score desc, take top-k
        int[] bestChild = new int[numParents];
        float[] bestScore = new float[numParents];
        Arrays.Fill(bestScore, float.NegativeInfinity);
        for (int ci = 0; ci < totalChildren; ci++)
        {
            int p = ci / childrenPerParent;
            if (scores[ci] > bestScore[p])
            {
                bestScore[p] = scores[ci];
                bestChild[p] = childIds[ci];
            }
        }

        foreach (int k in new int[] { 10, 50, 100 })
        {
            TopDocs topDocs = CollectAll(k, parents, childIds, scores);
            AssertEquals("size k=" + k, Math.Min(k, numParents), topDocs.ScoreDocs.Length);
            int parentIndex = numParents - 1;
            for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
            {
                int actualDocId = topDocs.ScoreDocs[i].Doc;
                float actualScore = topDocs.ScoreDocs[i].Score;
                AssertEquals("wrong result set for k=" + k, bestChild[parentIndex], actualDocId);
                AssertEquals("wrong result set for k=" + k, bestScore[parentIndex], actualScore, 0F);
                parentIndex--;
            }
        }
    }

    /// <summary>
    /// When the heap is full (size == k) and a better candidate arrives for a new parent, the
    /// worst-scoring entry must be evicted. Tests the <c>updateTop</c> / overflow path.
    /// </summary>
    public virtual void TestOverflowEvictsLowestScore()
    {
        // k=3, 6 parents → last 3 parents must evict first 3 if their scores are higher
        int topK = 3;
        int numParents = 6;
        int childrenPerParent = 1;
        BitSet parents = ParentBitSet(numParents, childrenPerParent);

        // Scores: first k parents get low scores, next k get high scores
        int[] childIds = BuildChildIds(numParents, childrenPerParent);
        float[] scores = new float[numParents];
        for (int p = 0; p < numParents; p++)
        {
            scores[p] = p < topK ? 0.1F * (p + 1) : 0.9F - 0.1F * (p - topK);
        }

        TopDocs topDocs = CollectAll(topK, parents, childIds, scores);
        AssertEquals(topK, topDocs.ScoreDocs.Length);

        // All returned scores must be >= the lowest score of the high-score group
        float minHighScore = float.MaxValue;
        for (int p = topK; p < numParents; p++)
        {
            minHighScore = Math.Min(minHighScore, scores[p]);
        }

        foreach (var sd in topDocs.ScoreDocs)
        {
            AssertTrue("evicted result has lower score than expected: " + sd.Score, sd.Score >= minHighScore - 1e-6F);
        }
    }
}
