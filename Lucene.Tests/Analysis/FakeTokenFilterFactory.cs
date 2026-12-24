namespace Lucene.Analysis;

public class FakeTokenFilterFactory : TokenFilterFactory
{
    public static readonly string NAME = "fake";
    /// <summary>
    /// Create a FakeTokenFilterFactory
    /// </summary>
    public FakeTokenFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FakeTokenFilterFactory()
    {
        DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return input;
    }
}
