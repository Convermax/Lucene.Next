using J2N;
using Lucene.Codecs;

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

    public override CompoundDirectory GetCompoundReader(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo si)
    {
        return @delegate.GetCompoundReader(dir, si);
    }

    public override void Write(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from CompoundFormat.write()");
        }

        @delegate.Write(dir, si, context);
    }
}
