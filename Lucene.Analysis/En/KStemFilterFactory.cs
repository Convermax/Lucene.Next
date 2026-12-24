namespace Lucene.Analysis.En;

public class KStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "kStem";
    /// <summary>
    /// Creates a new KStemFilterFactory
    /// </summary>
    public KStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public KStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenFilter Create(TokenStream input)
    {
        return new KStemFilter(input);
    }
}
