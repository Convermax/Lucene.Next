using J2N;
using Lucene.Analysis.Tokenattributes;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

public class TypeAsPayloadTokenFilter : TokenFilter
{
    private readonly PayloadAttribute payloadAtt;
    private readonly TypeAttribute typeAtt;
    public TypeAsPayloadTokenFilter(TokenStream input) : base(input)
    {
        payloadAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        typeAtt = AddAttribute<TypeAttribute>(typeof(TypeAttribute));
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            string type = typeAtt.Type();
            if (type != null && !type.IsEmpty())
            {
                payloadAtt.SetPayload(new BytesRef(type));
            }

            return true;
        }
        else
        {
            return false;
        }
    }
}
