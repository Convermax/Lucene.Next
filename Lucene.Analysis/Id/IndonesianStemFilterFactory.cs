namespace Lucene.Analysis.Id;

public class IndonesianStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "indonesianStem";
    private readonly bool stemDerivational;
    /// <summary>
    /// Creates a new IndonesianStemFilterFactory
    /// </summary>
    public IndonesianStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        stemDerivational = GetBoolean(args, "stemDerivational", true);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public IndonesianStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new IndonesianStemFilter(input, stemDerivational);
    }
}
