namespace Lucene.Analysis.Ro;

/// <summary>
/// <para>
/// Normalizer for Romanian.
/// </para>
/// <para>
/// Cedilla forms are normalized to forms with comma.
/// </para>
/// </summary>
internal class RomanianNormalizer
{
    internal const char CapitalSWithCommaBelow = 'Ș';
    internal const char SmallSWithCommaBelow = 'ș';
    internal const char CapitalTWithCommaBelow = 'Ț';
    internal const char SmallTWithCommaBelow = 'ț';
    internal const char CapitalSWithCedilla = 'Ş';
    internal const char SmallSWithCedilla = 'ş';
    internal const char CapitalTWithCedilla = 'Ţ';
    internal const char SmallTWithCedilla = 'ţ';
    /// <summary>
    /// Normalize an input buffer of Romanian text
    /// </summary>
    /// <param name = "s">input buffer</param>
    /// <param name = "len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    internal virtual int Normalize(char[] s, int len)
    {
        for (int i = 0; i < len; i++)
        {
            switch (s[i])
            {
                case CapitalSWithCedilla:
                    s[i] = CapitalSWithCommaBelow;
                    break;
                case SmallSWithCedilla:
                    s[i] = SmallSWithCommaBelow;
                    break;
                case CapitalTWithCedilla:
                    s[i] = CapitalTWithCommaBelow;
                    break;
                case SmallTWithCedilla:
                    s[i] = SmallTWithCommaBelow;
                    break;
                default:
                    break;
            }
        }

        return len;
    }
}
