using static Lucene.Analysis.Hunspell.Dictionary;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// An object representing the analysis result of a simple (non-compound) word
/// </summary>
public sealed class AffixedWord
{
    private readonly string word;
    private readonly DictEntry entry;
    private readonly IList<Affix> prefixes;
    private readonly IList<Affix> suffixes;
    internal AffixedWord(string word, DictEntry entry, IList<Affix> prefixes, IList<Affix> suffixes)
    {
        this.word = word;
        this.entry = entry;
        this.prefixes = Collections.UnmodifiableList(prefixes);
        this.suffixes = Collections.UnmodifiableList(suffixes);
    }

    /// <summary>
    /// </summary>
    /// <returns>the word being analyzed</returns>
    public string GetWord()
    {
        return word;
    }

    /// <summary>
    /// </summary>
    /// <returns>the dictionary entry for the stem in this analysis</returns>
    public DictEntry GetDictEntry()
    {
        return entry;
    }

    /// <summary>
    /// </summary>
    /// <returns>the list of prefixes applied to the stem, at most two, outermost first</returns>
    public IList<Affix> GetPrefixes()
    {
        return prefixes;
    }

    /// <summary>
    /// </summary>
    /// <returns>the list of suffixes applied to the stem, at most two, outermost first</returns>
    public IList<Affix> GetSuffixes()
    {
        return suffixes;
    }

    public override bool Equals(object o)
    {
        if (this == o)
            return true;
        if (!(o is AffixedWord that))
            return false;
        return word.Equals(that.word) && entry.Equals(that.entry) && Objects.Equals(prefixes, that.prefixes) && Objects.Equals(suffixes, that.suffixes);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(word, entry?.GetHashCode() ?? 0, prefixes is null ? 0 : Objects.Hash(prefixes.Select(v => v?.GetHashCode() ?? 0)), suffixes is null ? 0 : Objects.Hash(suffixes.Select(v => v?.GetHashCode() ?? 0)));
    }

    public override string ToString()
    {
        return "AffixedWord[" + ("word=" + word + ", ") + ("entry=" + entry + ", ") + ("prefixes=" + JavaText.Format(prefixes) + ", ") + ("suffixes=" + JavaText.Format(suffixes)) + "]";
    }

    /// <summary>
    /// An object representing a prefix or a suffix applied to a word stem
    /// </summary>
    public sealed class Affix
    {
        internal readonly int affixId;
        private readonly string presentableFlag;
        internal Affix(Dictionary dictionary, int affixId)
        {
            this.affixId = affixId;
            char encodedFlag = dictionary.AffixData(affixId, AFFIX_FLAG);
            presentableFlag = dictionary.flagParsingStrategy.PrintFlag(encodedFlag);
        }

        /// <summary>
        /// </summary>
        /// <returns>the corresponding affix flag as it appears in the *.aff file. Depending on the
        ///     format, it could be a Unicode character, two ASCII characters, or an integer in decimal
        ///     form</returns>
        public string GetFlag()
        {
            return presentableFlag;
        }

        public override bool Equals(object o)
        {
            return this == o || o is Affix a && affixId == a.affixId;
        }

        public override int GetHashCode()
        {
            return affixId;
        }

        public override string ToString()
        {
            return presentableFlag + "(id=" + affixId + ")";
        }
    }
}
