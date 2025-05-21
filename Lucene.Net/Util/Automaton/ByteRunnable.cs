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
public interface ByteRunnable
{
    /// <summary>
    /// Returns the state obtained by reading the given char from the given state. Returns -1 if not
    /// obtaining any such state.
    /// </summary>
    /// <param name = "state">the last state</param>
    /// <param name = "c">the input codepoint</param>
    /// <returns>the next state, -1 if no such transaction</returns>
    int Step(int state, int c);
    /// <summary>
    /// Returns acceptance status for given state.
    /// </summary>
    /// <param name = "state">the state</param>
    /// <returns>whether the state is accepted</returns>
    bool IsAccept(int state);
    /// <summary>
    /// Returns number of states this automaton has, note this may not be an accurate number in case of
    /// NFA
    /// </summary>
    /// <returns>number of states</returns>
    int GetSize();
    /// <summary>
    /// Returns true if the given byte array is accepted by this automaton
    /// </summary>
    bool Run(byte[] s, int offset, int length)
    {
        int p = 0;
        int l = offset + length;
        for (int i = offset; i < l; i++)
        {
            p = Step(p, s[i] & 0xFF);
            if (p == -1)
                return false;
        }

        return IsAccept(p);
    }
}