namespace Lucene.Analysis.Core;

/// <summary>
/// <para>
/// Factory for <see cref="UpperCaseFilter"/>.
/// </para>
/// <code>
/// &lt;fieldType name="text_uppercase" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.UpperCaseFilterFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// <para>
/// <b>NOTE:</b> In Unicode, this transformation may lose information when the upper case
/// character represents more than one lower case character. Use this filter when you require
/// uppercase tokens. Use the <see cref="LowerCaseFilterFactory"/> for general search matching
/// </para>
/// </summary>
/// <remarks>
/// <para>Since: 4.7.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class UpperCaseFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "uppercase";
    /// <summary>
    /// Creates a new UpperCaseFilterFactory
    /// </summary>
    public UpperCaseFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public UpperCaseFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new UpperCaseFilter(input);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
