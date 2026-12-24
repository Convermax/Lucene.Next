namespace Lucene.Analysis.Gl;

public class GalicianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "galicianStem";
    /// <summary>
    /// Creates a new GalicianStemFilterFactory
    /// </summary>
    public GalicianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GalicianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new GalicianStemFilter(input);
    }
}
