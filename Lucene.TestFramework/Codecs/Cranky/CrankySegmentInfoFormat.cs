using J2N;
using Lucene.Codecs;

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

    public override Lucene.Index.SegmentInfo Read(Lucene.Store.Directory directory, string segmentName, byte[] segmentID, Lucene.Store.IOContext context)
    {
        return @delegate.Read(directory, segmentName, segmentID, context);
    }

    public override void Write(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo info, Lucene.Store.IOContext ioContext)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from SegmentInfoFormat.write()");
        }

        @delegate.Write(dir, info, ioContext);
    }
}
