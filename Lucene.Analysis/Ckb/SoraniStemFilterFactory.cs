namespace Lucene.Analysis.Ckb;

public class SoraniStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "soraniStem";
    /// <summary>
    /// Creates a new SoraniStemFilterFactory
    /// </summary>
    public SoraniStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SoraniStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override SoraniStemFilter Create(TokenStream input)
    {
        return new SoraniStemFilter(input);
    }
}
