using Lucene.Analysis.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// This Normalizer does the heavy lifting for a set of Scandinavian normalization filters,
/// normalizing use of the interchangeable Scandinavian characters æÆäÄöÖøØ and folded variants (aa,
/// ao, ae, oe and oo) by transforming them to åÅæÆøØ.
/// </summary>
/// <remarks>
/// <para>Since: 9.0</para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public sealed class ScandinavianNormalizer
{
    /// <summary>
    /// Create the instance, while choosing which foldings to apply. This may differ between Norwegian,
    /// Danish and Swedish.
    /// </summary>
    /// <param name = "foldings">a Set of Foldings to apply (i.e. AE, OE, AA, AO, OO)</param>
    public ScandinavianNormalizer(ISet<Foldings> foldings)
    {
        this.foldings = foldings;
    }

    /// <summary>
    /// List of possible foldings that can be used when configuring the filter
    /// </summary>
    public enum Foldings
    {
        Aa,
        Ao,
        Ae,
        Oe,
        Oo
    }

    private readonly ISet<Foldings> foldings;
    public static readonly ISet<Foldings> AllFoldings = Collections.UnmodifiableSet(EnumSet<Foldings>.AllOf(typeof(Foldings)));
    // Å
    internal static readonly char Aa = 'Å';
    // å
    internal static readonly char aa = 'å';
    // Æ
    internal static readonly char Ae = 'Æ';
    // æ
    internal static readonly char ae = 'æ';
    // Ä
    internal static readonly char AE_se = 'Ä';
    // ä
    internal static readonly char ae_se = 'ä';
    // Ø
    internal static readonly char Oe = 'Ø';
    // ø
    internal static readonly char oe = 'ø';
    // Ö
    internal static readonly char OE_se = 'Ö';
    // ö
    internal static readonly char oe_se = 'ö';
    /// <summary>
    /// Takes the original buffer and length as input. Modifies the buffer in-place and returns new
    /// length
    /// </summary>
    /// <returns>new length</returns>
    public int ProcessToken(char[] buffer, int length)
    {
        int i;
        for (i = 0; i < length; i++)
        {
            if (buffer[i] == ae_se)
            {
                buffer[i] = ae;
            }
            else if (buffer[i] == AE_se)
            {
                buffer[i] = Ae;
            }
            else if (buffer[i] == oe_se)
            {
                buffer[i] = oe;
            }
            else if (buffer[i] == OE_se)
            {
                buffer[i] = Oe;
            }
            else if (length - 1 > i)
            {
                if (buffer[i] == 'a' && (foldings.Contains(Foldings.Aa) && (buffer[i + 1] == 'a' || buffer[i + 1] == 'A') || foldings.Contains(Foldings.Ao) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = aa;
                }
                else if (buffer[i] == 'A' && (foldings.Contains(Foldings.Aa) && (buffer[i + 1] == 'a' || buffer[i + 1] == 'A') || foldings.Contains(Foldings.Ao) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = Aa;
                }
                else if (buffer[i] == 'a' && foldings.Contains(Foldings.Ae) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E'))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = ae;
                }
                else if (buffer[i] == 'A' && foldings.Contains(Foldings.Ae) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E'))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = Ae;
                }
                else if (buffer[i] == 'o' && (foldings.Contains(Foldings.Oe) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E') || foldings.Contains(Foldings.Oo) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = oe;
                }
                else if (buffer[i] == 'O' && (foldings.Contains(Foldings.Oe) && (buffer[i + 1] == 'e' || buffer[i + 1] == 'E') || foldings.Contains(Foldings.Oo) && (buffer[i + 1] == 'o' || buffer[i + 1] == 'O')))
                {
                    length = StemmerUtil.Delete(buffer, i + 1, length);
                    buffer[i] = Oe;
                }
            }
        }

        return length;
    }
}
