using static Org.Apache.Lucene.Util.Automaton.Operations;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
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
public class TestLevenshteinAutomata : LuceneTestCase
{
    public virtual void TestLev0()
    {
        AssertLev("", 0);
        AssertCharVectors(0);
    }

    public virtual void TestLev1()
    {
        AssertLev("", 1);
        AssertCharVectors(1);
    }

    public virtual void TestLev2()
    {
        AssertLev("", 2);
        AssertCharVectors(2);
    }

    // LUCENE-3094
    public virtual void TestNoWastedStates()
    {
        AssertFalse(Operations.HasDeadStatesFromInitial(new LevenshteinAutomata("abc", false).ToAutomaton(1)));
    }

    /// <summary>
    /// Tests all possible characteristic vectors for some n This exhaustively tests the parametric
    /// transitions tables.
    /// </summary>
    private void AssertCharVectors(int n)
    {
        int k = 2 * n + 1;
        // use k + 2 as the exponent: the formula generates different transitions
        // for w, w-1, w-2
        int limit = (int)(Math.Pow(2, k + 2));
        for (int i = 0; i < limit; i++)
        {
            string encoded = Convert.ToString(i, 2);
            AssertLev(encoded, n);
        }
    }

    /// <summary>
    /// Builds a DFA for some string, and checks all Lev automata up to some maximum distance.
    /// </summary>
    private void AssertLev(string s, int maxDistance)
    {
        LevenshteinAutomata builder = new LevenshteinAutomata(s, false);
        LevenshteinAutomata tbuilder = new LevenshteinAutomata(s, true);
        Org.Apache.Lucene.Util.Automaton.Automaton[] automata = new Org.Apache.Lucene.Util.Automaton.Automaton[maxDistance + 1];
        Org.Apache.Lucene.Util.Automaton.Automaton[] tautomata = new Org.Apache.Lucene.Util.Automaton.Automaton[maxDistance + 1];
        for (int n = 0; n < automata.Length; n++)
        {
            automata[n] = builder.ToAutomaton(n);
            tautomata[n] = tbuilder.ToAutomaton(n);
            AssertNotNull(automata[n]);
            AssertNotNull(tautomata[n]);
            AssertTrue(automata[n].IsDeterministic());
            AssertTrue(tautomata[n].IsDeterministic());
            AssertTrue(AutomatonTestUtil.IsFinite(automata[n]));
            AssertTrue(AutomatonTestUtil.IsFinite(tautomata[n]));
            AssertFalse(Operations.HasDeadStatesFromInitial(automata[n]));
            AssertFalse(Operations.HasDeadStatesFromInitial(tautomata[n]));
            // check that the dfa for n-1 accepts a subset of the dfa for n
            if (n > 0)
            {
                AssertTrue(AutomatonTestUtil.SubsetOf(Operations.RemoveDeadStates(automata[n - 1]), Operations.RemoveDeadStates(automata[n])));
                AssertTrue(AutomatonTestUtil.SubsetOf(Operations.RemoveDeadStates(automata[n - 1]), Operations.RemoveDeadStates(tautomata[n])));
                AssertTrue(AutomatonTestUtil.SubsetOf(Operations.RemoveDeadStates(tautomata[n - 1]), Operations.RemoveDeadStates(automata[n])));
                AssertTrue(AutomatonTestUtil.SubsetOf(Operations.RemoveDeadStates(tautomata[n - 1]), Operations.RemoveDeadStates(tautomata[n])));
                AssertNotSame(automata[n - 1], automata[n]);
            }

            // check that Lev(N) is a subset of LevT(N)
            AssertTrue(AutomatonTestUtil.SubsetOf(Operations.RemoveDeadStates(automata[n]), Operations.RemoveDeadStates(tautomata[n])));
            // special checks for specific n
            switch (n)
            {
                case 0:
                    // easy, matches the string itself
                    AssertTrue(AutomatonTestUtil.SameLanguage(Automata.MakeString(s), Operations.RemoveDeadStates(automata[0])));
                    AssertTrue(AutomatonTestUtil.SameLanguage(Automata.MakeString(s), Operations.RemoveDeadStates(tautomata[0])));
                    break;
                case 1:
                    // generate a lev1 naively, and check the accepted lang is the same.
                    AssertTrue(AutomatonTestUtil.SameLanguage(NaiveLev1(s), Operations.RemoveDeadStates(automata[1])));
                    AssertTrue(AutomatonTestUtil.SameLanguage(NaiveLev1T(s), Operations.RemoveDeadStates(tautomata[1])));
                    break;
                default:
                    AssertBruteForce(s, automata[n], n);
                    AssertBruteForceT(s, tautomata[n], n);
                    break;
            }
        }
    }

