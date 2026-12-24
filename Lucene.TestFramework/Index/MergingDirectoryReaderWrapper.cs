using Lucene.Index;

namespace Lucene.Tests.Index;

public sealed class MergingDirectoryReaderWrapper : FilterDirectoryReader
{
    /// <summary>
    /// Wrap the given directory.
    /// </summary>
    public MergingDirectoryReaderWrapper(DirectoryReader @in) : base(@in, new AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper())
    {
    }

    private sealed class AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return new MergingCodecReader((CodecReader)(reader));
        }
    }

    protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
    {
        return new MergingDirectoryReaderWrapper(@in);
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        // doesn't change the content: can delegate
        return @in.GetReaderCacheHelper();
    }
}
