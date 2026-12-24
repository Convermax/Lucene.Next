using Lucene.Analysis.En;

namespace Lucene.Analysis.CommonGrams;

/// <summary>
/// Constructs a <see cref="CommonGramsFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_cmmngrms" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.CommonGramsFilterFactory" words="commongramsstopwords.txt" ignoreCase="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CommonGramsFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "commonGrams";
    /// <summary>
    /// Creates a new CommonGramsFilterFactory
    /// </summary>
    public CommonGramsFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CommonGramsFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual CharArraySet GetCommonWords()
    {
        return GetWords();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return new CharArraySet(EnglishAnalyzer.ENGLISH_STOP_WORDS_SET, IsIgnoreCase());
    }

    public override TokenFilter Create(TokenStream input)
    {
        CommonGramsFilter commonGrams = new CommonGramsFilter(input, GetWords());
        return commonGrams;
    }
}
