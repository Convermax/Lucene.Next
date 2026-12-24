using J2N;

namespace Lucene.Index;

public sealed class NoMergeScheduler : MergeScheduler
{
    /// <summary>
    /// The single instance of {@link NoMergeScheduler}
    /// </summary>
    public static readonly MergeScheduler INSTANCE = new NoMergeScheduler();
    private NoMergeScheduler()
    {
    }

    public override void Dispose()
    {
    }

    public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
    {
    }

    public override Lucene.Store.Directory WrapForMerge(Lucene.Index.MergePolicy.OneMerge merge, Lucene.Store.Directory @in)
    {
        return @in;
    }

    public MergeScheduler Clone()
    {
        return this;
    }

    public override Executor GetIntraMergeExecutor(Lucene.Index.MergePolicy.OneMerge merge)
    {
        throw new NotSupportedException("NoMergeScheduler does not support merges");
    }
}
