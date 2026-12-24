using System.Text;
using Lucene.Index;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Implements the wildcard search query. Supported wildcards are <c>*</c>, which matches any
/// character sequence (including the empty one), and <c>?</c>, which matches any single
/// character. '\' is the escape character.
/// </para>
/// <para>
/// Note this query can be slow, as it needs to iterate over many terms. In order to prevent
/// extremely slow WildcardQueries, a Wildcard term should not start with the wildcard <c>*</c>
/// </para>
/// <para>
/// This query uses the <see cref="MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE"/> rewrite method.
/// </para>
/// </summary>
/// <seealso cref="AutomatonQuery"/>
public class WildcardQuery : AutomatonQuery
{
    /// <summary>
    /// String equality with support for wildcards
    /// </summary>
    public const char WILDCARD_STRING = '*';
    /// <summary>
    /// Char equality with support for wildcards
    /// </summary>
    public const char WILDCARD_CHAR = '?';
    /// <summary>
    /// Escape character
    /// </summary>
    public const char WILDCARD_ESCAPE = '\\';
    /// <summary>
    /// Constructs a query for terms matching <c>term</c>.
    /// </summary>
    public WildcardQuery(Term term) : this(term, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <c>term</c>.
    /// </summary>
    /// <param name="rewriteMethod">the rewrite method to use when building the final query</param>
    public WildcardQuery(Term term, MultiTermQuery.RewriteMethod rewriteMethod) : base(term, ToAutomaton(term), false, rewriteMethod)
    {
    }

    /// <summary>
    /// Convert Lucene wildcard syntax into an automaton.
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public static Automaton ToAutomaton(Term wildcardquery)
    {
        IList<Automaton> automata = new List<Automaton>();
        string wildcardText = wildcardquery.Text();
        for (int i = 0; i < wildcardText.Length;)
        {
            int c = wildcardText.CodePointAt(i);
            int length = Character.CharCount(c);
            switch (c)
            {
                case WILDCARD_STRING:
                    // Collapse consecutive '*' ("**" is equivalent to "*"): only append an
                    // any-string automaton when the previous segment isn't already one.
                    if (automata.IsEmpty() || Operations.IsTotal(automata[^1]) == false)
                    {
                        automata.Add(Automata.MakeAnyString());
                    }

                    break;
                case WILDCARD_CHAR:
                    automata.Add(Automata.MakeAnyChar());
                    break;
                case WILDCARD_ESCAPE:
                    // add the escaped codepoint as a literal if it exists; a trailing
                    // '\' is parsed leniently as a literal '\'
                    if (i + length < wildcardText.Length)
                    {
                        int nextChar = wildcardText.CodePointAt(i + length);
                        length += Character.CharCount(nextChar);
                        automata.Add(Automata.MakeChar(nextChar));
                    }
                    else
                    {
                        automata.Add(Automata.MakeChar(c));
                    }

                    break;
                default:
                    automata.Add(Automata.MakeChar(c));
                    break;
            }

            i += length;
        }

        return Operations.Concatenate(automata);
    }

    /// <summary>
    /// Returns the pattern term.
    /// </summary>
    public virtual Term GetTerm()
    {
        return term;
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!GetField().Equals(field))
        {
            buffer.Append(GetField());
            buffer.Append(":");
        }

        buffer.Append(term.Text());
        return buffer.ToString();
    }
}
