using J2N;
using Lucene.Analysis.Tokenattributes;

namespace Lucene.Analysis.Payloads;

public sealed class DelimitedPayloadTokenFilter : TokenFilter
{
    public static readonly char DEFAULT_DELIMITER = '|';
    private readonly char delimiter;
    private readonly CharTermAttribute termAtt;
    private readonly PayloadAttribute payAtt;
    private readonly PayloadEncoder encoder;
    public DelimitedPayloadTokenFilter(TokenStream input, char delimiter, PayloadEncoder encoder) : base(input)
    {
        termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
        payAtt = AddAttribute<PayloadAttribute>(typeof(PayloadAttribute));
        this.delimiter = delimiter;
        this.encoder = Objects.RequireNonNull(encoder, "encoder");
    }

    public override bool IncrementToken()
    {
        if (input.IncrementToken())
        {
            char[] buffer = termAtt.Buffer;
            int length = termAtt.Length;
            for (int i = 0; i < length; i++)
            {
                if (buffer[i] == delimiter)
                {
                    payAtt.SetPayload(encoder.Encode(buffer, i + 1, (length - (i + 1))));
                    // simply set a new length
                    termAtt.SetLength(i);
                    return true;
                }
            }

            // we have not seen the delimiter
            payAtt.SetPayload(null);
            return true;
        }
        else
        {
            return false;
        }
    }
}
