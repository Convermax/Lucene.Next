using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyFieldInfosFormat : FieldInfosFormat
{
    internal readonly FieldInfosFormat @delegate;
    internal readonly Random random;
    internal CrankyFieldInfosFormat(FieldInfosFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override FieldInfos Read(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, IOContext iocontext)
    {
        return @delegate.Read(directory, segmentInfo, segmentSuffix, iocontext);
    }

    public override void Write(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new IOException("Fake IOException from FieldInfosFormat.getFieldInfosWriter()");
        }

        @delegate.Write(directory, segmentInfo, segmentSuffix, infos, context);
    }
}
