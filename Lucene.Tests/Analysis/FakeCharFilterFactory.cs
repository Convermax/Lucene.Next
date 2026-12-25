namespace Lucene.Analysis;

public class FakeCharFilterFactory : CharFilterFactory
{
    public static readonly string Name = "fake";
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

    public override TextReader Create(TextReader input)
    {
        return input;
    }
}
