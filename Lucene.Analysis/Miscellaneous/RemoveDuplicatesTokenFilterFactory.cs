namespace Lucene.Analysis.Miscellaneous;

public class RemoveDuplicatesTokenFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "removeDuplicates";
    /// <summary>
    /// Creates a new RemoveDuplicatesTokenFilterFactory
    /// </summary>
    public RemoveDuplicatesTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public RemoveDuplicatesTokenFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override RemoveDuplicatesTokenFilter Create(TokenStream input)
    {
        return new RemoveDuplicatesTokenFilter(input);
    }
}
