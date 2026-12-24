namespace Lucene.Store;

public sealed class LockValidatingDirectoryWrapper : FilterDirectory
{
    private readonly Lucene.Store.Lock writeLock;
    public LockValidatingDirectoryWrapper(Lucene.Store.Directory @in, Lucene.Store.Lock writeLock) : base(@in)
    {
        this.writeLock = writeLock;
    }

    public override void DeleteFile(string name)
    {
        writeLock.EnsureValid();
        @in.DeleteFile(name);
    }

    public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
    {
        writeLock.EnsureValid();
        return @in.CreateOutput(name, context);
    }

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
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
