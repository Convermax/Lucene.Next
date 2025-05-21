using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util.Automaton;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class RegexpQuery : AutomatonQuery
{
    /// <summary>
    /// A provider that provides no named automata
    /// </summary>
    public static readonly AutomatonProvider DEFAULT_PROVIDER = ((name) => null);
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
    public RegexpQuery(Term term, int flags) : this(term, flags, DEFAULT_PROVIDER, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    /// <param name = "flags">optional RegExp syntax features from {@link RegExp}</param>
    /// <param name = "determinizeWorkLimit">maximum effort to spend while compiling the automaton from this
    ///     regexp. Set higher to allow more complex queries and lower to prevent memory exhaustion.
    ///     Use {@link Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't
    ///     otherwise know what to specify.</param>
    public RegexpQuery(Term term, int flags, int determinizeWorkLimit) : this(term, flags, DEFAULT_PROVIDER, determinizeWorkLimit)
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
    /// <param name = "determinizeWorkLimit">maximum effort to spend while compiling the automaton from this
    ///     regexp. Set higher to allow more complex queries and lower to prevent memory exhaustion.
    ///     Use {@link Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't
    ///     otherwise know what to specify.</param>
    public RegexpQuery(Term term, int syntaxFlags, int matchFlags, int determinizeWorkLimit) : this(term, syntaxFlags, matchFlags, DEFAULT_PROVIDER, determinizeWorkLimit, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    /// <param name = "syntaxFlags">optional RegExp features from {@link RegExp}</param>
    /// <param name = "provider">custom AutomatonProvider for named automata</param>
    /// <param name = "determinizeWorkLimit">maximum effort to spend while compiling the automaton from this
    ///     regexp. Set higher to allow more complex queries and lower to prevent memory exhaustion.
    ///     Use {@link Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't
    ///     otherwise know what to specify.</param>
    public RegexpQuery(Term term, int syntaxFlags, AutomatonProvider provider, int determinizeWorkLimit) : this(term, syntaxFlags, 0, provider, determinizeWorkLimit, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    /// <param name = "syntaxFlags">optional RegExp features from {@link RegExp}</param>
    /// <param name = "matchFlags">boolean 'or' of match behavior options such as case insensitivity</param>
    /// <param name = "provider">custom AutomatonProvider for named automata</param>
    /// <param name = "determinizeWorkLimit">maximum effort to spend while compiling the automaton from this
    ///     regexp. Set higher to allow more complex queries and lower to prevent memory exhaustion.
    ///     Use {@link Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't
    ///     otherwise know what to specify.</param>
    /// <param name = "rewriteMethod">the rewrite method to use to build the final query</param>
    public RegexpQuery(Term term, int syntaxFlags, int matchFlags, AutomatonProvider provider, int determinizeWorkLimit, Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod) : this(term, syntaxFlags, matchFlags, provider, determinizeWorkLimit, rewriteMethod, true)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "term">regular expression.</param>
    /// <param name = "syntaxFlags">optional RegExp features from {@link RegExp}</param>
    /// <param name = "matchFlags">boolean 'or' of match behavior options such as case insensitivity</param>
    /// <param name = "provider">custom AutomatonProvider for named automata</param>
    /// <param name = "determinizeWorkLimit">maximum effort to spend while compiling the automaton from this
    ///     regexp. Set higher to allow more complex queries and lower to prevent memory exhaustion.
    ///     Use {@link Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't
    ///     otherwise know what to specify.</param>
    /// <param name = "rewriteMethod">the rewrite method to use to build the final query</param>
    /// <param name = "doDeterminization">whether do determinization to force the query to use DFA as
    ///     runAutomaton, if false, the query will not try to determinize the generated automaton from
    ///     regexp such that it might or might not be a DFA. In case it is an NFA, the query will
    ///     eventually use {@link org.apache.lucene.util.automaton.NFARunAutomaton} to execute. Notice
    ///     that {@link org.apache.lucene.util.automaton.NFARunAutomaton} is not thread-safe, so better
    ///     to avoid rewritten method like {@link #CONSTANT_SCORE_BLENDED_REWRITE} when searcher is
    ///     configured with an executor service</param>
    public RegexpQuery(Term term, int syntaxFlags, int matchFlags, AutomatonProvider provider, int determinizeWorkLimit, Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod, bool doDeterminization) : base(term, ToAutomaton(new RegExp(term.Text(), syntaxFlags, matchFlags), determinizeWorkLimit, provider, doDeterminization), false, rewriteMethod)
    {
    }

    private static Org.Apache.Lucene.Util.Automaton.Automaton ToAutomaton(RegExp regexp, int determinizeWorkLimit, AutomatonProvider provider, bool doDeterminization)
    {
        if (doDeterminization)
        {
            return Operations.Determinize(regexp.ToAutomaton(provider), determinizeWorkLimit);
        }
        else
        {
            return regexp.ToAutomaton(provider);
        }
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