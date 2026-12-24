namespace Lucene.Analysis.El;

public class GreekLowerCaseFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "greekLowercase";
    /// <summary>
    /// Creates a new GreekLowerCaseFilterFactory
    /// </summary>
    public GreekLowerCaseFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public GreekLowerCaseFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream @in)
    {
        return new GreekLowerCaseFilter(@in);
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
