using static Lucene.Analysis.No.NorwegianLightStemmer;

namespace Lucene.Analysis.No;

public class NorwegianLightStemFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "norwegianLightStem";
    private readonly int flags;
    /// <summary>
    /// Creates a new NorwegianLightStemFilterFactory
    /// </summary>
    public NorwegianLightStemFilterFactory(Dictionary<string, string> args) : base(args)
    {
        string variant = Get(args, "variant");
        if (variant == null || "nb".Equals(variant))
        {
            flags = BOKMAAL;
        }
        else if ("nn".Equals(variant))
        {
            flags = NYNORSK;
        }
        else if ("no".Equals(variant))
        {
            flags = BOKMAAL | NYNORSK;
        }
        else
        {
            throw new ArgumentException("invalid variant: " + variant);
        }

        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public NorwegianLightStemFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new NorwegianLightStemFilter(input, flags);
    }
}
