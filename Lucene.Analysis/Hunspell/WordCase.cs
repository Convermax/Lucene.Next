namespace Lucene.Analysis.Hunspell;

/// <summary>
/// Case pattern of a word.
/// </summary>
public enum WordCase
{
    /// <summary>
    /// e.g. WORD
    /// </summary>
    Upper,
    /// <summary>
    /// e.g. Word
    /// </summary>
    Title,
    /// <summary>
    /// e.g. word
    /// </summary>
    Lower,
    /// <summary>
    /// e.g. WoRd or wOrd
    /// </summary>
    Mixed,
    /// <summary>
    /// e.g "-" or "/" or "42"
    /// </summary>
    Neutral
}

public static class WordCaseUtils
{
    internal static WordCase CaseOf(char[] word, int length)
    {
        CharCase startCase = ToCharCase(word[0]);
        bool seenUpper = false;
        bool seenLower = false;
        for (int i = 1; i < length; i++)
        {
            char c = word[i];
            if (!seenUpper && Char.IsUpper(c))
            {
                seenUpper = true;
            }
            else if (!seenLower && ToCharCase(c) == CharCase.Lower)
            {
                seenLower = true;
            }
            if (seenUpper && seenLower)
                break;
        }
        return Get(startCase, seenUpper, seenLower);
    }

    private static WordCase Get(CharCase startCase, bool seenUpper, bool seenLower)
    {
        if (seenLower && seenUpper)
            return WordCase.Mixed;
        switch (startCase)
        {
            case CharCase.Lower:
                return seenUpper ? WordCase.Mixed : WordCase.Lower;
            case CharCase.Upper:
                return !seenLower ? WordCase.Upper : WordCase.Title;
            case CharCase.Neutral:
            default:
                return seenLower ? WordCase.Lower : seenUpper ? WordCase.Upper : WordCase.Neutral;
        }
    }

    internal static WordCase CaseOf(ICharSequence word)
    {
        return CaseOf(word, word.Length);
    }

    internal static WordCase CaseOf(string word)
    {
        return CaseOf(word.AsCharSequence(), word.Length);
    }

    internal static WordCase CaseOf(ICharSequence word, int length)
    {
        CharCase startCase = ToCharCase(word.CharAt(0));
        bool seenUpper = false;
        bool seenLower = false;
        for (int i = 1; i < length; i++)
        {
            char c = word.CharAt(i);
            if (!seenUpper && Char.IsUpper(c))
            {
                seenUpper = true;
            }
            else if (!seenLower && ToCharCase(c) == CharCase.Lower)
            {
                seenLower = true;
            }
            if (seenUpper && seenLower)
                break;
        }
        return Get(startCase, seenUpper, seenLower);
    }

    private static CharCase ToCharCase(char c)
    {
        if (Char.IsUpper(c))
        {
            return CharCase.Upper;
        }
        if (Character.IsLower(c) && CharUtils.ToUpper(c) != c)
        {
            return CharCase.Lower;
        }
        return CharCase.Neutral;
    }

    private enum CharCase
    {
        Upper, Lower, Neutral
    }
}
