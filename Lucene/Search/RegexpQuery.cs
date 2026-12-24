using System.Text;
using Lucene.Index;
using Lucene.Util.Automaton;

namespace Lucene.Search;

public class RegexpQuery : AutomatonQuery
{
    /// <summary>
    /// A provider that provides no named automata
    /// </summary>
    public static readonly AutomatonProvider DEFAULT_PROVIDER = ((_) => null);
    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    ///
    /// <p>By default, all regular expression features are enabled.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    public RegexpQuery(Term term) : this(term, RegExp.ALL)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    /// <param name = "flags">optional RegExp features from {@link RegExp}</param>
    public RegexpQuery(Term term, int flags) : this(term, flags, 0)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    /// <param name = "syntaxFlags">optional RegExp syntax features from {@link RegExp} automaton for the regexp
    ///     can result in. Set higher to allow more complex queries and lower to prevent memory
    ///     exhaustion.</param>
    /// <param name = "matchFlags">boolean 'or' of match behavior options such as case insensitivity</param>
    public RegexpQuery(Term term, int syntaxFlags, int matchFlags) : this(term, syntaxFlags, matchFlags, DEFAULT_PROVIDER, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    /// <param name = "syntaxFlags">optional RegExp features from {@link RegExp}</param>
    /// <param name = "matchFlags">boolean 'or' of match behavior options such as case insensitivity</param>
    /// <param name = "provider">custom AutomatonProvider for named automata</param>
    /// <param name = "rewriteMethod">the rewrite method to use to build the final query</param>
    public RegexpQuery(Term term, int syntaxFlags, int matchFlags, AutomatonProvider provider, Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod) : base(term, new RegExp(term.Text(), syntaxFlags, matchFlags).ToAutomaton(provider), false, rewriteMethod)
    {
    }

    /// <summary>
    /// Returns the regexp of this query wrapped in a Term.
    /// </summary>
    public virtual Term GetRegexp()
    {
        return term;
    }

    /// <summary>
    /// Prints a user-readable version of this query.
    /// </summary>
    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        if (!term.Field().Equals(field))
        {
            buffer.Append(term.Field());
            buffer.Append(":");
        }

        buffer.Append('/');
        buffer.Append(term.Text());
        buffer.Append('/');
        return buffer.ToString();
    }
}
