using J2N;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class MockVariableLengthPayloadFilter : TokenFilter
{
    private static readonly int MAXLENGTH = 129;
    private readonly PayloadAttribute payloadAtt;
    private readonly Random random;
    private readonly byte[] bytes = new byte[MAXLENGTH];
    private readonly BytesRef payload;
    public MockVariableLengthPayloadFilter(Random random, TokenStream @in) : base(@in)
    {
        this.random = random;
        this.payload = new BytesRef(bytes);
        payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            random.NextBytes(bytes);
            payload.length = random.NextInt(MAXLENGTH);
            payloadAtt.SetPayload(payload);
            return true;
        }
        else
        {
            return false;
        }
    }
}