    /// <summary>
    /// Return an automaton that accepts all 1-character insertions, deletions, and substitutions of s.
    /// </summary>
    private Org.Apache.Lucene.Util.Automaton.Automaton NaiveLev1(string s)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString(s);
        a = Operations.Union(a, InsertionsOf(s));
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        a = Operations.Union(a, DeletionsOf(s));
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        a = Operations.Union(a, SubstitutionsOf(s));
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        return a;
    }

    /// <summary>
    /// Return an automaton that accepts all 1-character insertions, deletions, substitutions, and
    /// transpositions of s.
    /// </summary>
    private Org.Apache.Lucene.Util.Automaton.Automaton NaiveLev1T(string s)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = NaiveLev1(s);
        a = Operations.Union(a, TranspositionsOf(s));
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        return a;
    }

    /// <summary>
    /// Return an automaton that accepts all 1-character insertions of s (inserting one character)
    /// </summary>
    private Org.Apache.Lucene.Util.Automaton.Automaton InsertionsOf(string s)
    {
        IList<Org.Apache.Lucene.Util.Automaton.Automaton> list = new List();
        for (int i = 0; i <= s.Length(); i++)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString(s.Substring(0, i));
            a = Operations.Concatenate(a, Automata.MakeAnyChar());
            a = Operations.Concatenate(a, Automata.MakeString(s.Substring(i)));
            list.Add(a);
        }

        Org.Apache.Lucene.Util.Automaton.Automaton a = Operations.Union(list);
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        return a;
    }

    /// <summary>
    /// Return an automaton that accepts all 1-character deletions of s (deleting one character).
    /// </summary>
    private Org.Apache.Lucene.Util.Automaton.Automaton DeletionsOf(string s)
    {
        IList<Org.Apache.Lucene.Util.Automaton.Automaton> list = new List();
        for (int i = 0; i < s.Length(); i++)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString(s.Substring(0, i));
            a = Operations.Concatenate(a, Automata.MakeString(s.Substring(i + 1)));
            list.Add(a);
        }

        Org.Apache.Lucene.Util.Automaton.Automaton a = Operations.Union(list);
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        return a;
    }

    /// <summary>
    /// Return an automaton that accepts all 1-character substitutions of s (replacing one character)
    /// </summary>
    private Org.Apache.Lucene.Util.Automaton.Automaton SubstitutionsOf(string s)
    {
        IList<Org.Apache.Lucene.Util.Automaton.Automaton> list = new List();
        for (int i = 0; i < s.Length(); i++)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString(s.Substring(0, i));
            a = Operations.Concatenate(a, Automata.MakeAnyChar());
            a = Operations.Concatenate(a, Automata.MakeString(s.Substring(i + 1)));
            list.Add(a);
        }

        Org.Apache.Lucene.Util.Automaton.Automaton a = Operations.Union(list);
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        return a;
    }

    /// <summary>
    /// Return an automaton that accepts all transpositions of s (transposing two adjacent characters)
    /// </summary>
    private Org.Apache.Lucene.Util.Automaton.Automaton TranspositionsOf(string s)
    {
        if (s.Length() < 2)
        {
            return Automata.MakeEmpty();
        }

        IList<Org.Apache.Lucene.Util.Automaton.Automaton> list = new List();
        for (int i = 0; i < s.Length() - 1; i++)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(s, 0, i);
            sb.Append(s.CharAt(i + 1));
            sb.Append(s.CharAt(i));
            sb.Append(s, i + 2, s.Length());
            string st = sb.ToString();
            if (!st.Equals(s))
            {
                list.Add(Automata.MakeString(st));
            }
        }

        Org.Apache.Lucene.Util.Automaton.Automaton a = Operations.Union(list);
        a = MinimizationOperations.Minimize(a, DEFAULT_DETERMINIZE_WORK_LIMIT);
        return a;
    }

    private void AssertBruteForce(string input, Org.Apache.Lucene.Util.Automaton.Automaton dfa, int distance)
    {
        CharacterRunAutomaton ra = new CharacterRunAutomaton(dfa);
        int maxLen = input.Length() + distance + 1;
        int maxNum = (int)(Math.Pow(2, maxLen));
        for (int i = 0; i < maxNum; i++)
        {
            string encoded = Convert.ToString(i, 2);
            bool accepts = ra.Run(encoded);
            if (accepts)
            {
                AssertTrue(GetDistance(input, encoded) <= distance);
            }
            else
            {
                AssertTrue(GetDistance(input, encoded) > distance);
            }
        }
    }

    private void AssertBruteForceT(string input, Org.Apache.Lucene.Util.Automaton.Automaton dfa, int distance)
    {
        CharacterRunAutomaton ra = new CharacterRunAutomaton(dfa);
        int maxLen = input.Length() + distance + 1;
        int maxNum = (int)(Math.Pow(2, maxLen));
        for (int i = 0; i < maxNum; i++)
        {
            string encoded = Convert.ToString(i, 2);
            bool accepts = ra.Run(encoded);
            if (accepts)
            {
                AssertTrue(GetTDistance(input, encoded) <= distance);
            }
            else
            {
                AssertTrue(GetTDistance(input, encoded) > distance);
            }
        }
    }

    // *****************************
    // Compute Levenshtein distance: see
    // org.apache.commons.lang.StringUtils#getLevenshteinDistance(String, String)
    // *****************************
    private int GetDistance(string target, string other)
    {
        char[] sa;
        int n;
        // 'previous' cost array, horizontally
        int[] p;
        // cost array, horizontally
        int[] d;
        // placeholder to assist in swapping p and d
        int[] _d;
        sa = target.ToCharArray();
        n = sa.Length;
        p = new int[n + 1];
        d = new int[n + 1];
        int m = other.Length();
        if (n == 0 || m == 0)
        {
            if (n == m)
            {
                return 0;
            }
            else
            {
                return Math.Max(n, m);
            }
        }

        // indexes into strings s and t
        // iterates through s
        int i;
        // iterates through t
        int j;
        // jth character of t
        char t_j;
        // cost
        int cost;
        for (i = 0; i <= n; i++)
        {
            p[i] = i;
        }

        for (j = 1; j <= m; j++)
        {
            t_j = other.CharAt(j - 1);
            d[0] = j;
            for (i = 1; i <= n; i++)
            {
                cost = sa[i - 1] == t_j ? 0 : 1;
                // minimum of cell to the left+1, to the top+1, diagonally left and up +cost
                d[i] = Math.Min(Math.Min(d[i - 1] + 1, p[i] + 1), p[i - 1] + cost);
            }

            // copy current distance counts to 'previous row' distance counts
            _d = p;
            p = d;
            d = _d;
        }

        // our last action in the above loop was to switch d and p, so p now
        // actually has the most recent cost counts
        return Math.Abs(p[n]);
    }

    private int GetTDistance(string target, string other)
    {
        char[] sa;
        int n;
        // cost array
        int[][] d;
        sa = target.ToCharArray();
        n = sa.Length;
        int m = other.Length();
        d = new int[n + 1][m + 1];
        if (n == 0 || m == 0)
        {
            if (n == m)
            {
                return 0;
            }
            else
            {
                return Math.Max(n, m);
            }
        }

        // indexes into strings s and t
        // iterates through s
        int i;
        // iterates through t
        int j;
        // jth character of t
        char t_j;
        // cost
        int cost;
        for (i = 0; i <= n; i++)
        {
            d[i][0] = i;
        }

        for (j = 0; j <= m; j++)
        {
            d[0][j] = j;
        }

        for (j = 1; j <= m; j++)
        {
            t_j = other.CharAt(j - 1);
            for (i = 1; i <= n; i++)
            {
                cost = sa[i - 1] == t_j ? 0 : 1;
                // minimum of cell to the left+1, to the top+1, diagonally left and up +cost
                d[i][j] = Math.Min(Math.Min(d[i - 1][j] + 1, d[i][j - 1] + 1), d[i - 1][j - 1] + cost);
                // transposition
                if (i > 1 && j > 1 && target.CharAt(i - 1) == other.CharAt(j - 2) && target.CharAt(i - 2) == other.CharAt(j - 1))
                {
                    d[i][j] = Math.Min(d[i][j], d[i - 2][j - 2] + cost);
                }
            }
        }

        // our last action in the above loop was to switch d and p, so p now
        // actually has the most recent cost counts
        return Math.Abs(d[n][m]);
    }
}