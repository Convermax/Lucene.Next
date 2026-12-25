using static Lucene.Analysis.No.NorwegianLightStemmer;

namespace Lucene.Analysis.No;

/// <summary>
/// Factory for <see cref="NorwegianMinimalStemFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_svlgtstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.NorwegianMinimalStemFilterFactory" variant="nb"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.6.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class NorwegianMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "norwegianMinimalStem";
    private readonly int flags;
    /// <summary>
    /// Creates a new NorwegianMinimalStemFilterFactory
    /// </summary>
    public NorwegianMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        string variant = Get(args, "variant");
        if (variant == null || "nb".Equals(variant))
        {
            flags = Bokmaal;
        }
        else if ("nn".Equals(variant))
        {
            flags = Nynorsk;
        }
        else if ("no".Equals(variant))
        {
            flags = Bokmaal | Nynorsk;
        }
        else
        {
            throw new ArgumentException("invalid variant: " + variant);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NorwegianMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new NorwegianMinimalStemFilter(input, flags);
    }
}
