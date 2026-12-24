namespace Lucene.Analysis.Es;

public class SpanishLightStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "spanishLightStem";
    /// <summary>
    /// Creates a new SpanishLightStemFilterFactory
    /// </summary>
    public SpanishLightStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SpanishLightStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new SpanishLightStemFilter(input);
    }
}
