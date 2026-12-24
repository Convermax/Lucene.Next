using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;

namespace Lucene.Tests.Codecs.Cranky;

internal class CrankyCompoundFormat : CompoundFormat
{
    internal CompoundFormat @delegate;
    internal Random random;
    internal CrankyCompoundFormat(CompoundFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override CompoundDirectory GetCompoundReader(Directory dir, SegmentInfo si)
    {
        return @delegate.GetCompoundReader(dir, si);
    }

    public override void Write(Directory dir, SegmentInfo si, IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new IOException("Fake IOException from CompoundFormat.write()");
        }

        @delegate.Write(dir, si, context);
    }
}
