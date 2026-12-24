namespace Lucene.Analysis.Bg;

public class BulgarianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "bulgarianStem";
    /// <summary>
    /// Creates a new BulgarianStemFilterFactory
    /// </summary>
    public BulgarianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public BulgarianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new BulgarianStemFilter(input);
    }
}
