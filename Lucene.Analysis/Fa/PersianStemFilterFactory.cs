namespace Lucene.Analysis.Fa;

/// <summary>
/// Factory for <see cref="PersianStemFilter"/>.
/// </summary>
/// <remarks>
/// <para>Since: 9.2</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class PersianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "persianStem";
    /// <summary>
    /// Creates a new PersianStemFilterFactory
    /// </summary>
    public PersianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PersianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override PersianStemFilter Create(TokenStream input)
    {
        return new PersianStemFilter(input);
    }
}
