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
public class CharacterRunAutomaton : RunAutomaton
{
    /// <summary>
    /// Construct from a DFA
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the automaton is not deterministic</exception>
    public CharacterRunAutomaton(Org.Apache.Lucene.Util.Automaton.Automaton a) : base(a, Character.MAX_CODE_POINT + 1)
    {
    }

    /// <summary>
    /// Returns true if the given string is accepted by this automaton.
    /// </summary>
    public virtual bool Run(string s)
    {
        int p = 0;
        int l = s.Length();
        for (int i = 0, cp = 0; i < l; i += Character.CharCount(cp))
        {
            p = Step(p, cp = s.CodePointAt(i));
            if (p == -1)
                return false;
        }

        return accept[p];
    }

    /// <summary>
    /// Returns true if the given string is accepted by this automaton
    /// </summary>
    public virtual bool Run(char[] s, int offset, int length)
    {
        int p = 0;
        int l = offset + length;
        for (int i = offset, cp = 0; i < l; i += Character.CharCount(cp))
        {
            p = Step(p, cp = Character.CodePointAt(s, i, l));
            if (p == -1)
                return false;
        }

        return accept[p];
    }
}