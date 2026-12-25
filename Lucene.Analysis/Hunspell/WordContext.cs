namespace Lucene.Analysis.Hunspell;

internal enum WordContext
{
    /// <summary>
    /// non-compound
    /// </summary>
    SimpleWord,
    /// <summary>
    /// The first root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    CompoundBegin,
    /// <summary>
    /// A middle root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    CompoundMiddle,
    /// <summary>
    /// The final root in a word with COMPOUNDFLAG/BEGIN/MIDDLE/END compounding
    /// </summary>
    CompoundEnd,
    /// <summary>
    /// The final root in a word with COMPOUNDRULE compounding. The difference to <see cref="CompoundEnd"/>
    /// is that this context doesn't require COMPOUNDFLAG/COMPOUNDEND flags, but allows ONLYINCOMPOUND.
    /// </summary>
    CompoundRuleEnd
}

internal static class WordContextUtils
{
    public static bool IsCompound(this WordContext c)
    {
        return c != WordContext.SimpleWord;
    }

    public static bool IsAffixAllowedWithoutSpecialPermit(this WordContext c, bool isPrefix)
    {
        if (isPrefix)
        {
            return c == WordContext.CompoundBegin;
        }
        return c == WordContext.CompoundEnd || c == WordContext.CompoundRuleEnd;
    }

    public static char RequiredFlag(this WordContext c, Dictionary dictionary)
    {
        switch (c)
        {
            case WordContext.CompoundBegin:
                return dictionary.compoundBegin;
            case WordContext.CompoundMiddle:
                return dictionary.compoundMiddle;
            case WordContext.CompoundEnd:
                return dictionary.compoundEnd;
            case WordContext.CompoundRuleEnd:
            case WordContext.SimpleWord:
            default:
                return Dictionary.FlagUnset;
        }
    }
}
