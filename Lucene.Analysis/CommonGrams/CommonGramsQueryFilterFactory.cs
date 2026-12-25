namespace Lucene.Analysis.CommonGrams;

/// <summary>
/// Construct <see cref="CommonGramsQueryFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_cmmngrmsqry" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.CommonGramsQueryFilterFactory" words="commongramsquerystopwords.txt" ignoreCase="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class CommonGramsQueryFilterFactory : CommonGramsFilterFactory
{
    public new static readonly string Name = "commonGramsQuery";
    /// <summary>
    /// Creates a new CommonGramsQueryFilterFactory
    /// </summary>
    public CommonGramsQueryFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CommonGramsQueryFilterFactory()
    {
        throw DefaultCtorException();
    }

    /// <summary>
    /// Create a CommonGramsFilter and wrap it with a CommonGramsQueryFilter
    /// </summary>
    public override TokenFilter Create(TokenStream input)
    {
        CommonGramsFilter commonGrams = (CommonGramsFilter)base.Create(input);
        return new CommonGramsQueryFilter(commonGrams);
    }
}
