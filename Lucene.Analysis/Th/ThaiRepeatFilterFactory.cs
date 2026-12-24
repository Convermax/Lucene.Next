namespace Lucene.Analysis.Th;

/// <summary>
/// Factory for <see cref="ThaiRepeatFilter"/>.
/// </summary>
/// <remarks>@since 10.6.0</remarks>
public class ThaiRepeatFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "thaiRepeat";

    /// <summary>
    /// Creates a new ThaiRepeatFilterFactory
    /// </summary>
    public ThaiRepeatFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ThaiRepeatFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ThaiRepeatFilter(input);
    }
}
