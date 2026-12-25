using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// Adds the <c>OffsetAttribute.StartOffset()</c> and <c>OffsetAttribute.EndOffset()</c> First 4
/// bytes are the start
/// </summary>
public class TokenOffsetPayloadTokenFilter : TokenFilter
{
    private readonly IOffsetAttribute offsetAtt;
    private readonly IPayloadAttribute payAtt;
    public TokenOffsetPayloadTokenFilter(TokenStream input) : base(input)
    {
        offsetAtt = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        payAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            byte[] data = new byte[8];
            PayloadHelper.EncodeInt(offsetAtt.StartOffset(), data, 0);
            PayloadHelper.EncodeInt(offsetAtt.EndOffset(), data, 4);
            BytesRef payload = new BytesRef(data);
            payAtt.SetPayload(payload);
            return true;
        }
        else
        {
            return false;
        }
    }
}
