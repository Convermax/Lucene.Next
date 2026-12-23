using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Analysis.Hunspell;
internal class TrigramAutomaton
{
    private static readonly int N = 3;
    private readonly CharacterRunAutomaton automaton;
    private readonly int[] state2Score;
    private readonly FixedBitSet countedSubstrings;
    private readonly char minChar, maxChar;
    internal TrigramAutomaton(string s1)
    {
        Dictionary<string, int> substringCounts = new Dictionary<string, int>();
        Automaton.Builder builder = new Automaton.Builder(s1.Length * N, s1.Length * N);
        int initialState = builder.CreateState();
        minChar = (char)(s1.Min());
        maxChar = (char)(s1.Max());
        for (int start = 0; start < s1.Length; start++)
        {
            int limit = Math.Min(s1.Length, start + N);
            for (int end = start + 1; end <= limit; end++)
            {
                substringCounts.Merge(s1.Substring(start, end - start), 1, (x, y) => x+y);
            }

            int state = initialState;
            for (int i = start; i < limit; i++)
            {
                int next = builder.CreateState();
                builder.AddTransition(state, next, s1.CharAt(i) - minChar);
                state = next;
            }
        }

        automaton = new CharacterRunAutomaton(Operations.Determinize(builder.Finish(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
        state2Score = new int[automaton.GetSize()];
        foreach (KeyValuePair<string, int> entry in substringCounts.EntrySet())
        {
            int state = RunAutomatonOnStringChars(entry.GetKey());
            if (Asserts.Enabled && !(state2Score[state] == 0))
                throw new InvalidOperationException("state2Score[state]==0");
            state2Score[state] = entry.GetValue();
        }

        countedSubstrings = new FixedBitSet(state2Score.Length);
    }

    private int RunAutomatonOnStringChars(string s)
    {
        int state = 0;
        for (int i = 0; i < s.Length; i++)
        {
            state = automaton.Step(state, s.CharAt(i) - minChar);
        }

        return state;
    }

    internal virtual int NgramScore(ICharSequence s2)
    {
        countedSubstrings.Clear();
        int score = 0;
        // states of running the automaton on substrings [i-1, i) and [i-2, i)
        int state1 = -1, state2 = -1;
        int limit = s2.Length;
        for (int i = 0; i < limit; i++)
        {
            char c = s2.CharAt(i);
            if (c < minChar || c > maxChar)
            {
                state1 = state2 = -1;
                continue;
            }

            c -= minChar;
            int state3 = state2 <= 0 ? 0 : automaton.Step(state2, c);
            if (state3 > 0)
            {
                score += SubstringScore(state3, countedSubstrings);
            }

            state2 = state1 <= 0 ? 0 : automaton.Step(state1, c);
            if (state2 > 0)
            {
                score += SubstringScore(state2, countedSubstrings);
            }

            state1 = automaton.Step(0, c);
            if (state1 > 0)
            {
                score += SubstringScore(state1, countedSubstrings);
            }
        }

        return score;
    }

    private int SubstringScore(int state, FixedBitSet countedSubstrings)
    {
        if (countedSubstrings.GetAndSet(state))
            return 0;
        int score = state2Score[state];
        if (Asserts.Enabled && !(score > 0))
            throw new InvalidOperationException("score>0");
        return score;
    }
}