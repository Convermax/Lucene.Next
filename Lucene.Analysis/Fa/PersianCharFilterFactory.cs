namespace Lucene.Analysis.Fa;

/// <summary>
/// Factory for <see cref="PersianCharFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_fa" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;charFilter class="solr.PersianCharFilterFactory"/&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class PersianCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "persian";
    /// <summary>
    /// Creates a new PersianCharFilterFactory
    /// </summary>
    public PersianCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PersianCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TextReader Create(TextReader input)
    {
        return new PersianCharFilter(input);
    }

    public override TextReader Normalize(TextReader input)
    {
        return Create(input);
    }
}
