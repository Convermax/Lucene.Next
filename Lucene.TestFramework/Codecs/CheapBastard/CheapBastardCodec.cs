using Lucene.Codecs;
using Lucene.Tests.Util;

namespace Lucene.Tests.Codecs.CheapBastard;

public class CheapBastardCodec : FilterCodec
{
    private readonly PostingsFormat postings = TestUtil.GetDefaultPostingsFormat(100, 200);
    public CheapBastardCodec() : base("CheapBastard", TestUtil.GetDefaultCodec())
    {
    }

    public override PostingsFormat PostingsFormat()
    {
        return postings;
    }
}
