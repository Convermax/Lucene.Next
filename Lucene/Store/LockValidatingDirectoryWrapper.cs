namespace Lucene.Store;

/// <summary>
/// This class makes a best-effort check that a provided <see cref="Lock"/> is valid before any destructive
/// filesystem operation.
/// </summary>
public sealed class LockValidatingDirectoryWrapper : FilterDirectory
{
    private readonly Lock writeLock;
    public LockValidatingDirectoryWrapper(Directory @in, Lock writeLock) : base(@in)
    {
        this.writeLock = writeLock;
    }

    public override void DeleteFile(string name)
    {
        writeLock.EnsureValid();
        @in.DeleteFile(name);
    }

    public override IndexOutput CreateOutput(string name, IOContext context)
    {
        writeLock.EnsureValid();
        return @in.CreateOutput(name, context);
    }

    public override void CopyFrom(Directory from, string src, string dest, IOContext context)
    {
        writeLock.EnsureValid();
        @in.CopyFrom(from, src, dest, context);
    }

    public override void Rename(string source, string dest)
    {
        writeLock.EnsureValid();
        @in.Rename(source, dest);
    }

    public override void SyncMetaData()
    {
        writeLock.EnsureValid();
        @in.SyncMetaData();
    }

    public override void Sync(ICollection<string> names)
    {
        writeLock.EnsureValid();
        @in.Sync(names);
    }
}
