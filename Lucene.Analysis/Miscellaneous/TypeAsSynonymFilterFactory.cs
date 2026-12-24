namespace Lucene.Analysis.Miscellaneous;

public class TypeAsSynonymFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "typeAsSynonym";
    private readonly string prefix;
    private readonly HashSet<string> ignore;
    private readonly int synFlagMask;
    public TypeAsSynonymFilterFactory(Dictionary<string, string> args) : base(args)
    {
        // default value is null
        prefix = Get(args, "prefix");
        ignore = GetSet(args, "ignore");
        synFlagMask = GetInt(args, "synFlagsMask", ~0);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public TypeAsSynonymFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new TypeAsSynonymFilter(input, prefix, ignore, synFlagMask);
    }
}
