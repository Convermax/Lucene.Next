using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// Iterates the accepted child documents one parent at a time, tracking the best scoring child of
/// each parent. Scoring is delegated to the given <see cref="IVectorScorer"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal class DiversifyingChildrenVectorScorer
{
    private readonly IVectorScorer vectorScorer;
    private readonly DocIdSetIterator vectorIterator;
    private readonly DocIdSetIterator acceptedChildrenIterator;
    private readonly BitSet parentBitSet;
    private int currentParent = -1;
    private int bestChild = -1;
    private float currentScore = float.NegativeInfinity;

    /// <param name="acceptedChildrenIterator">the child documents to score</param>
    /// <param name="parentBitSet">the parent documents</param>
    /// <param name="vectorScorer">scores a child document against the query vector</param>
    internal DiversifyingChildrenVectorScorer(DocIdSetIterator acceptedChildrenIterator, BitSet parentBitSet, IVectorScorer vectorScorer)
    {
        this.acceptedChildrenIterator = acceptedChildrenIterator;
        this.vectorScorer = vectorScorer;
        this.vectorIterator = vectorScorer.GetIterator();
        this.parentBitSet = parentBitSet;
    }

    private int BestChild()
    {
        return bestChild;
    }

    private int NextParent()
    {
        int nextChild = acceptedChildrenIterator.DocID;
        if (nextChild == -1)
        {
            nextChild = acceptedChildrenIterator.NextDoc();
        }

        if (nextChild == DocIdSetIterator.NoMoreDocs)
        {
            currentParent = DocIdSetIterator.NoMoreDocs;
            return currentParent;
        }

        currentScore = float.NegativeInfinity;
        currentParent = parentBitSet.NextSetBit(nextChild);
        do
        {
            vectorIterator.Advance(nextChild);
            float score = vectorScorer.Score();
            if (score > currentScore)
            {
                bestChild = nextChild;
                currentScore = score;
            }
        }
        while ((nextChild = acceptedChildrenIterator.NextDoc()) != DocIdSetIterator.NoMoreDocs && nextChild < currentParent);
        return currentParent;
    }

    private float Score()
    {
        return currentScore;
    }

    /// <summary>
    /// Returns the top <c>k</c> scoring children, at most one per parent document. The results are
    /// marked as a lower bound if the given timeout is met before every parent has been visited. The
    /// accepted children are consumed, so this may be called once per instance.
    /// </summary>
    /// <param name="k">how many children to return</param>
    /// <param name="queryTimeout">the timeout to honour, or null for no timeout</param>
    internal virtual TopDocs Collect(int k, QueryTimeout queryTimeout)
    {
        int queueSize = Math.Min(k, MathUtils.ToIntExact(acceptedChildrenIterator.Cost));
        HitQueue queue = new HitQueue(queueSize, true);
        TotalHitsRelation relation = TotalHitsRelation.EqualTo;
        ScoreDoc topDoc = queue.Top;
        while (NextParent() != DocIdSetIterator.NoMoreDocs)
        {
            // Mark results as partial if timeout is met
            if (queryTimeout != null && queryTimeout())
            {
                relation = TotalHitsRelation.GreaterThanOrEqualTo;
                break;
            }

            float score = Score();
            if (score > topDoc.Score)
            {
                topDoc.Score = score;
                topDoc.Doc = BestChild();
                topDoc = queue.UpdateTop();
            }
        }

        // Remove any remaining sentinel values
        while (queue.Count > 0 && queue.Top.Score < 0)
        {
            queue.Pop();
        }

        ScoreDoc[] topScoreDocs = queue.DrainToArrayHighestFirst(n => new ScoreDoc[n]);

        TotalHits totalHits = new TotalHits(acceptedChildrenIterator.Cost, relation);
        return new TopDocs(totalHits, topScoreDocs);
    }
}
