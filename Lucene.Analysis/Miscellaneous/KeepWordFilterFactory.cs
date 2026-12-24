using Lucene.Analysis.En;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="KeepWordFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_keepword" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.KeepWordFilterFactory" words="keepwords.txt" ignoreCase="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class KeepWordFilterFactory : AbstractWordsFileFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keepWord";
    /// <summary>
    /// Creates a new KeepWordFilterFactory
    /// </summary>
    public KeepWordFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeepWordFilterFactory()
    {
        throw DefaultCtorException();
    }

    protected override CharArraySet CreateDefaultWords()
    {
        return null;
    }

    public override TokenStream Create(TokenStream input)
    {
        // if the set is null, it means it was empty
        if (GetWords() == null)
        {
            return input;
        }
        else
        {
            TokenStream filter = new KeepWordFilter(input, GetWords());
            return filter;
        }
    }
}
