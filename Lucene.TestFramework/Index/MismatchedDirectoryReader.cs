using Lucene.Index;

namespace Lucene.Tests.Index;

public class MismatchedDirectoryReader : FilterDirectoryReader
{
    internal class MismatchedSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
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

    public MismatchedDirectoryReader(Lucene.Index.DirectoryReader @in, Random random) : base(@in, new MismatchedSubReaderWrapper(random))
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
