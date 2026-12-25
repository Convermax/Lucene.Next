using Lucene.Analysis.TokenAttributes;

namespace Lucene.Analysis.Payloads;

/// <summary>
/// <para>
/// Characters before the delimiter are the "token", those after are the payload.
/// </para>
/// <para>
/// For example, if the delimiter is '|', then for the string "foo|bar", foo is the token and
/// "bar" is a payload.
/// </para>
/// <para>
/// Note, you can also include a <c>Lucene.Analysis.Payloads.PayloadEncoder</c> to
/// convert the payload in an appropriate way (from characters to bytes).
/// </para>
/// <para>
/// Note make sure your Tokenizer doesn't split on the delimiter, or this won't work
/// </para>
/// </summary>
/// <seealso cref="IPayloadEncoder"/>
public sealed class DelimitedPayloadTokenFilter : TokenFilter
{
    public static readonly char DEFAULT_DELIMITER = '|';
    private readonly char delimiter;
    private readonly ICharTermAttribute termAtt;
    private readonly IPayloadAttribute payAtt;
    private readonly IPayloadEncoder encoder;
    public DelimitedPayloadTokenFilter(TokenStream input, char delimiter, IPayloadEncoder encoder) : base(input)
    {
        termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        payAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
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
                    payAtt.SetPayload(encoder.Encode(buffer, i + 1, length - (i + 1)));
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
