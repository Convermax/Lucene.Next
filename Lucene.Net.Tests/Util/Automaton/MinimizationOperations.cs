using Org.Apache.Lucene.Internal.Hppc;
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
public sealed class MinimizationOperations
{
    private MinimizationOperations()
    {
    }

    /// <summary>
    /// Minimizes (and determinizes if not already deterministic) the given automaton using Hopcroft's
    /// algorithm.
    /// </summary>
    /// <param name = "determinizeWorkLimit">maximum effort to spend determinizing the automaton. Set higher to
    ///     allow more complex queries and lower to prevent memory exhaustion. Use {@link
    ///     Operations#DEFAULT_DETERMINIZE_WORK_LIMIT} as a decent default if you don't otherwise know
    ///     what to specify.</param>
    public static Org.Apache.Lucene.Util.Automaton.Automaton Minimize(Org.Apache.Lucene.Util.Automaton.Automaton a, int determinizeWorkLimit)
    {
        if (a.GetNumStates() == 0 || (a.IsAccept(0) == false && a.GetNumTransitions(0) == 0))
        {
            // Fastmatch for common case
            return new Org.Apache.Lucene.Util.Automaton.Automaton();
        }

        a = Operations.Determinize(a, determinizeWorkLimit);
        // a.writeDot("adet");
        if (a.GetNumTransitions(0) == 1)
        {
            Transition t = new Transition();
            a.GetTransition(0, 0, t);
            if (t.dest == 0 && t.min == Character.MIN_CODE_POINT && t.max == Character.MAX_CODE_POINT)
            {
                // Accepts all strings
                return a;
            }
        }

        a = Operations.Totalize(a);
        // a.writeDot("atot");
        // initialize data structures
        int[] sigma = a.GetStartPoints();
        int sigmaLen = sigma.Length, statesLen = a.GetNumStates();
        IntArrayList[][] reverse = new IntArrayList[statesLen][sigmaLen];
        IntHashSet[] partition = new IntHashSet[statesLen];
        IntArrayList[] splitblock = new IntArrayList[statesLen];
        int[] block = new int[statesLen];
        StateList[][] active = new StateList[statesLen][sigmaLen];
        StateListNode[][] active2 = new StateListNode[statesLen][sigmaLen];
        LinkedList<IntPair> pending = new LinkedList();
        Org.Apache.Lucene.Util.BitSet pending2 = new Org.Apache.Lucene.Util.BitSet(sigmaLen * statesLen);
        Org.Apache.Lucene.Util.BitSet split = new Org.Apache.Lucene.Util.BitSet(statesLen), refine = new Org.Apache.Lucene.Util.BitSet(statesLen), refine2 = new Org.Apache.Lucene.Util.BitSet(statesLen);
        for (int q = 0; q < statesLen; q++)
        {
            splitblock[q] = new IntArrayList();
            partition[q] = new IntHashSet();
            for (int x = 0; x < sigmaLen; x++)
            {
                active[q][x] = StateList.EMPTY;
            }
        }

        // find initial partition and reverse edges
        Transition transition = new Transition();
        for (int q = 0; q < statesLen; q++)
        {
            int j = a.IsAccept(q) ? 0 : 1;
            partition[j].Add(q);
            block[q] = j;
            transition.source = q;
            transition.transitionUpto = -1;
            for (int x = 0; x < sigmaLen; x++)
            {
                IntArrayList[] r = reverse[a.Next(transition, sigma[x])];
                if (r[x] == null)
                {
                    r[x] = new IntArrayList();
                }

                r[x].Add(q);
            }
        }

        // initialize active sets
        for (int j = 0; j <= 1; j++)
        {
            for (int x = 0; x < sigmaLen; x++)
            {
                foreach (IntCursor qCursor in partition[j])
                {
                    int q = qCursor.value;
                    if (reverse[q][x] != null)
                    {
                        StateList stateList = active[j][x];
                        if (stateList == StateList.EMPTY)
                        {
                            stateList = new StateList();
                            active[j][x] = stateList;
                        }

                        active2[q][x] = stateList.Add(q);
                    }
                }
            }
        }

        // initialize pending
        for (int x = 0; x < sigmaLen; x++)
        {
            int j = (active[0][x].size <= active[1][x].size) ? 0 : 1;
            pending.Add(new IntPair(j, x));
            pending2.Set(x * statesLen + j);
        }

        // process pending until fixed point
        int k = 2;
        // System.out.println("start min");
        while (!pending.IsEmpty())
        {
            // System.out.println("  cycle pending");
            IntPair ip = pending.RemoveFirst();
            int p = ip.n1;
            int x = ip.n2;
            // System.out.println("    pop n1=" + ip.n1 + " n2=" + ip.n2);
            pending2.Clear(x * statesLen + p);
            // find states that need to be split off their blocks
            for (StateListNode m = active[p][x].first; m != null; m = m.next)
            {
                IntArrayList r = reverse[m.q][x];
                if (r != null)
                {
                    foreach (IntCursor iCursor in r)
                    {
                        int i = iCursor.value;
                        if (!split[i])
                        {
                            split.Set(i);
                            int j = block[i];
                            splitblock[j].Add(i);
                            if (!refine2[j])
                            {
                                refine2.Set(j);
                                refine.Set(j);
                            }
                        }
                    }
                }
            }

            // refine blocks
            for (int j = refine.NextSetBit(0); j >= 0; j = refine.NextSetBit(j + 1))
            {
                IntArrayList sb = splitblock[j];
                if (sb.Count() < partition[j].Count())
                {
                    IntHashSet b1 = partition[j];
                    IntHashSet b2 = partition[k];
                    foreach (IntCursor iCursor in sb)
                    {
                        int s = iCursor.value;
                        b1.Remove(s);
                        b2.Add(s);
                        block[s] = k;
                        for (int c = 0; c < sigmaLen; c++)
                        {
                            StateListNode sn = active2[s][c];
                            if (sn != null && sn.sl == active[j][c])
                            {
                                sn.Remove();
                                StateList stateList = active[k][c];
                                if (stateList == StateList.EMPTY)
                                {
                                    stateList = new StateList();
                                    active[k][c] = stateList;
                                }

                                active2[s][c] = stateList.Add(s);
                            }
                        }
                    }

                    // update pending
                    for (int c = 0; c < sigmaLen; c++)
                    {
                        int aj = active[j][c].size, ak = active[k][c].size, ofs = c * statesLen;
                        if (!pending2[ofs + j] && 0 < aj && aj <= ak)
                        {
                            pending2.Set(ofs + j);
                            pending.Add(new IntPair(j, c));
                        }
                        else
                        {
                            pending2.Set(ofs + k);
                            pending.Add(new IntPair(k, c));
                        }
                    }

                    k++;
                }

                refine2.Clear(j);
                foreach (IntCursor iCursor in sb)
                {
                    int s = iCursor.value;
                    split.Clear(s);
                }

                sb.Clear();
            }

            refine.Clear();
        }

        Org.Apache.Lucene.Util.Automaton.Automaton result = new Org.Apache.Lucene.Util.Automaton.Automaton();
        Transition t = new Transition();
        // System.out.println("  k=" + k);
        // make a new state for each equivalence class, set initial state
        int[] stateMap = new int[statesLen];
        int[] stateRep = new int[k];
        result.CreateState();
        // System.out.println("min: k=" + k);
        for (int n = 0; n < k; n++)
        {
            bool isInitial = partition[n].Contains(0);
            int newState;
            if (isInitial)
            {
                // System.out.println("    isInitial!");
                newState = 0;
            }
            else
            {
                newState = result.CreateState();
            }

            foreach (IntCursor qCursor in partition[n])
            {
                int q = qCursor.value;
                stateMap[q] = newState;
                // System.out.println("      q=" + q + " isAccept?=" + a.isAccept(q));
                result.SetAccept(newState, a.IsAccept(q));
                // select representative
                stateRep[newState] = q;
            }
        }

        // build transitions and set acceptance
        for (int n = 0; n < k; n++)
        {
            int numTransitions = a.InitTransition(stateRep[n], t);
            for (int i = 0; i < numTransitions; i++)
            {
                a.GetNextTransition(t);
                // System.out.println("  add trans");
                result.AddTransition(n, stateMap[t.dest], t.min, t.max);
            }
        }

        result.FinishState();
        return Operations.RemoveDeadStates(result);
    }

    record IntPair(int n1, int n2)
    {
    }

    internal sealed class StateList
    {
        // Empty list that should never be mutated, used as a memory saving optimization instead of null
        // so we don't need to branch the read path in #minimize
        internal static readonly StateList EMPTY = new StateList();
        internal int size;
        internal StateListNode first, last;
        internal StateListNode Add(int q)
        {
            if (!(this != EMPTY))
                Debug.Fail("this!=EMPTY");
            return new StateListNode(q, this);
        }
    }

    internal sealed class StateListNode
    {
        internal readonly int q;
        internal StateListNode next, prev;
        internal readonly StateList sl;
        internal StateListNode(int q, StateList sl)
        {
            this.q = q;
            this.sl = sl;
            if (sl.size++ == 0)
                sl.first = sl.last = this;
            else
            {
                sl.last.next = this;
                prev = sl.last;
                sl.last = this;
            }
        }

        internal void Remove()
        {
            sl.size--;
            if (sl.first == this)
                sl.first = next;
            else
                prev.next = next;
            if (sl.last == this)
                sl.last = prev;
            else
                next.prev = prev;
        }
    }
}
