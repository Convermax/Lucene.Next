using Lucene.Util;
using static Lucene.Analysis.Miscellaneous.StemmerOverrideFilter;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="StemmerOverrideFilter"/>.
///
/// <code>
/// &lt;fieldType name="text_dicstem" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.WhitespaceTokenizerFactory"/&gt;
///     &lt;filter class="solr.StemmerOverrideFilterFactory" dictionary="dictionary.txt" ignoreCase="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.1.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class StemmerOverrideFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "stemmerOverride";
    private StemmerOverrideMap dictionary;
    private readonly string dictionaryFiles;
    private readonly bool ignoreCase;
    /// <summary>
    /// Creates a new StemmerOverrideFilterFactory
    /// </summary>
    public StemmerOverrideFilterFactory(Dictionary<string, string> args) : base(args)
    {
        dictionaryFiles = Get(args, "dictionary");
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public StemmerOverrideFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        if (dictionaryFiles != null)
        {
            IList<string> files = SplitFileNames(dictionaryFiles);
            if (files.Count > 0)
            {
                StemmerOverrideFilter.Builder builder = new StemmerOverrideFilter.Builder(ignoreCase);
                foreach (string file in files)
                {
                    IList<string> list = GetLines(loader, file.Trim());
                    foreach (string line in list)
                    {
                        string[] mapping = line.Split("\t", 2);
                        builder.Add(CharBuffer.Wrap(mapping[0]), CharBuffer.Wrap(mapping[1]));
                    }
                }

                dictionary = builder.Build();
            }
        }
    }

    public virtual bool IsIgnoreCase()
    {
        return ignoreCase;
    }

    public override TokenStream Create(TokenStream input)
    {
        return dictionary == null ? input : new StemmerOverrideFilter(input, dictionary);
    }
}
