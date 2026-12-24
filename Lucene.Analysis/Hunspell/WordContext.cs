namespace Lucene.Analysis.Hunspell;

internal enum WordContext
{
    /// <summary>
    /// non-compound
    /// </summary>
    SIMPLE_WORD,
    /// <summary>
    /// The first root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    COMPOUND_BEGIN,
    /// <summary>
    /// A middle root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    COMPOUND_MIDDLE,
    /// <summary>
    /// The final root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    COMPOUND_END,
    /// <summary>
    /// The final root in a word with COMPOUNDRULE compounding. The difference to <see cref="COMPOUND_END"/>
    /// is that this context doesn't require COMPOUNDFLAG/COMPOUNDEND flags, but allows ONLYINCOMPOUND.
    /// </summary>
    COMPOUND_RULE_END
}

internal static class WordContextUtils
{
    public static bool IsCompound(this WordContext c)
    {
        return c != WordContext.SIMPLE_WORD;
    }

    public static bool IsAffixAllowedWithoutSpecialPermit(this WordContext c, bool isPrefix)
    {
        if (isPrefix)
        {
            return c == WordContext.COMPOUND_BEGIN;
        }
        return c == WordContext.COMPOUND_END || c == WordContext.COMPOUND_RULE_END;
    }

    public static char RequiredFlag(this WordContext c, Dictionary dictionary)
    {
        switch (c)
        {
            case WordContext.COMPOUND_BEGIN:
                return dictionary.compoundBegin;
            case WordContext.COMPOUND_MIDDLE:
                return dictionary.compoundMiddle;
            case WordContext.COMPOUND_END:
                return dictionary.compoundEnd;
            case WordContext.COMPOUND_RULE_END:
            case WordContext.SIMPLE_WORD:
            default:
                return Dictionary.FLAG_UNSET;
        }
    }
}
