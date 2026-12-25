using Lucene.Analysis.Compound.Hyphenation;
using Lucene.Util;

namespace Lucene.Analysis.Compound;

/// <summary>
/// <para>
/// Factory for <see cref="HyphenationCompoundWordTokenFilter"/>.
/// </para>
/// <para>
/// This factory accepts the following parameters:
/// </para>
/// <list type="bullet">
/// <item><description><c>hyphenator</c> (mandatory): path to the FOP xml hyphenation pattern. See <see href="http://offo.sourceforge.net/hyphenation/">http://offo.sourceforge.net/hyphenation/</see>.</description></item>
/// <item><description><c>encoding</c> (optional): encoding of the xml hyphenation file. defaults to UTF-8.</description></item>
/// <item><description><c>dictionary</c> (optional): dictionary of words. defaults to no dictionary.</description></item>
/// <item><description><c>minWordSize</c> (optional): minimal word length that gets decomposed. defaults to
///       5.</description></item>
/// <item><description><c>minSubwordSize</c> (optional): minimum length of subwords. defaults to 2.</description></item>
/// <item><description><c>maxSubwordSize</c> (optional): maximum length of subwords. defaults to 15.</description></item>
/// <item><description><c>onlyLongestMatch</c> (optional): if true, adds only the longest matching subword
///       to the stream. defaults to false.</description></item>
/// </list>
/// <para>
/// <br/>
/// </para>
/// <code>
/// &lt;fieldType name="text_hyphncomp" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.HyphenationCompoundWordTokenFilterFactory" hyphenator="hyphenator.xml" encoding="UTF-8"
///         dictionary="dictionary.txt" minWordSize="5" minSubwordSize="2" maxSubwordSize="15" onlyLongestMatch="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="HyphenationCompoundWordTokenFilter"/>
public class HyphenationCompoundWordTokenFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "hyphenationCompoundWord";
    private CharArraySet dictionary;
    private HyphenationTree hyphenator;
    private readonly string dictFile;
    private readonly string hypFile;
    private readonly string encoding;
    private readonly int minWordSize;
    private readonly int minSubwordSize;
    private readonly int maxSubwordSize;
    private readonly bool onlyLongestMatch;
    private readonly bool noSubMatches;
    private readonly bool noOverlappingMatches;
    /// <summary>
    /// Creates a new HyphenationCompoundWordTokenFilterFactory
    /// </summary>
    public HyphenationCompoundWordTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictFile = Get(args, "dictionary");
        encoding = Get(args, "encoding");
        hypFile = Require(args, "hyphenator");
        minWordSize = GetInt(args, "minWordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_WORD_SIZE);
        minSubwordSize = GetInt(args, "minSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MIN_SUBWORD_SIZE);
        maxSubwordSize = GetInt(args, "maxSubwordSize", CompoundWordTokenFilterBase.DEFAULT_MAX_SUBWORD_SIZE);
        onlyLongestMatch = GetBoolean(args, "onlyLongestMatch", false);
        noSubMatches = GetBoolean(args, "noSubMatches", false);
        noOverlappingMatches = GetBoolean(args, "noOverlappingMatches", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HyphenationCompoundWordTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        Stream stream = null;
        try
        {
            if (dictFile != null)
                dictionary = GetWordSet(loader, dictFile, false);
            // TODO: Broken, because we cannot resolve real system id
            // ResourceLoader should also supply method like ClassLoader to get resource URL
            stream = loader.OpenResource(hypFile);
            InputSource @is = new InputSource(stream);
            // if it's null let xml parser decide
            @is.SetEncoding(encoding);
            @is.SetSystemId(hypFile);
            hyphenator = HyphenationCompoundWordTokenFilter.GetHyphenationTree(@is);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(stream);
        }
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new HyphenationCompoundWordTokenFilter(input, hyphenator, dictionary, minWordSize, minSubwordSize, maxSubwordSize, onlyLongestMatch, noSubMatches, noOverlappingMatches);
    }
}
