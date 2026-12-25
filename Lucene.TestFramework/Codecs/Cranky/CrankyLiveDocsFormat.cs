using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyLiveDocsFormat : LiveDocsFormat
{
    internal readonly LiveDocsFormat @delegate;
    internal readonly Random random;
    internal CrankyLiveDocsFormat(LiveDocsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override IBits ReadLiveDocs(Directory dir, SegmentCommitInfo info, IOContext context)
    {
        return @delegate.ReadLiveDocs(dir, info, context);
    }

    public override void WriteLiveDocs(IBits bits, Directory dir, SegmentCommitInfo info, int newDelCount, IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new IOException("Fake IOException from LiveDocsFormat.writeLiveDocs()");
        }

        @delegate.WriteLiveDocs(bits, dir, info, newDelCount, context);
    }

    public override void Files(SegmentCommitInfo info, ICollection<string> files)
    {
        // TODO: is this called only from write? if so we should throw exception!
        @delegate.Files(info, files);
    }
}
