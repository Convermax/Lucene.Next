using Lucene.Analysis.En;

namespace Lucene.Analysis.Core;

public class StopFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "stop";
    /// <summary>
    /// Creates a new StopFilterFactory
    /// </summary>
    public StopFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public StopFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual CharArraySet GetStopWords()
    {
        return GetWords();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return new CharArraySet(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET, IsIgnoreCase());
    }

    public override TokenStream Create(TokenStream input)
    {
        StopFilter stopFilter = new StopFilter(input, GetWords());
        return stopFilter;
    }
}
