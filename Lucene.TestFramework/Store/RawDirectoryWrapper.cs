namespace Lucene.Tests.Store;

public sealed class RawDirectoryWrapper : BaseDirectoryWrapper
{
    public RawDirectoryWrapper(Lucene.Store.Directory @delegate) : base(@delegate)
    {
    }

    public override void CopyFrom(Lucene.Store.Directory from, string src, string dest, Lucene.Store.IOContext context)
    {
        @in.CopyFrom(from, src, dest, context);
    }

    public override Lucene.Store.ChecksumIndexInput OpenChecksumInput(string name)
    {
        return @in.OpenChecksumInput(name);
    }
}
