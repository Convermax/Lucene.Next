namespace Lucene.Analysis.Th;

/// <summary>
/// Factory for <see cref="ThaiCharFilter"/>.
/// </summary>
/// <remarks>@since 10.6.0</remarks>
public class ThaiCharFilterFactory : CharFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "thai";

    /// <summary>
    /// Default constructor for SPI
    /// </summary>
    public ThaiCharFilterFactory(Dictionary<string, string> args) : base(args)
    {
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default constructor
    /// </summary>
    public ThaiCharFilterFactory() : this(new Dictionary<string, string>())
    {
    }

    public override TextReader Create(TextReader input)
    {
        return new ThaiCharFilter(input);
    }

    public override TextReader Normalize(TextReader input)
    {
        return Create(input);
    }
}
