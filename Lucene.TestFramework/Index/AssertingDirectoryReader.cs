using Lucene.Index;

namespace Lucene.Tests.Index;

public class AssertingDirectoryReader : FilterDirectoryReader
{
    internal class AssertingSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return new AssertingLeafReader(reader);
        }
    }

    public AssertingDirectoryReader(DirectoryReader @in) : base(@in, new AssertingSubReaderWrapper())
    {
    }

    protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
    {
        return new AssertingDirectoryReader(@in);
    }

    public override ICacheHelper GetReaderCacheHelper()
    {
        return @in.GetReaderCacheHelper();
    }
}
