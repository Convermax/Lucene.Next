using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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
public class PrefixQuery : AutomatonQuery
{
    /// <summary>
    /// Constructs a query for terms starting with <code>prefix</code>.
    /// </summary>
    public PrefixQuery(Term prefix) : this(prefix, CONSTANT_SCORE_BLENDED_REWRITE)
    {
    }

    /// <summary>
    /// Constructs a query for terms starting with <code>prefix</code> using a defined RewriteMethod
    /// </summary>
    public PrefixQuery(Term prefix, Org.Apache.Lucene.Search.MultiTermQuery.RewriteMethod rewriteMethod) : base(prefix, ToAutomaton(prefix.Bytes()), true, rewriteMethod)
    {
    }

    /// <summary>
    /// Build an automaton accepting all terms with the specified prefix.
    /// </summary>
    public static Org.Apache.Lucene.Util.Automaton.Automaton ToAutomaton(BytesRef prefix)
    {
        int numStatesAndTransitions = prefix.length + 1;
        Org.Apache.Lucene.Util.Automaton.Automaton automaton = new Org.Apache.Lucene.Util.Automaton.Automaton(numStatesAndTransitions, numStatesAndTransitions);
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
        if (!(automaton.IsDeterministic()))
            Debug.Fail("automaton.IsDeterministic()");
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

    public override bool Equals(object obj)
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
        PrefixQuery other = (PrefixQuery)(obj);
        if (!term.Equals(other.term))
        {
            return false;
        }

        return true;
    }
}