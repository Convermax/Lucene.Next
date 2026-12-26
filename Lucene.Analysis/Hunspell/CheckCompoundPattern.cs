using Lucene.Util;

namespace Lucene.Analysis.Hunspell;

internal class CheckCompoundPattern
{
    private readonly string endChars;
    private readonly string beginChars;
    private readonly string replacement;
    private readonly char[] endFlags;
    private readonly char[] beginFlags;
    private readonly Dictionary dictionary;
    internal CheckCompoundPattern(string unparsed, Dictionary.FlagParsingStrategy strategy, Dictionary dictionary)
    {
        this.dictionary = dictionary;
        string[] parts = unparsed.SplitRegex("\\s+");
        if (parts.Length < 3)
        {
            throw new ArgumentException("Invalid pattern: " + unparsed);
        }

        int flagSep = parts[1].IndexOf('/');
        endChars = flagSep < 0 ? parts[1] : parts[1].Substring(0, flagSep);
        endFlags = flagSep < 0 ? new char[0] : strategy.ParseFlags(parts[1].Substring(flagSep + 1));
        flagSep = parts[2].IndexOf('/');
        beginChars = flagSep < 0 ? parts[2] : parts[2].Substring(0, flagSep);
        beginFlags = flagSep < 0 ? new char[0] : strategy.ParseFlags(parts[2].Substring(flagSep + 1));
        replacement = parts.Length == 3 ? null : parts[3];
    }

    public override string ToString()
    {
        return endChars + " " + beginChars + (replacement == null ? "" : " -> " + replacement);
    }

    internal virtual bool ProhibitsCompounding(CharsRef word, int breakPos, Root<CharsRef> rootBefore, Root<CharsRef> rootAfter)
    {
        if (IsNonAffixedPattern(endChars))
        {
            if (!CharsMatch(word, breakPos - rootBefore.Word.Length, rootBefore.Word.Chars.AsSpan(rootBefore.Word.Offset, rootBefore.Word.Length)))
            {
                return false;
            }
        }
        else if (!CharsMatch(word, breakPos - endChars.Length, endChars))
        {
            return false;
        }

        if (IsNonAffixedPattern(beginChars))
        {
            if (!CharsMatch(word, breakPos, rootAfter.Word.Chars.AsSpan(rootAfter.Word.Offset, rootAfter.Word.Length)))
            {
                return false;
            }
        }
        else if (!CharsMatch(word, breakPos, beginChars))
        {
            return false;
        }

        if (endFlags.Length > 0 && !HasAllFlags(rootBefore, endFlags))
        {
            return false;
        }

        //noinspection RedundantIfStatement
        if (beginFlags.Length > 0 && !HasAllFlags(rootAfter, beginFlags))
        {
            return false;
        }

        return true;
    }

    private static bool IsNonAffixedPattern(string pattern)
    {
        return pattern.Length == 1 && pattern.CharAt(0) == '0';
    }

    private bool HasAllFlags(Root<CharsRef> root, char[] flags)
    {
        foreach (char flag in flags)
        {
            if (!dictionary.HasFlag(root.EntryId, flag))
            {
                return false;
            }
        }

        return true;
    }

    internal virtual CharsRef ExpandReplacement(CharsRef word, int breakPos)
    {
        if (replacement != null && CharsMatch(word, breakPos, replacement))
        {
            return new CharsRef(new string(word.Chars, 0, word.Offset + breakPos) + endChars + beginChars + word.SubSequence(breakPos + replacement.Length, word.Length));
        }

        return null;
    }

    internal virtual int EndLength()
    {
        return endChars.Length;
    }

    private static bool CharsMatch(CharsRef word, int offset, ReadOnlySpan<char> pattern)
    {
        int len = pattern.Length;
        if (word.Length - offset < len || offset < 0 || offset > word.Length)
        {
            return false;
        }

        for (int i = 0; i < len; i++)
        {
            if (word.Chars[word.Offset + offset + i] != pattern[i])
            {
                return false;
            }
        }

        return true;
    }
}
