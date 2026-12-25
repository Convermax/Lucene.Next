namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// <para>
/// Factory for <see cref="FingerprintFilter"/>.
/// </para>
/// <para>
/// The <c>maxOutputTokenSize</c> property is optional and defaults to <c>1024</c>. The <c>separator</c> property is optional and defaults to the space character. See <see cref="FingerprintFilter"/> for an explanation of its use.
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 5.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class FingerprintFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "fingerprint";
    public static readonly string MaxOutputTokenSizeKey = "maxOutputTokenSize";
    public static readonly string SeparatorKey = "separator";
    internal readonly int maxOutputTokenSize;
    internal readonly char separator;
    /// <summary>
    /// Creates a new FingerprintFilterFactory
    /// </summary>
    public FingerprintFilterFactory(Dictionary<string, string> args) : base(args)
    {
        maxOutputTokenSize = GetInt(args, MaxOutputTokenSizeKey, FingerprintFilter.DefaultMaxOutputTokenSize);
        separator = GetChar(args, SeparatorKey, FingerprintFilter.DefaultSeparator);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FingerprintFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new FingerprintFilter(input, maxOutputTokenSize, separator);
    }
}
