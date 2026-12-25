namespace Lucene.Analysis.No;

/// <summary>
/// Factory for <see cref="NorwegianNormalizationFilter"/>.
/// </summary>
/// <remarks>@lucene.spi <c>NAME</c></remarks>
public class NorwegianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "norwegianNormalization";
    public NorwegianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NorwegianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override NorwegianNormalizationFilter Create(TokenStream input)
    {
        return new NorwegianNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
