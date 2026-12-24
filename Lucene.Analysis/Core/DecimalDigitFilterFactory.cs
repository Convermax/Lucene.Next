namespace Lucene.Analysis.Core;

/// <summary>
/// Factory for <see cref="DecimalDigitFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_lwrcase" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.DecimalDigitFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 5.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class DecimalDigitFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "decimalDigit";
    /// <summary>
    /// Creates a new DecimalDigitFilterFactory
    /// </summary>
    public DecimalDigitFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public DecimalDigitFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new DecimalDigitFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
