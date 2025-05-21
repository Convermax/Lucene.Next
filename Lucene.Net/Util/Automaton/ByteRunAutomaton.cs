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
public class ByteRunAutomaton : RunAutomaton, ByteRunnable
{
    /// <summary>
    /// Converts incoming automaton to byte-based (UTF32ToUTF8) first
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the automaton is not deterministic</exception>
    public ByteRunAutomaton(Org.Apache.Lucene.Util.Automaton.Automaton a) : this(a, false)
    {
    }

    /// <summary>
    /// expert: if isBinary is true, the input is already byte-based
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if the automaton is not deterministic</exception>
    public ByteRunAutomaton(Org.Apache.Lucene.Util.Automaton.Automaton a, bool isBinary) : base(isBinary ? a : Convert(a), 256)
    {
    }

    internal static Org.Apache.Lucene.Util.Automaton.Automaton Convert(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        if (!a.IsDeterministic())
        {
            throw new ArgumentException("Automaton must be deterministic");
        }

        // we checked the input is a DFA, according to mike this determinization is contained :)
        return Operations.Determinize(new UTF32ToUTF8().Convert(a), int.MaxValue);
    }
}