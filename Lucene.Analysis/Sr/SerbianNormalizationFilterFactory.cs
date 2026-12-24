namespace Lucene.Analysis.Sr;

public class SerbianNormalizationFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "serbianNormalization";
    internal readonly string haircut;
    /// <summary>
    /// Creates a new SerbianNormalizationFilterFactory
    /// </summary>
    public SerbianNormalizationFilterFactory(Dictionary<string, string> args) : base(args)
    {
        this.haircut = Get(args, "haircut", Arrays.AsList("bald", "regular"), "bald");
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public SerbianNormalizationFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        if (this.haircut.Equals("regular"))
        {
            return new SerbianNormalizationRegularFilter(input);
        }
        else
        {
            return new SerbianNormalizationFilter(input);
        }
    }

    public override TokenStream Normalize(TokenStream input)
    {
        return Create(input);
    }
}
