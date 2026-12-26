namespace Lucene.Index;

/// <summary>
/// A <see cref="MergeScheduler"/> which never executes any merges. It is also a singleton and can be
/// accessed through <see cref="NoMergeScheduler.Instance"/>. Use it if you want to prevent an <see cref="IndexWriter"/> from ever executing merges, regardless of the <see cref="MergePolicy"/> used. Note that
/// you can achieve the same thing by using <see cref="NoMergePolicy"/>, however with <see cref="NoMergeScheduler"/> you also ensure that no unnecessary code of any <see cref="MergeScheduler"/>
/// implementation is ever executed. Hence it is recommended to use both if you want to disable
/// merges from ever happening.
/// </summary>
public sealed class NoMergeScheduler : MergeScheduler
{
    /// <summary>
    /// The single instance of <see cref="NoMergeScheduler"/>
    /// </summary>
    public static readonly MergeScheduler Instance = new NoMergeScheduler();
    private NoMergeScheduler()
    {
    }

    public override void Dispose()
    {
    }

    public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
    {
    }

    public override Directory WrapForMerge(MergePolicy.OneMerge merge, Directory @in)
    {
        return @in;
    }

    public MergeScheduler Clone()
    {
        return this;
    }

    public override TaskScheduler GetIntraMergeTaskScheduler(MergePolicy.OneMerge merge)
    {
        throw new NotSupportedException("NoMergeScheduler does not support merges");
    }
}
