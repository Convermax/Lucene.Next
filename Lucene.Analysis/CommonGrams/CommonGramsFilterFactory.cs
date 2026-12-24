using Lucene.Analysis.En;

namespace Lucene.Analysis.CommonGrams;

public class CommonGramsFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "commonGrams";
    /// <summary>
    /// Creates a new CommonGramsFilterFactory
    /// </summary>
    public CommonGramsFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CommonGramsFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual CharArraySet GetCommonWords()
    {
        return GetWords();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return new CharArraySet(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET, IsIgnoreCase());
    }

    public override TokenFilter Create(TokenStream input)
    {
        CommonGramsFilter commonGrams = new CommonGramsFilter(input, GetWords());
        return commonGrams;
    }
}
