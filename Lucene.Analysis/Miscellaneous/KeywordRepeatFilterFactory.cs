namespace Lucene.Analysis.Miscellaneous;

public sealed class KeywordRepeatFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keywordRepeat";
    /// <summary>
    /// Creates a new KeywordRepeatFilterFactory
    /// </summary>
    public KeywordRepeatFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeywordRepeatFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new KeywordRepeatFilter(input);
    }
}
