using System.Text;
using J2N;
using Lucene.Index;
using Lucene.Util.Automaton;

namespace Lucene.Search;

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
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    public WildcardQuery(Term term) : this(term, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "rewriteMethod">the rewrite method to use when building the final query</param>
    public WildcardQuery(Term term, Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod) : base(term, ToAutomaton(term), false, rewriteMethod)
    {
    }

    /// <summary>
    /// Convert Lucene wildcard syntax into an automaton.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Lucene.Util.Automaton.Automaton ToAutomaton(Term wildcardquery)
    {
        IList<Lucene.Util.Automaton.Automaton> automata = new List<Automaton>();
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
