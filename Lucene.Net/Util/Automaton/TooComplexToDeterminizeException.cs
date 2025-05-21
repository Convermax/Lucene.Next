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

namespace Org.Apache.Lucene.Util.Automaton;
public class TooComplexToDeterminizeException : Exception
{
    private readonly Org.Apache.Lucene.Util.Automaton.Automaton automaton;
    private readonly RegExp regExp;
    private readonly int determinizeWorkLimit;
    /// <summary>
    /// Use this constructor when the RegExp failed to convert to an automaton.
    /// </summary>
    public TooComplexToDeterminizeException(RegExp regExp, TooComplexToDeterminizeException cause) : base("Determinizing " + regExp.GetOriginalString() + " would require more than " + cause.determinizeWorkLimit + " effort.", cause)
    {
        this.regExp = regExp;
        this.automaton = cause.automaton;
        this.determinizeWorkLimit = cause.determinizeWorkLimit;
    }

    /// <summary>
    /// Use this constructor when the automaton failed to determinize.
    /// </summary>
    public TooComplexToDeterminizeException(Org.Apache.Lucene.Util.Automaton.Automaton automaton, int determinizeWorkLimit) : base("Determinizing automaton with " + automaton.GetNumStates() + " states and " + automaton.GetNumTransitions() + " transitions would require more than " + determinizeWorkLimit + " effort.")
    {
        this.automaton = automaton;
        this.regExp = null;
        this.determinizeWorkLimit = determinizeWorkLimit;
    }

    /// <summary>
    /// Returns the automaton that caused this exception, if any.
    /// </summary>
    public virtual Org.Apache.Lucene.Util.Automaton.Automaton GetAutomaton()
    {
        return automaton;
    }

    /// <summary>
    /// Return the RegExp that caused this exception if any.
    /// </summary>
    public virtual RegExp GetRegExp()
    {
        return regExp;
    }

    /// <summary>
    /// Get the maximum allowed determinize effort.
    /// </summary>
    public virtual int GetDeterminizeWorkLimit()
    {
        return determinizeWorkLimit;
    }
}