using Lucene.Store;

namespace Lucene.Tests.Store;

public sealed class RawDirectoryWrapper : BaseDirectoryWrapper
{
    public RawDirectoryWrapper(Directory @delegate) : base(@delegate)
    {
    }

    public override void CopyFrom(Directory from, string src, string dest, IOContext context)
    {
        @in.CopyFrom(from, src, dest, context);
    }

    public override ChecksumIndexInput OpenChecksumInput(string name)
    {
        return @in.OpenChecksumInput(name);
    }
}
