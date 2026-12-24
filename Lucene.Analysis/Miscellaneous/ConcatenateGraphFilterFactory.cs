using System.Text;

namespace Lucene.Analysis.Miscellaneous;

/// <summary>
/// Factory for <see cref="ConcatenateGraphFilter"/>.
///
/// <list type="bullet">
/// <item><description><c>tokenSeparator</c>: Separator to use for concatenation. If not present, <see cref="ConcatenateGraphFilter.DEFAULT_TOKEN_SEPARATOR"/> will be used. If empty, tokens will be
///       concatenated without any separators.</description></item>
/// <item><description><c>preservePositionIncrements</c>: Whether to add an empty token for missing
///       positions. The effect is a consecutive <see cref="ConcatenateGraphFilter.SEP_LABEL"/>. When
///       false, it's as if there were no missing positions (we pretend the surrounding tokens were
///       adjacent).</description></item>
/// <item><description><c>maxGraphExpansions</c>: If the tokenStream graph has more than this many possible
///       paths through, then we'll throw <see cref="Lucene.Util.Automaton.TooComplexToDeterminizeException"/> to preserve the
///       stability and memory of the machine.</description></item>
/// </list>
/// </summary>
/// <remarks>
/// <para>Since: 7.4.0</para>
/// <para>@lucene.spi <c>NAME</c></para>
/// </remarks>
/// <seealso cref="ConcatenateGraphFilter"/>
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
