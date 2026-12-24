using J2N;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

public class NumericPayloadTokenFilter : TokenFilter
{
    private readonly string typeMatch;
    private readonly BytesRef thePayload;
    private readonly PayloadAttribute payloadAtt;
    private readonly TypeAttribute typeAtt;
    public NumericPayloadTokenFilter(TokenStream input, float payload, string typeMatch) : base(input)
    {
        payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
        this.typeMatch = Objects.RequireNonNull(typeMatch, "typeMatch");
        // Need to encode the payload
        this.thePayload = new BytesRef(PayloadHelper.EncodeFloat(payload));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            if (typeAtt.Type().Equals(typeMatch))
                payloadAtt.SetPayload(thePayload);
            return true;
        }
        else
        {
            return false;
        }
    }
}
