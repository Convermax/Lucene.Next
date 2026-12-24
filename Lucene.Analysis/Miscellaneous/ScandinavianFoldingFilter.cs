using Lucene.Analysis.Tokenattributes;
using Lucene.Analysis.Util;

namespace Lucene.Analysis.Miscellaneous;

public sealed class ScandinavianFoldingFilter : TokenFilter
{
    public ScandinavianFoldingFilter(TokenStream input) : base(input)
    {
        charTermAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
    }

    private readonly CharTermAttribute charTermAttribute;
    // Å
    private static readonly char AA = 'Å';
    // å
    private static readonly char aa = 'å';
    // Æ
    private static readonly char AE = 'Æ';
    // æ
    private static readonly char ae = 'æ';
    // Ä
    private static readonly char AE_se = 'Ä';
    // ä
    private static readonly char ae_se = 'ä';
    // Ø
    private static readonly char OE = 'Ø';
    // ø
    private static readonly char oe = 'ø';
    // Ö
    private static readonly char OE_se = 'Ö';
    // ö
    private static readonly char oe_se = 'ö';
    public override bool IncrementToken()
    {
        if (!input.IncrementToken())
        {
            return false;
        }

        char[] buffer = charTermAttribute.Buffer;
        int length = charTermAttribute.Length;
        int i;
        for (i = 0; i < length; i++)
        {
            if (buffer[i] == aa || buffer[i] == ae_se || buffer[i] == ae)
            {
                buffer[i] = 'a';
            }
            else if (buffer[i] == AA || buffer[i] == AE_se || buffer[i] == AE)
            {
                buffer[i] = 'A';
            }
            else if (buffer[i] == oe || buffer[i] == oe_se)
            {
                buffer[i] = 'o';
            }
            else if (buffer[i] == OE || buffer[i] == OE_se)
            {
                buffer[i] = 'O';
            }
            else if (length - 1 > i)
            {
                if ((buffer[i] == 'a' || buffer[i] == 'A') && (buffer[i + 1] == 'a' || buffer[i + 1] == 'A' || buffer[i + 1] == 'e' || buffer[i + 1] == 'E' || buffer[i + 1] == 'o' || buffer[i + 1] == 'O'))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                }
                else if ((buffer[i] == 'o' || buffer[i] == 'O') && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E' || buffer[i + 1] == 'o' || buffer[i + 1] == 'O'))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                }
            }
        }

        charTermAttribute.SetLength(length);
        return true;
    }
}
