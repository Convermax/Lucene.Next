using Lucene.Analysis.Miscellaneous;
using Lucene.Util;
using Snowball;

namespace Lucene.Analysis.Snowball;

/// <summary>
/// <para>
/// Factory for <see cref="SnowballFilter"/>, with configurable language
/// </para>
/// <para>
/// Note: Use of the "Lovins" stemmer is not recommended, as it is implemented with reflection.
/// </para>
/// <code>
/// &lt;fieldType name="text_snowballstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.LowerCaseFilterFactory"/&gt;
///     &lt;filter class="solr.SnowballPorterFilterFactory" protected="protectedkeyword.txt" language="English"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class SnowballPorterFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "snowballPorter";
    public static readonly string PROTECTED_TOKENS = "protected";
    private readonly string language;
    private readonly string wordFiles;
    private Type stemClass;
    private CharArraySet protectedWords = null;
    /// <summary>
    /// Creates a new SnowballPorterFilterFactory
    /// </summary>
    public SnowballPorterFilterFactory(Dictionary<string, string> args) : base(args)
    {
        string lang = Get(args, "language", "English");
        // it was called "German2" for eons, but snowball folded it into "German" and deleted "German2"
        // for now, don't annoy our users...
        if (lang.Equals("German2"))
        {
            lang = "German";
        }

        language = lang;
        wordFiles = Get(args, PROTECTED_TOKENS);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SnowballPorterFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        string className = "Snowball." + language + "Stemmer";
        stemClass = loader.NewInstance<SnowballStemmer>(className, typeof(SnowballStemmer)).GetType();
        if (wordFiles != null)
        {
            protectedWords = GetWordSet(loader, wordFiles, false);
        }
    }

    public override TokenFilter Create(TokenStream input)
    {
        SnowballStemmer program;
        try
        {
            program = stemClass.GetConstructor().NewInstance<SnowballStemmer>();
        }
        catch (Exception e)
        {
            throw new Exception("Error instantiating stemmer for language " + language + "from class " + stemClass, e);
        }

        if (protectedWords != null)
            input = new SetKeywordMarkerFilter(input, protectedWords);
        return new SnowballFilter(input, program);
    }
}
