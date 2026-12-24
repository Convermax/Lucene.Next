namespace Lucene.Analysis.Cjk;

/// <summary>
/// Factory for <see cref="CJKBigramFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_cjk" class="solr.TextField"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.CJKWidthFilterFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.CJKBigramFilterFactory"
///       han="true" hiragana="true"
///       katakana="true" hangul="true" outputUnigrams="false" /&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.6.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CJKBigramFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "cjkBigram";
    internal readonly int flags;
    internal readonly bool outputUnigrams;
    /// <summary>
    /// Creates a new CJKBigramFilterFactory
    /// </summary>
    public CJKBigramFilterFactory(Dictionary<string, string> args) : base(args)
    {
        int flags = 0;
        if (GetBoolean(args, "han", true))
        {
            flags |= CJKBigramFilter.HAN;
        }

        if (GetBoolean(args, "hiragana", true))
        {
            flags |= CJKBigramFilter.HIRAGANA;
        }

        if (GetBoolean(args, "katakana", true))
        {
            flags |= CJKBigramFilter.KATAKANA;
        }

        if (GetBoolean(args, "hangul", true))
        {
            flags |= CJKBigramFilter.HANGUL;
        }

        this.flags = flags;
        this.outputUnigrams = GetBoolean(args, "outputUnigrams", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CJKBigramFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new CJKBigramFilter(input, flags, outputUnigrams);
    }
}
