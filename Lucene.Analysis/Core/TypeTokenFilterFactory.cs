using Lucene.Util;

namespace Lucene.Analysis.Core;

/// <summary>
/// Factory class for <see cref="TypeTokenFilter"/>.
///
/// <code>
/// &lt;fieldType name="chars" class="solr.TextField" positionIncrementGap="100"&gt;
///   &lt;analyzer&gt;
///     &lt;tokenizer class="solr.StandardTokenizerFactory"/&gt;
///     &lt;filter class="solr.TypeTokenFilterFactory" types="stoptypes.txt"
///                   useWhitelist="false"/&gt;
///   &lt;/analyzer&gt;
/// &lt;/fieldType&gt;
/// </code>
/// </summary>
/// <remarks>
/// <para>Since: 3.6.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
public class TypeTokenFilterFactory : TokenFilterFactory, IResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string Name = "type";
    private readonly bool useWhitelist;
    private readonly string stopTypesFiles;
    private HashSet<string> stopTypes;
    /// <summary>
    /// Creates a new TypeTokenFilterFactory
    /// </summary>
    public TypeTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        stopTypesFiles = Require(args, "types");
        useWhitelist = GetBoolean(args, "useWhitelist", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TypeTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(IResourceLoader loader)
    {
        IList<string> files = SplitFileNames(stopTypesFiles);
        if (files.Count > 0)
        {
            stopTypes = new HashSet<string>();
            foreach (string file in files)
            {
                IList<string> typesLines = GetLines(loader, file.Trim());
                stopTypes.AddAll(typesLines);
            }
        }
    }

    public virtual HashSet<string> GetStopTypes()
    {
        return stopTypes;
    }

    public override TokenStream Create(TokenStream input)
    {
        TokenStream filter = new TypeTokenFilter(input, stopTypes, useWhitelist);
        return filter;
    }
}
