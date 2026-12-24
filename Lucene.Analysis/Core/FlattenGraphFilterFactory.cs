namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for <see cref="FlattenGraphFilter"/>.
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>Since: 6.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class FlattenGraphFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "flattenGraph";
    /// <summary>
    /// Creates a new FlattenGraphFilterFactory
    /// </summary>
    public FlattenGraphFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FlattenGraphFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FlattenGraphFilter(input);
    }
}
