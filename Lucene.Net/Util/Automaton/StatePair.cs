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
public class StatePair
{
    // only mike knows what it does (do not expose)
    internal int s;
    /// <summary>
    /// first state
    /// </summary>
    public readonly int s1;
    /// <summary>
    /// second state
    /// </summary>
    public readonly int s2;
    internal StatePair(int s, int s1, int s2)
    {
        this.s = s;
        this.s1 = s1;
        this.s2 = s2;
    }

    /// <summary>
    /// Constructs a new state pair.
    /// </summary>
    /// <param name = "s1">first state</param>
    /// <param name = "s2">second state</param>
    public StatePair(int s1, int s2)
    {
        this.s1 = s1;
        this.s2 = s2;
        this.s = -1;
    }

    /// <summary>
    /// Checks for equality.
    /// </summary>
    /// <param name = "obj">object to compare with</param>
    /// <returns>true if <code>obj</code> represents the same pair of states as this pair</returns>
    public override bool Equals(object obj)
    {
        if (obj is StatePair)
        {
            StatePair p = (StatePair)(obj);
            return p.s1 == s1 && p.s2 == s2;
        }
        else
        {
            return false;
        }
    }

    /// <summary>
    /// Returns hash code.
    /// </summary>
    /// <returns>hash code</returns>
    public override int GetHashCode()
    {
        // Don't use s1 ^ s2 since it's vulnerable to the case where s1 == s2 always --> hashCode = 0,
        // e.g. if you call AutomatonTestUtil.sameLanguage,
        // passing the same automaton against itself:
        return s1 * 31 + s2;
    }

    public override string ToString()
    {
        return "StatePair(s1=" + s1 + " s2=" + s2 + ")";
    }
}