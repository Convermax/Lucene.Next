namespace Lucene.Store;

/// <summary>
/// Directory implementation that delegates calls to another directory. This class can be used to add
/// limitations on top of an existing <see cref="Directory"/> implementation such as <see cref="NRTCachingDirectory"/> or to add additional sanity checks for tests. However, if you plan to write
/// your own <see cref="Directory"/> implementation, you should consider extending directly <see cref="Directory"/> or <see cref="BaseDirectory"/> rather than try to reuse functionality of existing <see cref="Directory"/>s by extending this class.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class FilterDirectory : Directory
{
    /// <summary>
    /// Get the wrapped instance by <c>dir</c> as long as this reader is an instance of <see cref="FilterDirectory"/>.
    /// </summary>
    public static Directory Unwrap(Directory dir)
    {
        while (dir is FilterDirectory fd)
        {
            dir = fd.@in;
        }

        return dir;
    }

    protected readonly Directory @in;
    /// <summary>
    /// Sole constructor, typically called from sub-classes.
    /// </summary>
    protected FilterDirectory(Directory @in)
    {
        this.@in = @in;
    }

    /// <summary>
    /// Return the wrapped <see cref="Directory"/>.
    /// </summary>
    public Directory GetDelegate()
    {
        return @in;
    }

    public override string[] ListAll()
    {
        return @in.ListAll();
    }

    public override void DeleteFile(string name)
    {
        @in.DeleteFile(name);
    }

    public override long FileLength(string name)
    {
        return @in.FileLength(name);
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        return @in.CreateOutput(name, context);
    }

    public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
    {
        return @in.CreateTempOutput(prefix, suffix, context);
    }

    public override void Sync(ICollection<string> names)
    {
        @in.Sync(names);
    }

    public override void Rename(string source, string dest)
    {
        @in.Rename(source, dest);
    }

    public override void SyncMetaData()
    {
        @in.SyncMetaData();
    }

    public override IndexInput OpenInput(string name, IOContext context)
    {
        return @in.OpenInput(name, context);
    }

    public override Lock ObtainLock(string name)
    {
        return @in.ObtainLock(name);
    }

    public override void Dispose()
    {
        @in.Dispose();
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @in.ToString() + ")";
    }

    /// <summary>
    /// Not delegated to <c>In</c>: routes through <see cref="CreateOutput"/> so per-file bookkeeping
    /// there covers copied files too. Subclasses that don't override <see cref="CreateOutput"/> and want an
    /// optimized copy (e.g. <c>HardlinkCopyDirectoryWrapper</c>) may override to delegate: <c>in.copyFrom(from, src, dest, context)</c>.
    /// </summary>
    public override void CopyFrom(Directory from, string src, string dest, IOContext context)
    {
        CopyThroughCreateOutput(from, src, dest, context);
    }

    public override ISet<string> GetPendingDeletions()
    {
        return @in.GetPendingDeletions();
    }

    protected internal override void EnsureOpen()
    {
        @in.EnsureOpen();
    }
}
