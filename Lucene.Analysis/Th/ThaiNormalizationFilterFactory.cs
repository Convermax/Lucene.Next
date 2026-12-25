namespace Lucene.Analysis.Th;

/// <summary>
/// Factory for <see cref="ThaiNormalizationFilter"/>.
/// </summary>
/// <remarks>Since: 10.6.0</remarks>
public class ThaiNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "thaiNormalization";

    /// <summary>
    /// Creates a new ThaiNormalizationFilterFactory
    /// </summary>
    public ThaiNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ThaiNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ThaiNormalizationFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
