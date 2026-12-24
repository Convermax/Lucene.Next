using Lucene.Index;

namespace Lucene.Tests.Index;

public sealed class MergingDirectoryReaderWrapper : FilterDirectoryReader
{
    /// <summary>
    /// Wrap the given directory.
    /// </summary>
    public MergingDirectoryReaderWrapper(Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper())
    {
    }

    private sealed class AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return new MergingCodecReader((CodecReader)(reader));
        }
    }

    protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
    {
        return new MergingDirectoryReaderWrapper(@in);
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        // doesn't change the content: can delegate
        return @in.GetReaderCacheHelper();
    }
}
