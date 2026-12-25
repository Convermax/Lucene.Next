namespace Lucene.Analysis.Cjk;

/// <summary>
/// Factory for <see cref="CJKWidthCharFilter"/>.
/// </summary>
/// <remarks>@lucene.spi <c>NAME</c></remarks>
public class CJKWidthCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "cjkWidth";
    /// <summary>
    /// Creates a new CJKWidthCharFilterFactory
    /// </summary>
    public CJKWidthCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CJKWidthCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TextReader Create(TextReader input)
    {
        return new CJKWidthCharFilter(input);
    }

    public override TextReader Normalize(TextReader input)
    {
        return Create(input);
    }
}
