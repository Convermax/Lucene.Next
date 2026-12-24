using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class MockFixedLengthPayloadFilter : TokenFilter
{
    private readonly PayloadAttribute payloadAtt;
    private readonly Random random;
    private readonly byte[] bytes;
    private readonly BytesRef payload;
    public MockFixedLengthPayloadFilter(Random random, TokenStream @in, int length) : base(@in)
    {
        if (length < 0)
        {
            throw new ArgumentException("length must be >= 0");
        }

        this.random = random;
        this.bytes = new byte[length];
        this.payload = new BytesRef(bytes);
        payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            random.NextBytes(bytes);
            payloadAtt.SetPayload(payload);
            return true;
        }
        else
        {
            return false;
        }
    }
}
