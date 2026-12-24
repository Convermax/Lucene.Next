using Lucene.Analysis.TokenAttributes;
using Lucene.Util;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// <para>
/// Makes the <see cref="TypeAttribute"/> a payload.
/// </para>
/// <para>
/// Encodes the type using <c>string.GetBytes(string)</c> with "UTF-8" as the encoding
/// </para>
/// </summary>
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
