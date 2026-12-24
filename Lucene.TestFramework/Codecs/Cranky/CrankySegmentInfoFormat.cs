using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankySegmentInfoFormat : SegmentInfoFormat
{
    internal readonly SegmentInfoFormat @delegate;
    internal readonly Random random;
    internal CrankySegmentInfoFormat(SegmentInfoFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override SegmentInfo Read(Directory directory, string segmentName, byte[] segmentID, IOContext context)
    {
        return @delegate.Read(directory, segmentName, segmentID, context);
    }

    public override void Write(Directory dir, SegmentInfo info, IOContext ioContext)
    {
        if (random.NextInt(100) == 0)
        {
            throw new IOException("Fake IOException from SegmentInfoFormat.write()");
        }

        @delegate.Write(dir, info, ioContext);
    }
}
