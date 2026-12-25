namespace Lucene.Analysis.Ro;

/// <summary>
/// Factory for <see cref="RomanianNormalizationFilter"/>.
/// </summary>
/// <remarks>@lucene.spi <c>NAME</c></remarks>
public class RomanianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "romanianNormalization";
    public RomanianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public RomanianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override RomanianNormalizationFilter Create(TokenStream input)
    {
        return new RomanianNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
