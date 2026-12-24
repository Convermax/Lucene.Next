namespace Lucene.Analysis.Ckb;

public class SoraniNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "soraniNormalization";
    /// <summary>
    /// Creates a new SoraniNormalizationFilterFactory
    /// </summary>
    public SoraniNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SoraniNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new SoraniNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
