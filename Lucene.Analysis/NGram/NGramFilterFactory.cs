namespace Lucene.Analysis.NGram;

public class NGramFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "nGram";
    private readonly int maxGramSize;
    private readonly int minGramSize;
    private readonly bool preserveOriginal;
    /// <summary>
    /// Creates a new NGramFilterFactory
    /// </summary>
    public NGramFilterFactory(Dictionary<string, string> args) : base(args)
    {
        minGramSize = RequireInt(args, "minGramSize");
        maxGramSize = RequireInt(args, "maxGramSize");
        preserveOriginal = GetBoolean(args, "preserveOriginal", NGramTokenFilter.DEFAULT_PRESERVE_ORIGINAL);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NGramFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new NGramTokenFilter(input, minGramSize, maxGramSize, preserveOriginal);
    }
}
