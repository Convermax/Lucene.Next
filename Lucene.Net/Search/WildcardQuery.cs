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
public class WildcardQuery : AutomatonQuery
{
    /// <summary>
    /// String equality with support for wildcards
    /// </summary>
    public static readonly char WILDCARD_STRING = '*';
    /// <summary>
    /// Char equality with support for wildcards
    /// </summary>
    public static readonly char WILDCARD_CHAR = '?';
    /// <summary>
    /// Escape character
    /// </summary>
    public static readonly char WILDCARD_ESCAPE = '\\';
    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    public WildcardQuery(Term term) : this(term, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "determinizeWorkLimit">maximum effort to spend while compiling the automaton from this
    ///     wildcard. Set higher to allow more complex queries and lower to prevent memory exhaustion.
    ///     Use {@link Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't
    ///     otherwise know what to specify.</param>
    public WildcardQuery(Term term, int determinizeWorkLimit) : this(term, determinizeWorkLimit, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms matching <code>term</code>.
    /// </summary>
    /// <param name = "determinizeWorkLimit">maximum effort to spend while compiling the automaton from this
    ///     wildcard. Set higher to allow more complex queries and lower to prevent memory exhaustion.
    ///     Use {@link Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't
    ///     otherwise know what to specify.</param>
    /// <param name = "rewriteMethod">the rewrite method to use when building the final query</param>
    public WildcardQuery(Term term, int determinizeWorkLimit, Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod) : base(term, ToAutomaton(term, determinizeWorkLimit), false, rewriteMethod)
    {
    }

    /// <summary>
    /// Convert Lucene wildcard syntax into an automaton.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public static Org.Apache.Lucene.Util.Automaton.Automaton ToAutomaton(Term wildcardquery, int determinizeWorkLimit)
    {
        IList<Org.Apache.Lucene.Util.Automaton.Automaton> automata = new List();
        string wildcardText = wildcardquery.Text();
        for (int i = 0; i < wildcardText.Length();)
        {
            int c = wildcardText.CodePointAt(i);
            int length = Character.CharCount(c);
            switch (c)
            {
                case WILDCARD_STRING:
                    automata.Add(Automata.MakeAnyString());
                    break;
                case WILDCARD_CHAR:
                    automata.Add(Automata.MakeAnyChar());
                    break;
                case WILDCARD_ESCAPE:
                    // add the next codepoint instead, if it exists
                    if (i + length < wildcardText.Length())
                    {
                        int nextChar = wildcardText.CodePointAt(i + length);
                        length += Character.CharCount(nextChar);
                        automata.Add(Automata.MakeChar(nextChar));
                        break;
                    }

                default:
                    automata.Add(Automata.MakeChar(c));
                    break;
            }

            i += length;
        }

        return Operations.Determinize(Operations.Concatenate(automata), determinizeWorkLimit);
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