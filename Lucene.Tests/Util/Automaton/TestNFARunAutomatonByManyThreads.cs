using Lucene.Tests.Util;
using Lucene.Tests.Util.Automaton;

namespace Lucene.Util.Automaton;

/// <summary>
/// Many threads walk through one automaton, which is determinized while they do. Each of them gets the answers of the DFA. This test
/// is ours: Java takes a lock for each step.
/// </summary>
public class TestNFARunAutomatonByManyThreads : LuceneTestCase
{
    public virtual void TestAnswersOfTheDFA()
    {
        int rounds = AtLeast(200), threads = 4;
        for (int round = 0; round < rounds; round++)
        {
            Automaton nfa = new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.None).ToAutomaton();
            if (nfa.IsDeterministic)
            {
                continue;
            }

            Automaton dfa = Operations.Determinize(nfa, Operations.DefaultDeterminizeWorkLimit);
            AutomatonTestUtil.RandomAcceptedStrings accepted = Operations.IsEmpty(dfa) ? null : new AutomatonTestUtil.RandomAcceptedStrings(dfa);
            var texts = new (int[] Text, bool Accepted)[50];
            for (int i = 0; i < texts.Length; i++)
            {
                int[] text = accepted != null && i % 2 == 0 ? accepted.GetRandomAcceptedString(Random()) : Random().Ints(Random().NextInt(20), 0, Character.MaxCodePoint).ToArray();
                texts[i] = (text, Operations.Run(dfa, new IntsRef(text, 0, text.Length)));
            }

            NFARunAutomaton shared = new NFARunAutomaton(nfa);
            Exception failed = null;
            using Barrier start = new Barrier(threads);
            Thread[] all = new Thread[threads];
            for (int n = 0; n < threads; n++)
            {
                var random = new System.Random(Random().NextInt());
                bool walks = n % 2 == 1;
                all[n] = new Thread(() =>
                {
                    try
                    {
                        start.SignalAndWait();
                        if (walks)
                        {
                            Walk(shared);
                        }

                        for (int i = 0; i < texts.Length * 2; i++)
                        {
                            var (text, isAccepted) = texts[random.Next(texts.Length)];
                            AssertEquals(isAccepted, shared.Run(text));
                        }
                    }
                    catch (Exception e)
                    {
                        Volatile.Write(ref failed, e);
                    }
                });
                all[n].Start();
            }

            foreach (Thread thread in all)
            {
                thread.Join();
            }

            if (failed != null)
            {
                throw new InvalidOperationException("regExp: " + nfa.ToDot(), failed);
            }
        }
    }

    /// <summary>Goes through all transitions of the first states. A step with either end of one leads where it leads.</summary>
    private static void Walk(NFARunAutomaton shared)
    {
        HashSet<int> seen = [0];
        Queue<int> open = new Queue<int>(seen);
        Transition next = new Transition(), same = new Transition();
        while (open.TryDequeue(out int state) && seen.Count < 100)
        {
            int count = shared.InitTransition(state, next);
            AssertEquals(count, shared.GetNumTransitions(state));
            for (int i = 0; i < count; i++)
            {
                shared.GetNextTransition(next);
                shared.GetTransition(state, i, same);
                AssertEquals(next.ToString(), same.ToString());
                AssertEquals(next.Dest, shared.Step(state, next.Min));
                AssertEquals(next.Dest, shared.Step(state, next.Max));
                if (seen.Add(next.Dest))
                {
                    open.Enqueue(next.Dest);
                }
            }
        }
    }
}
