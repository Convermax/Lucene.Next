using System.Text;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A Query that matches documents containing terms with a specified prefix. A PrefixQuery is built
/// by QueryParser for input like <c>app*</c>.
/// </para>
/// <para>
/// This query uses the <see cref="MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE"/> rewrite method.
/// </para>
/// </summary>
public class PrefixQuery : AutomatonQuery
{
    /// <summary>
    /// Constructs a query for terms starting with <c>prefix</c>.
    /// </summary>
    public PrefixQuery(Term prefix) : this(prefix, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms starting with <c>prefix</c> using a defined RewriteMethod
    /// </summary>
    public PrefixQuery(Term prefix, MultiTermQuery.RewriteMethod rewriteMethod) : base(prefix, ToAutomaton(prefix.Bytes()), true, rewriteMethod)
    {
    }

    /// <summary>
    /// Build an automaton accepting all terms with the specified prefix.
    /// </summary>
    public static Automaton ToAutomaton(BytesRef prefix)
    {
        int numStatesAndTransitions = prefix.length + 1;
        Automaton automaton = new Automaton(numStatesAndTransitions, numStatesAndTransitions);
        int lastState = automaton.CreateState();
        for (int i = 0; i < prefix.length; i++)
        {
            int state = automaton.CreateState();
            automaton.AddTransition(lastState, state, prefix.bytes[prefix.offset + i] & 0xff);
            lastState = state;
        }

        automaton.SetAccept(lastState, true);
        automaton.AddTransition(lastState, lastState, 0, 255);
        automaton.FinishState();
        if (Asserts.Enabled && !automaton.IsDeterministic())
            throw new InvalidOperationException("automaton.IsDeterministic()");
        return automaton;
    }

    /// <summary>
    /// Returns the prefix of this query.
    /// </summary>
    public virtual Term GetPrefix()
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
            buffer.Append(':');
        }

        buffer.Append(term.Text());
        buffer.Append('*');
        return buffer.ToString();
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = base.GetHashCode();
        result = prime * result + term.GetHashCode();
        return result;
    }

    public override bool Equals(Query obj)
    {
        if (this == obj)
        {
            return true;
        }

        if (!base.Equals(obj))
        {
            return false;
        }

        // super.equals() ensures we are the same class
        PrefixQuery other = (PrefixQuery)obj;
        if (!term.Equals(other.term))
        {
            return false;
        }

        return true;
    }
}
