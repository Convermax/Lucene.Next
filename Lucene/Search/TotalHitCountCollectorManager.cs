using System.Collections.Concurrent;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Collector manager based on <see cref="TotalHitCountCollector"/> that allows users to parallelize
/// counting the number of hits, expected to be used mostly wrapped in <see cref="MultiCollectorManager"/>.
/// For cases when this is the only collector manager used, <see cref="IndexSearcher.Count(Query)"/> should
/// be called instead of <see cref="IndexSearcher.Search(Query, int)"/> as the former is
/// faster whenever the count can be returned directly from the index statistics.
/// </summary>
public class TotalHitCountCollectorManager : ICollectorManager<TotalHitCountCollector, int>
{
    private readonly bool hasSegmentPartitions;
    /// <summary>
    /// Creates a new total hit count collector manager, providing the array of leaf slices that search
    /// targets, which can be retrieved via <see cref="IndexSearcher.GetSlices()"/> for the searcher.
    /// </summary>
    /// <param name="leafSlices">the slices that the searcher targets. Used to optimize the collection
    ///     depending on whether segments have been partitioned into partitions or not.</param>
    public TotalHitCountCollectorManager(IndexSearcher.LeafSlice[] leafSlices)
    {
        this.hasSegmentPartitions = HasSegmentPartitions(leafSlices);
    }

    private static bool HasSegmentPartitions(IndexSearcher.LeafSlice[] leafSlices)
    {
        foreach (IndexSearcher.LeafSlice leafSlice in leafSlices)
        {
            foreach (IndexSearcher.LeafReaderContextPartition leafPartition in leafSlice.partitions)
            {
                if (leafPartition.minDocId > 0 || leafPartition.maxDocId < leafPartition.ctx.Reader().MaxDoc())
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Internal state shared across the different collectors that this collector manager creates. This
    /// is necessary to support intra-segment concurrency. We track leaves seen as an argument of
    /// <c>Collector.GetLeafCollector(LeafReaderContext)</c> calls, to ensure correctness: if the
    /// first partition of a segment early terminates, count has been already retrieved for the entire
    /// segment hence subsequent partitions of the same segment should also early terminate without
    /// further incrementing hit count. If the first partition of a segment computes hit counts,
    /// subsequent partitions of the same segment should do the same, to prevent their counts from
    /// being retrieved from <see cref="LRUQueryCache"/> (which returns counts for the entire segment while
    /// we'd need only that of the current leaf partition).
    /// </summary>
    private readonly IDictionary<object, IFuture<bool>> earlyTerminatedMap = new ConcurrentDictionary<object, IFuture<bool>>();
    public virtual TotalHitCountCollector NewCollector()
    {
        if (hasSegmentPartitions)
        {
            return new LeafPartitionAwareTotalHitCountCollector(earlyTerminatedMap);
        }

        return new TotalHitCountCollector();
    }

    public virtual int Reduce(ICollection<TotalHitCountCollector> collectors)
    {
        // Make the same collector manager instance reusable across multiple searches. It isn't a strict
        // requirement but it is generally supported as collector managers normally don't hold state, as
        // opposed to collectors.
        if (Asserts.Enabled && !(hasSegmentPartitions || earlyTerminatedMap.IsEmpty()))
            throw new InvalidOperationException("hasSegmentPartitions||earlyTerminatedMap.IsEmpty()");
        if (hasSegmentPartitions)
        {
            earlyTerminatedMap.Clear();
        }

        int totalHits = 0;
        foreach (TotalHitCountCollector collector in collectors)
        {
            totalHits += collector.GetTotalHits();
        }

        return totalHits;
    }

    private class LeafPartitionAwareTotalHitCountCollector : TotalHitCountCollector
    {
        private readonly IDictionary<object, IFuture<bool>> earlyTerminatedMap;
        internal LeafPartitionAwareTotalHitCountCollector(IDictionary<object, IFuture<bool>> earlyTerminatedMap)
        {
            this.earlyTerminatedMap = earlyTerminatedMap;
        }

        public override ILeafCollector GetLeafCollector(LeafReaderContext context)
        {
            IFuture<bool> earlyTerminated = earlyTerminatedMap.GetValueOrDefaultNullable(context.Id());
            if (earlyTerminated == null)
            {
                CompletableFuture<bool> firstEarlyTerminated = new CompletableFuture<bool>();
                IFuture<bool> previousEarlyTerminated = earlyTerminatedMap.PutIfAbsent(context.Id(), firstEarlyTerminated);
                if (previousEarlyTerminated == null)
                {
                    // first thread for a given leaf gets to decide what the next threads targeting the same
                    // leaf do
                    try
                    {
                        ILeafCollector leafCollector = base.GetLeafCollector(context);
                        firstEarlyTerminated.Complete(false);
                        return leafCollector;
                    }
                    catch (CollectionTerminatedException)
                    {
                        firstEarlyTerminated.Complete(true);
                        throw;
                    }
                }

                earlyTerminated = previousEarlyTerminated;
            }

            try
            {
                if (earlyTerminated.Get())
                {
                    // first partition of the same leaf early terminated, do the same for subsequent ones
                    throw new CollectionTerminatedException();
                }
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                Thread.CurrentThread.Interrupt();
                throw new Util.ThreadInterruptedException(e);
            }
            catch (ExecutionException e)
            {
                throw new Exception(nameof(ExecutionException), e);
            }

            // first partition of the same leaf computed hit counts, do the same for subsequent ones
            return CreateLeafCollector();
        }
    }
}
