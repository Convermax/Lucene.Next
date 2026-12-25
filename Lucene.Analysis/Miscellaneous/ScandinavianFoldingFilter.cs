using Lucene.Analysis.TokenAttributes;
using Lucene.Analysis.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// This filter folds Scandinavian characters åÅäæÄÆ-&gt;a and öÖøØ-&gt;o. It also discriminate
/// against use of double vowels aa, ae, ao, oe and oo, leaving just the first one.
/// </para>
/// <para>
/// It's a semantically more destructive solution than <see cref="ScandinavianNormalizationFilter"/> but
/// can in addition help with matching raksmorgas as räksmörgås.
/// </para>
/// <para>
/// blåbærsyltetøj == blåbärsyltetöj == blaabaarsyltetoej == blabarsyltetoj räksmörgås ==
/// ræksmørgås == ræksmörgaos == raeksmoergaas == raksmorgas
/// </para>
/// <para>
/// Background: Swedish åäö are in fact the same letters as Norwegian and Danish åæø and thus
/// interchangeable when used between these languages. They are however folded differently when
/// people type them on a keyboard lacking these characters.
/// </para>
/// <para>
/// In that situation almost all Swedish people use a, a, o instead of å, ä, ö.
/// </para>
/// <para>
/// Norwegians and Danes on the other hand usually type aa, ae and oe instead of å, æ and ø. Some
/// do however use a, a, o, oo, ao and sometimes permutations of everything above.
/// </para>
/// <para>
/// This filter solves that mismatch problem, but might also cause new.
/// </para>
/// </summary>
/// <seealso cref="ScandinavianNormalizationFilter"/>
public sealed class ScandinavianFoldingFilter : TokenFilter
{
    public ScandinavianFoldingFilter(TokenStream input) : base(input)
    {
        charTermAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
    }

    private readonly ICharTermAttribute charTermAttribute;
    // Å
    private static readonly char Aa = 'Å';
    // å
    private static readonly char aa = 'å';
    // Æ
    private static readonly char Ae = 'Æ';
    // æ
    private static readonly char ae = 'æ';
    // Ä
    private static readonly char AE_se = 'Ä';
    // ä
    private static readonly char ae_se = 'ä';
    // Ø
    private static readonly char Oe = 'Ø';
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
            else if (buffer[i] == Aa || buffer[i] == AE_se || buffer[i] == Ae)
            {
                buffer[i] = 'A';
            }
            else if (buffer[i] == oe || buffer[i] == oe_se)
            {
                buffer[i] = 'o';
            }
            else if (buffer[i] == Oe || buffer[i] == OE_se)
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
