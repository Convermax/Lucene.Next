using System.Text.RegularExpressions;
using Lucene.Util;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="KeywordMarkerFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_keyword" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.KeywordMarkerFilterFactory" protected="protectedkeyword.txt" pattern="^.+er$" ignoreCase="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class KeywordMarkerFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "keywordMarker";
    public static readonly string PROTECTED_TOKENS = "protected";
    public static readonly string PATTERN = "pattern";
    private readonly string wordFiles;
    private readonly string stringPattern;
    private readonly bool ignoreCase;
    private Regex pattern;
    private CharArraySet protectedWords;
    /// <summary>
    /// Creates a new KeywordMarkerFilterFactory
    /// </summary>
    public KeywordMarkerFilterFactory(Dictionary<string, string> args) : base(args)
    {
        wordFiles = Get(args, PROTECTED_TOKENS);
        stringPattern = Get(args, PATTERN);
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KeywordMarkerFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (wordFiles != null)
        {
            protectedWords = GetWordSet(loader, wordFiles, ignoreCase);
        }

        if (stringPattern != null)
        {
            pattern = ignoreCase ? new Regex(stringPattern, RegexOptions.IgnoreCase | RegexOptions.Compiled) : new Regex(stringPattern, RegexOptions.Compiled);
        }
    }

    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }

    public override TokenStream Create(TokenStream input)
    {
        if (pattern != null)
        {
            input = new PatternKeywordMarkerFilter(input, pattern);
        }

        if (protectedWords != null)
        {
            input = new SetKeywordMarkerFilter(input, protectedWords);
        }

        return input;
    }
}
