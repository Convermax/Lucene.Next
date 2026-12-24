using Lucene.Analysis.Fr;
using Lucene.Util;

namespace Lucene.Analysis.Util;

public class ElisionFilterFactory : TokenFilterFactory, ResourceLoaderAware
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "elision";
    private readonly string articlesFile;
    private readonly bool ignoreCase;
    private CharArraySet articles;
    /// <summary>
    /// Creates a new ElisionFilterFactory
    /// </summary>
    public ElisionFilterFactory(Dictionary<string, string> args) : base(args)
    {
        articlesFile = Get(args, "articles");
        ignoreCase = GetBoolean(args, "ignoreCase", false);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ElisionFilterFactory()
    {
        throw DefaultCtorException();
    }

    public virtual void Inform(ResourceLoader loader)
    {
        if (articlesFile == null)
        {
            articles = FrenchAnalyzer.DEFAULT_ARTICLES;
        }
        else
        {
            articles = GetWordSet(loader, articlesFile, ignoreCase);
        }
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ElisionFilter(input, articles);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
