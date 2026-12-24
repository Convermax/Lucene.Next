using Lucene.Index;

namespace Lucene.Tests.Index;

public class AssertingDirectoryReader : FilterDirectoryReader
{
    internal class AssertingSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return new AssertingLeafReader(reader);
        }
    }

    public AssertingDirectoryReader(Lucene.Index.DirectoryReader @in) : base(@in, new AssertingSubReaderWrapper())
    {
    }

    protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
    {
        return new AssertingDirectoryReader(@in);
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }
}
