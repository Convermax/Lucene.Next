namespace Lucene.Analysis.Shingle;

/// <summary>
/// <para>
/// Factory for <see cref="FixedShingleFilter"/>
/// </para>
/// <para>
/// Parameters are:
/// </para>
/// <list type="bullet">
/// <item><description>shingleSize - how many tokens should be combined into each shingle (default: 2)</description></item>
/// <item><description>tokenSeparator - how tokens should be joined together in the shingle (default: space)</description></item>
/// <item><description>fillerToken - what should be added in place of stop words (default: _ )</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Since: 7.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class FixedShingleFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "fixedShingle";
    private readonly int shingleSize;
    private readonly string tokenSeparator;
    private readonly string fillerToken;
    public FixedShingleFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.shingleSize = GetInt(args, "shingleSize", 2);
        this.tokenSeparator = Get(args, "tokenSeparator", " ");
        this.fillerToken = Get(args, "fillerToken", "_");
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FixedShingleFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FixedShingleFilter(input, shingleSize, tokenSeparator, fillerToken);
    }
}
