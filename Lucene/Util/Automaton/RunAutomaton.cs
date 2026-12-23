using Lucene.Util;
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

namespace Lucene.Util.Automaton;
public abstract class RunAutomaton : Accountable
{
    private static readonly long BASE_RAM_BYTES = RamUsageEstimator.ShallowSizeOfInstance(typeof(RunAutomaton));
    internal readonly Lucene.Util.Automaton.Automaton automaton;
    internal readonly int alphabetSize;
    internal readonly int size;
    internal readonly FixedBitSet accept;
    // delta(state,c) = transitions[state*points.length +
    internal readonly int[] transitions;
    // getCharClass(c)]
    // char interval start points
    internal readonly int[] points;
    // map from char number to class
    internal readonly int[] classmap;
    /// <summary>
    /// Constructs a new <code>RunAutomaton</code> from a deterministic <code>Automaton</code>.
    /// </summary>
    /// <param name = "a">an automaton</param>
    /// <exception cref = "IllegalArgumentException">if the automaton is not deterministic</exception>
    protected RunAutomaton(Lucene.Util.Automaton.Automaton a, int alphabetSize)
    {
        this.alphabetSize = alphabetSize;
        if (!a.IsDeterministic())
        {
            throw new ArgumentException("Automaton must be deterministic");
        }

        this.automaton = a;
        points = a.GetStartPoints();
        size = Math.Max(1, a.GetNumStates());
        accept = new FixedBitSet(size);
        transitions = new int[size * points.Length];
        DummyArrays.Fill(transitions, -1);
        Transition transition = new Transition();
        for (int n = 0; n < size; n++)
        {
            if (a.IsAccept(n))
            {
                accept.Set(n);
            }

            transition.source = n;
            transition.transitionUpto = -1;
            for (int c = 0; c < points.Length; c++)
            {
                int dest = a.Next(transition, points[c]);
                if (Asserts.Enabled && !(dest == -1 || dest < size))
                    throw new InvalidOperationException("dest==-1||dest<size");
                transitions[n * points.Length + c] = dest;
            }
        }

        /*
         * Set alphabet table for optimal run performance.
         */
        classmap = new int[Math.Min(256, alphabetSize)];
        int i = 0;
        for (int j = 0; j < classmap.Length; j++)
        {
            if (i + 1 < points.Length && j == points[i + 1])
            {
                i++;
            }

            classmap[j] = i;
        }
    }

    /// <summary>
    /// Returns a string representation of this automaton.
    /// </summary>
    public override string ToString()
    {
        StringBuilder b = new StringBuilder();
        b.Append("initial state: 0\n");
        for (int i = 0; i < size; i++)
        {
            b.Append("state ").Append(i);
            if (accept[i])
                b.Append(" [accept]:\n");
            else
                b.Append(" [reject]:\n");
            for (int j = 0; j < points.Length; j++)
            {
                int k = transitions[i * points.Length + j];
                if (k != -1)
                {
                    int min = points[j];
                    int max;
                    if (j + 1 < points.Length)
                        max = (points[j + 1] - 1);
                    else
                        max = alphabetSize;
                    b.Append(" ");
                    Automaton.AppendCharString(min, b);
                    if (min != max)
                    {
                        b.Append("-");
                        Automaton.AppendCharString(max, b);
                    }

                    b.Append(" -> ").Append(k).Append("\n");
                }
            }
        }

        return b.ToString();
    }

    /// <summary>
    /// Returns number of states in automaton.
    /// </summary>
    public int GetSize()
    {
        return size;
    }

    /// <summary>
    /// Returns acceptance status for given state.
    /// </summary>
    /// <param name = "state">the state</param>
    /// <returns>whether the state is accepted</returns>
    public bool IsAccept(int state)
    {
        return accept[state];
    }

    /// <summary>
    /// Returns array of codepoint class interval start points. The array should not be modified by the
    /// caller.
    /// </summary>
    public int[] GetCharIntervals()
    {
        return (int[])points.Clone();
    }

    /// <summary>
    /// Gets character class of given codepoint
    /// </summary>
    internal int GetCharClass(int c)
    {
        // binary search
        int a = 0;
        int b = points.Length;
        while (b - a > 1)
        {
            int d = (a + b) >>> 1;
            if (points[d] > c)
                b = d;
            else if (points[d] < c)
                a = d;
            else
                return d;
        }

        return a;
    }

    /// <summary>
    /// Returns the state obtained by reading the given char from the given state. Returns -1 if not
    /// obtaining any such state. (If the original <code>Automaton</code> had no dead states, -1 is
    /// returned here if and only if a dead state is entered in an equivalent automaton with a total
    /// transition function.)
    /// </summary>
    public int Step(int state, int c)
    {
        if (Asserts.Enabled && !(c < alphabetSize))
            throw new InvalidOperationException("c<alphabetSize");
        if (c >= classmap.Length)
        {
            return transitions[state * points.Length + GetCharClass(c)];
        }
        else
        {
            return transitions[state * points.Length + classmap[c]];
        }
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int result = 1;
        result = prime * result + alphabetSize;
        result = prime * result + points.Length;
        result = prime * result + size;
        return result;
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null)
            return false;
        if (GetType() != obj.GetType())
            return false;
        RunAutomaton other = (RunAutomaton)(obj);
        if (alphabetSize != other.alphabetSize)
            return false;
        if (size != other.size)
            return false;
        if (!DummyArrays.Equals(points, other.points))
            return false;
        if (!accept.Equals(other.accept))
            return false;
        if (!DummyArrays.Equals(transitions, other.transitions))
            return false;
        return true;
    }

    public virtual long RamBytesUsed()
    {
        return BASE_RAM_BYTES + accept.RamBytesUsed() + RamUsageEstimator.SizeOfObject(automaton) + RamUsageEstimator.SizeOfObject(classmap) + RamUsageEstimator.SizeOfObject(points) + RamUsageEstimator.SizeOfObject(transitions);
    }
}