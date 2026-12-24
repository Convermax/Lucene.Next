namespace Lucene.Analysis.Ar;

public class ArabicStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "arabicStem";
    /// <summary>
    /// Creates a new ArabicStemFilterFactory
    /// </summary>
    public ArabicStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ArabicStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override ArabicStemFilter Create(TokenStream input)
    {
        return new ArabicStemFilter(input);
    }
}
