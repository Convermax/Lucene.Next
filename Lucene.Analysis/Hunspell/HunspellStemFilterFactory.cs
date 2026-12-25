using Lucene.Store;
using Lucene.Util;

namespace Lucene.Analysis.Hunspell;

/// <summary>
/// <para>
/// TokenFilterFactory that creates instances of <see cref="HunspellStemFilter"/>. Example config for
/// British English:
/// </para>
/// <code>
/// &lt;filter class=&quot;solr.HunspellStemFilterFactory&quot;
///         dictionary=&quot;en_GB.dic,my_custom.dic&quot;
///         affix=&quot;en_GB.aff&quot;
///         ignoreCase=&quot;false&quot;
///         longestOnly=&quot;false&quot; /&gt;
/// </code>
/// <para>
/// Both parameters dictionary and affix are mandatory. Dictionaries for many languages are available
/// through the OpenOffice project.
/// </para>
/// <para>
/// See <see href="http://wiki.apache.org/solr/Hunspell">http://wiki.apache.org/solr/Hunspell</see>
/// </para>
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>Since: 3.5.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class HunspellStemFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "hunspellStem";
    private static readonly string PARAM_DICTIONARY = "dictionary";
    private static readonly string PARAM_AFFIX = "affix";
    private static readonly string PARAM_IGNORE_CASE = "ignoreCase";
    private static readonly string PARAM_LONGEST_ONLY = "longestOnly";
    private readonly string dictionaryFiles;
    private readonly string affixFile;
    private readonly bool ignoreCase;
    private readonly bool longestOnly;
    private Dictionary dictionary;
    /// <summary>
    /// Creates a new HunspellStemFilterFactory
    /// </summary>
    public HunspellStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictionaryFiles = Require(args, PARAM_DICTIONARY);
        affixFile = Get(args, PARAM_AFFIX);
        ignoreCase = GetBoolean(args, PARAM_IGNORE_CASE, false);
        longestOnly = GetBoolean(args, PARAM_LONGEST_ONLY, false);
        // this isnt necessary: we properly load all dictionaries.
        // but recognize and ignore for back compat
        GetBoolean(args, "strictAffixParsing", true);
        // this isn't necessary: multi-stage stripping is fixed and
        // flags like COMPLEXPREFIXES in the data itself control this.
        // but recognize and ignore for back compat
        GetInt(args, "recursionCap", 0);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public HunspellStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        string[] dicts = dictionaryFiles.SplitJava(",");
        Stream affix = null;
        IList<Stream> dictionaries = new List<Stream>();
        try
        {
            dictionaries = new List<Stream>();
            foreach (string file in dicts)
            {
                dictionaries.Add(loader.OpenResource(file));
            }

            affix = loader.OpenResource(affixFile);
            DirectoryInfo tempPath = Files.CreateTempDirectory(Dictionary.GetDefaultTempDir(), "Hunspell");
            try
            {
                using (Directory tempDir = FSDirectory.Open(tempPath))
                {
                    this.dictionary = new Dictionary(tempDir, "hunspell", affix, dictionaries, ignoreCase);
                }
            }
            finally
            {
                IOUtils.Rm(tempPath);
            }
        }
        catch (ParseException e)
        {
            throw new IOException("Unable to load hunspell data! [dictionary=" + JavaText.Format(dictionaries) + ",affix=" + affixFile + "]", e);
        }
        finally
        {
            IOUtils.CloseWhileHandlingException(affix);
            IOUtils.CloseWhileHandlingException(dictionaries);
        }
    }

    public override TokenStream Create(TokenStream tokenStream)
    {
        return new HunspellStemFilter(tokenStream, dictionary, true, longestOnly);
    }
}
