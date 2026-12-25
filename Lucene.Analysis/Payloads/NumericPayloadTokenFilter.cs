using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// Assigns a payload to a token based on the <c>Lucene.Analysis.TokenAttributes.TypeAttribute</c>
/// </summary>
public class NumericPayloadTokenFilter : TokenFilter
{
    private readonly string typeMatch;
    private readonly BytesRef thePayload;
    private readonly IPayloadAttribute payloadAtt;
    private readonly ITypeAttribute typeAtt;
    public NumericPayloadTokenFilter(TokenStream input, float payload, string typeMatch) : base(input)
    {
        payloadAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
        typeAtt = AddAttribute<ITypeAttribute>(typeof(ITypeAttribute));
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
