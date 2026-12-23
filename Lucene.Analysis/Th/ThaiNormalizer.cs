using static Lucene.Analysis.Util.StemmerUtil;

namespace Lucene.Analysis.Th;

/// <summary>
/// Normalizer for Thai.
/// </summary>
public class ThaiNormalizer
{
    /// <summary>
    /// Normalize an input buffer of Thai text.
    /// </summary>
    /// <param name="s">input buffer</param>
    /// <param name="len">length of input buffer</param>
    /// <returns>length of input buffer after normalization</returns>
    public virtual int Normalize(char[] s, int len)
    {
        if (len == 0)
        {
            return 0;
        }

        // Step 1: Remove zero-width characters
        for (int i = 0; i < len; i++)
        {
            if (s[i] == '\u200B' || s[i] == '\u200C')
            {
                len = Delete(s, i, len);
                i--;
            }
        }

        // Remove leading dangling non-base marks at token start
        while (len > 0 && IsDanglingMark(s[0]))
        {
            len = Delete(s, 0, len);
        }

        // Step 2: Handle compositions (Double Sara E -> Sara Ae, Sara Am recomposition, Lakkhangyao)
        for (int i = 0; i < len; i++)
        {
            char c = s[i];

            // Double Sara E -> Sara Ae
            if (c == '\u0E40' && i + 1 < len && s[i + 1] == '\u0E40')
            {
                s[i] = '\u0E41';
                len = Delete(s, i + 1, len);
                continue;
            }

            // Nikhahit (U+0E4D) + optional tone mark + Sara Aa (U+0E32) -> optional tone mark + Sara Am (U+0E33)
            if (c == '\u0E4D')
            {
                if (i + 1 < len && s[i + 1] == '\u0E32')
                {
                    s[i] = '\u0E33';
                    len = Delete(s, i + 1, len);
                    continue;
                }
                else if (i + 2 < len && IsToneMark(s[i + 1]) && s[i + 2] == '\u0E32')
                {
                    // Nikhahit + Tone + Sara Aa -> Tone + Sara Am
                    char tone = s[i + 1];
                    s[i] = tone;
                    s[i + 1] = '\u0E33';
                    len = Delete(s, i + 2, len);
                    continue;
                }
            }

            // Tone mark + Nikhahit + Sara Aa -> Tone + Sara Am
            if (IsToneMark(c) && i + 2 < len && s[i + 1] == '\u0E4D' && s[i + 2] == '\u0E32')
            {
                s[i + 1] = '\u0E33';
                len = Delete(s, i + 2, len);
                continue;
            }

            // Lakkhangyao (U+0E45) -> Sara Aa (U+0E32) unless preceded by Ru (U+0E24) or Lu (U+0E26)
            if (c == '\u0E45')
            {
                if (i == 0 || (s[i - 1] != '\u0E24' && s[i - 1] != '\u0E26'))
                {
                    s[i] = '\u0E32';
                }
            }
        }

        // Step 3: Canonical reordering
        // Standard order: Consonant -> Above/Below Vowel -> Tone mark / Thanthakhat
        // Also: Follow vowel (Sara Aa / Sara Am) + Tone mark -> Tone mark + Follow vowel
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int i = 0; i < len - 1; i++)
            {
                // Tone mark / Thanthakhat followed by Above/Below Vowel
                if (IsToneMarkOrThanthakhat(s[i]) && IsAboveOrBelowVowel(s[i + 1]))
                {
                    char tmp = s[i];
                    s[i] = s[i + 1];
                    s[i + 1] = tmp;
                    changed = true;
                }
                // Follow vowel followed by Tone mark (e.g., Sara Am + Tone -> Tone + Sara Am)
                else if (IsFollowVowel(s[i]) && IsToneMark(s[i + 1]))
                {
                    char tmp = s[i];
                    s[i] = s[i + 1];
                    s[i + 1] = tmp;
                    changed = true;
                }
            }
        }

        // Step 4: Deduplicate repeated vowels, tone marks, and diacritics
        for (int i = 0; i < len - 1; i++)
        {
            // Identical consecutive combining mark or vowel
            if (IsDeduplicable(s[i]) && s[i] == s[i + 1])
            {
                len = Delete(s, i + 1, len);
                i--;
            }
            // If two different consecutive tone marks appear, keep the last one
            else if (IsToneMark(s[i]) && IsToneMark(s[i + 1]))
            {
                len = Delete(s, i, len);
                i--;
            }
        }

        return len;
    }

    private static bool IsToneMark(char c)
    {
        return c >= '\u0E48' && c <= '\u0E4B';
    }

    private static bool IsToneMarkOrThanthakhat(char c)
    {
        return IsToneMark(c) || c == '\u0E4C';
    }

    private static bool IsAboveOrBelowVowel(char c)
    {
        return c == '\u0E31' || (c >= '\u0E34' && c <= '\u0E3A') || c == '\u0E47';
    }

    private static bool IsFollowVowel(char c)
    {
        return c == '\u0E30' || c == '\u0E32' || c == '\u0E33' || c == '\u0E45';
    }

    private static bool IsDanglingMark(char c)
    {
        return IsAboveOrBelowVowel(c) || IsToneMarkOrThanthakhat(c) || c == '\u0E4D' || c == '\u0E4E';
    }

    private static bool IsDeduplicable(char c)
    {
        return (c >= '\u0E30' && c <= '\u0E3A') || c == '\u0E45' || (c >= '\u0E47' && c <= '\u0E4E');
    }
}
