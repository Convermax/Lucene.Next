using System.Text;

namespace Lucene.Analysis.Miscellaneous;

public class ConcatenateGraphFilterFactory : TokenFilterFactory
{
    /// <summary>
    /// SPI name
    /// </summary>
    public static readonly string NAME = "concatenateGraph";
    private Rune? tokenSeparator;
    private bool preservePositionIncrements;
    private int maxGraphExpansions;
    public ConcatenateGraphFilterFactory(Dictionary<string, string> args) : base(args)
    {
        tokenSeparator = GetCharacter(args, "tokenSeparator", ConcatenateGraphFilter.DEFAULT_TOKEN_SEPARATOR);
        preservePositionIncrements = GetBoolean(args, "preservePositionIncrements", ConcatenateGraphFilter.DEFAULT_PRESERVE_POSITION_INCREMENTS);
        maxGraphExpansions = GetInt(args, "maxGraphExpansions", ConcatenateGraphFilter.DEFAULT_MAX_GRAPH_EXPANSIONS);
        if (!args.IsEmpty())
        {
            throw new ArgumentException("Unknown parameters: " + JavaText.Format(args));
        }
    }

    /// <summary>
    /// Default ctor for compatibility with SPI
    /// </summary>
    public ConcatenateGraphFilterFactory()
    {
        throw DefaultCtorException();
    }

    public override TokenStream Create(TokenStream input)
    {
        return new ConcatenateGraphFilter(input, tokenSeparator, preservePositionIncrements, maxGraphExpansions);
    }

    protected virtual Rune? GetCharacter(Dictionary<string, string> args, string name, Rune defaultVal)
    {
        string s = args.RemoveAt(name);
        if (s == null)
        {
            return defaultVal;
        }
        else if (s.Length == 0)
        {
            return null;
        }
        else
        {
            if (s.Length != 1)
            {
                throw new ArgumentException(name + " should be a char. \"" + s + "\" is invalid");
            }
            else
            {
                return s.EnumerateRunes().First();
            }
        }
    }
}
