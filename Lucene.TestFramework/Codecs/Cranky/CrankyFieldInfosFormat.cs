using J2N;
using Lucene.Codecs;
using Lucene.Index;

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

    public override FieldInfos Read(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, Lucene.Store.IOContext iocontext)
    {
        return @delegate.Read(directory, segmentInfo, segmentSuffix, iocontext);
    }

    public override void Write(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from FieldInfosFormat.getFieldInfosWriter()");
        }

        @delegate.Write(directory, segmentInfo, segmentSuffix, infos, context);
    }
}
