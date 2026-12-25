namespace Lucene.Index;

/// <summary>
/// A <see cref="MergeScheduler"/> that simply does each merge sequentially, using the current thread.
/// </summary>
public class SerialMergeScheduler : MergeScheduler
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SerialMergeScheduler()
    {
    }

    /// <summary>
    /// Just do the merges in sequence. We do this "synchronized" so that even if the application is
    /// using multiple threads, only one merge may run at a time.
    /// </summary>
    public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
    {
        lock (this)
        {
            while (true)
            {
                MergePolicy.OneMerge merge = mergeSource.GetNextMerge();
                if (merge == null)
                {
                    break;
                }

                mergeSource.Merge(merge);
            }
        }
    }

    public override void Dispose()
    {
    }
}
