namespace Lucene.Analysis.Miscellaneous;

public class HyphenatedWordsFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "hyphenatedWords";
    /// <summary>
    /// Creates a new HyphenatedWordsFilterFactory
    /// </summary>
    public HyphenatedWordsFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HyphenatedWordsFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override HyphenatedWordsFilter Create(TokenStream input)
    {
        return new HyphenatedWordsFilter(input);
    }
}
