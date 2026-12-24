namespace Lucene.Analysis.En;

public class EnglishMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "englishMinimalStem";
    /// <summary>
    /// Creates a new EnglishMinimalStemFilterFactory
    /// </summary>
    public EnglishMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public EnglishMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new EnglishMinimalStemFilter(input);
    }
}
