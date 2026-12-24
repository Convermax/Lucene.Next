using System.Text;
using Lucene.Index;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// <para>
/// A fast regular expression query based on the <c>Lucene.Util.Automaton</c> package.
/// </para>
/// <list type="bullet">
/// <item><description>Comparisons are <see href="http://tusker.org/regex/regex_benchmark.html">fast</see></description></item>
/// <item><description>The term dictionary is enumerated in an intelligent way, to avoid comparisons. See <see cref="AutomatonQuery"/> for more details.</description></item>
/// </list>
/// <para>
/// The supported syntax is documented in the <see cref="RegExp"/> class. Note this might be different
/// than other regular expression implementations. For some alternatives with different syntax, look
/// under the sandbox.
/// </para>
/// <para>
/// Note this query can be slow, as it needs to iterate over many terms. In order to prevent
/// extremely slow RegexpQueries, a Regexp term should not start with the expression <c>.*</c>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="RegExp"/>
public class RegexpQuery : AutomatonQuery
{
    /// <summary>
    /// A provider that provides no named automata
    /// </summary>
    public static readonly AutomatonProvider DEFAULT_PROVIDER = (_) => null;
    /// <summary>
    /// <para>
    /// Constructs a query for terms matching <c>term</c>.
    /// </para>
    /// <para>
    /// By default, all regular expression features are enabled.
    /// </para>
    /// </summary>
    /// <param name="term">regular expression.</param>
    public RegexpQuery(Term term) : this(term, RegExp.ALL)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <c>term</c>.
    /// </summary>
    /// <param name="term">regular expression.</param>
    /// <param name="flags">optional RegExp features from <see cref="RegExp"/></param>
    public RegexpQuery(Term term, int flags) : this(term, flags, 0)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <c>term</c>.
    /// </summary>
    /// <param name="term">regular expression.</param>
    /// <param name="syntaxFlags">optional RegExp syntax features from <see cref="RegExp"/> automaton for the regexp
    ///     can result in. Set higher to allow more complex queries and lower to prevent memory
    ///     exhaustion.</param>
    /// <param name="matchFlags">boolean 'or' of match behavior options such as case insensitivity</param>
    public RegexpQuery(Term term, int syntaxFlags, int matchFlags) : this(term, syntaxFlags, matchFlags, DEFAULT_PROVIDER, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <c>term</c>.
    /// </summary>
    /// <param name="term">regular expression.</param>
    /// <param name="syntaxFlags">optional RegExp features from <see cref="RegExp"/></param>
    /// <param name="matchFlags">boolean 'or' of match behavior options such as case insensitivity</param>
    /// <param name="provider">custom AutomatonProvider for named automata</param>
    /// <param name="rewriteMethod">the rewrite method to use to build the final query</param>
    public RegexpQuery(Term term, int syntaxFlags, int matchFlags, AutomatonProvider provider, MultiTermQuery.RewriteMethod rewriteMethod) : base(term, new RegExp(term.Text(), syntaxFlags, matchFlags).ToAutomaton(provider), false, rewriteMethod)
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
