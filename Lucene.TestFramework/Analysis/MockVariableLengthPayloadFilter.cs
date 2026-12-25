using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Tests.Analysis;

public sealed class MockVariableLengthPayloadFilter : TokenFilter
{
    private static readonly int Maxlength = 129;
    private readonly IPayloadAttribute payloadAtt;
    private readonly Random random;
    private readonly byte[] bytes = new byte[Maxlength];
    private readonly BytesRef payload;
    public MockVariableLengthPayloadFilter(Random random, TokenStream @in) : base(@in)
    {
        this.random = random;
        this.payload = new BytesRef(bytes);
        payloadAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            random.NextBytes(bytes);
            payload.Length = random.NextInt(Maxlength);
            payloadAtt.SetPayload(payload);
            return true;
        }
        else
        {
            return false;
        }
    }
}
