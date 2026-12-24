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
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public PersianCharFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TextReader Create(TextReader input)
    {
        return new PersianCharFilter(input);
    }

    public override TextReader Normalize(TextReader input)
    {
        return Create(input);
    }
}
