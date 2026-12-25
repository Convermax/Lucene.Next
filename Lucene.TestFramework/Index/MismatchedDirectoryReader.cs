using Lucene.Index;

namespace Lucene.Tests.Index;

public class MismatchedDirectoryReader : FilterDirectoryReader
{
    internal class MismatchedSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        internal readonly Random random;
        internal MismatchedSubReaderWrapper(Random random)
        {
            this.random = random;
        }

        public override LeafReader Wrap(LeafReader reader)
        {
            return new MismatchedLeafReader(reader, random);
        }
    }

    public MismatchedDirectoryReader(DirectoryReader @in, Random random) : base(@in, new MismatchedSubReaderWrapper(random))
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
