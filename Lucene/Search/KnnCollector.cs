using Lucene.Search.Knn;

namespace Lucene.Search;

/// <summary>
/// KnnCollector is a knn collector used for gathering kNN results and providing topDocs from the
/// gathered neighbors
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IKnnCollector
{
    /// <summary>
    /// <para>
    /// If search visits too many documents, the results collector will terminate early. Usually, this
    /// is due to some restricted filter on the document set.
    /// </para>
    /// <para>
    /// When collection is earlyTerminated, the results are not a correct representation of k
    /// nearest neighbors.
    /// </para>
    /// </summary>
    /// <returns>is the current result set marked as incomplete?</returns>
    bool EarlyTerminated { get; }
    /// <summary>
    /// </summary>
    /// <param name = "count">increments the visited vector count, must be greater than 0.</param>
    void IncVisitedCount(int count);
    /// <summary>
    /// </summary>
    /// <returns>the current visited vector count</returns>
    long VisitedCount { get; }
    /// <summary>
    /// </summary>
    /// <returns>the visited vector limit</returns>
    long VisitLimit { get; }
    /// <summary>
    /// </summary>
    /// <returns>the expected number of collected results</returns>
    int K { get; }
    /// <summary>
    /// Collect the provided docId and include in the result set.
    /// </summary>
    /// <param name = "docId">of the vector to collect</param>
    /// <param name = "similarity">its calculated similarity</param>
    /// <returns>true if the vector is collected</returns>
    bool Collect(int docId, float similarity);
    /// <summary>
    /// <para>
    /// This method is utilized during search to ensure only competitive results are explored.
    /// </para>
    /// <para>
    /// Consequently, if this results collector wants to collect `k` results, this should return
    /// <c>float.NegativeInfinity</c> when not full.
    /// </para>
    /// <para>
    /// When full, the minimum score should be returned.
    /// </para>
    /// </summary>
    /// <returns>the current minimum competitive similarity in the collection</returns>
    float MinCompetitiveSimilarity { get; }
    /// <summary>
    /// This drains the collected nearest kNN results and returns them in a new <see cref="GetTopDocs"/>
    /// collection, ordered by score descending. NOTE: This is generally a destructive action and the
    /// collector should not be used after topDocs() is called.
    /// </summary>
    /// <returns>The collected top documents</returns>
    TopDocs GetTopDocs();
    /// <summary>
    /// </summary>
    /// <returns>the search strategy used by this collector, can be null</returns>
    KnnSearchStrategy SearchStrategy { get; }
    /// <summary>
    /// KnnCollector.Decorator is the base class for decorators of KnnCollector objects, which extend
    /// the object with new behaviors.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public abstract class Decorator : IKnnCollector
    {
        protected readonly IKnnCollector collector;
        public Decorator(IKnnCollector collector)
        {
            this.collector = collector;
        }

        public virtual bool EarlyTerminated => collector.EarlyTerminated;

        public virtual void IncVisitedCount(int count)
        {
            collector.IncVisitedCount(count);
        }

        public virtual long VisitedCount => collector.VisitedCount;

        public virtual long VisitLimit => collector.VisitLimit;

        public virtual int K => collector.K;

        public virtual bool Collect(int docId, float similarity)
        {
            return collector.Collect(docId, similarity);
        }

        public virtual float MinCompetitiveSimilarity => collector.MinCompetitiveSimilarity;

        public virtual TopDocs GetTopDocs()
        {
            return collector.GetTopDocs();
        }

        public virtual KnnSearchStrategy SearchStrategy => collector.SearchStrategy;
    }
}
