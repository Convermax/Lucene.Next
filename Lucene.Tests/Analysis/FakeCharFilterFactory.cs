namespace Lucene.Analysis;

public class FakeCharFilterFactory : CharFilterFactory
{
    public static readonly string NAME = "fake";
    /// <summary>
    /// Create a FakeCharFilterFactory
    /// </summary>
    public FakeCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public FakeCharFilterFactory()
    {
        DefaultCtorException();
    }

    public override System.IO.TextReader Create(System.IO.TextReader input)
    {
        return input;
    }
}
