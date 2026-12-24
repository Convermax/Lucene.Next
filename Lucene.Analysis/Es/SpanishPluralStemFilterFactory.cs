namespace Lucene.Analysis.Es;

public class SpanishPluralStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "spanishPluralStem";
    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SpanishPluralStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public SpanishPluralStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    public override TokenStream Create(TokenStream input)
    {
        return new SpanishPluralStemFilter(input);
    }
}
