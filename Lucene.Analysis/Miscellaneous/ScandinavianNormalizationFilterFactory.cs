namespace Lucene.Analysis.Miscellaneous;

public class ScandinavianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "scandinavianNormalization";
    public ScandinavianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ScandinavianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ScandinavianNormalizationFilter Create(TokenStream input)
    {
        return new ScandinavianNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
