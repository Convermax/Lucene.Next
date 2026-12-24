namespace Lucene.Analysis.Ga;

public class IrishLowerCaseFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "irishLowercase";
    /// <summary>
    /// Creates a new IrishLowerCaseFilterFactory
    /// </summary>
    public IrishLowerCaseFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public IrishLowerCaseFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new IrishLowerCaseFilter(input);
    }

    // this will 'mostly work', except for special cases, just like most other filters
    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
