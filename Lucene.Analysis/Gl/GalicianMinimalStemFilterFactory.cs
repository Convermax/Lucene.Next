namespace Lucene.Analysis.Gl;

public class GalicianMinimalStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "galicianMinimalStem";
    /// <summary>
    /// Creates a new GalicianMinimalStemFilterFactory
    /// </summary>
    public GalicianMinimalStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GalicianMinimalStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new GalicianMinimalStemFilter(input);
    }
}
