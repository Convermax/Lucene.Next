using Lucene.Index;

namespace Lucene.Tests.Index;

public sealed class MergingDirectoryReaderWrapper : FilterDirectoryReader
{
    /// <summary>
    /// Wrap the given directory.
    /// </summary>
    public MergingDirectoryReaderWrapper(DirectoryReader @in) : base(@in, new AnonymousSubReaderWrapper())
    {
    }

    private sealed class AnonymousSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            return new MergingCodecReader((CodecReader)reader);
        }
    }

    protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
    {
        return new MergingDirectoryReaderWrapper(@in);
    }

    public override ICacheHelper ReaderCacheHelper
    {
        get
        {
            // doesn't change the content: can delegate
            return @in.ReaderCacheHelper;
        }
    }
}
