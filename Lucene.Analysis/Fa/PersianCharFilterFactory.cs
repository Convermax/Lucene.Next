using J2N;

namespace Lucene.Analysis.Fa;

public class PersianCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "persian";
    /// <summary>
    /// Creates a new PersianCharFilterFactory
    /// </summary>
    public PersianCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + args);
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PersianCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override System.IO.TextReader Create(System.IO.TextReader input)
    {
        return new PersianCharFilter(input);
    }

    public override System.IO.TextReader Normalize(System.IO.TextReader input)
    {
        return Create(input);
    }
}
