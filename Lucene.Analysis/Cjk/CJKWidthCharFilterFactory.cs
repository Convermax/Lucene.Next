using J2N;

namespace Lucene.Analysis.Cjk;

public class CJKWidthCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "cjkWidth";
    /// <summary>
    /// Creates a new CJKWidthCharFilterFactory
    /// </summary>
    public CJKWidthCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public CJKWidthCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override System.IO.TextReader Create(System.IO.TextReader input)
    {
        return new CJKWidthCharFilter(input);
    }

    public override System.IO.TextReader Normalize(System.IO.TextReader input)
    {
        return Create(input);
    }
}
