using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
using Org.Apache.Lucene.Util;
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
public class TestNFARunAutomaton : LuceneTestCase
{
    private static readonly string FIELD = "field";
    public virtual void TestRamUsageEstimation()
    {
        RegExp regExp = new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.NONE);
        Org.Apache.Lucene.Util.Automaton.Automaton nfa = regExp.ToAutomaton();
        NFARunAutomaton runAutomaton = new NFARunAutomaton(nfa);
        long estimation = runAutomaton.RamBytesUsed();
        long actual = RamUsageTester.RamUsed(runAutomaton);
        DummyAssert.AssertEquals((double)(actual), (double)(estimation), (double)(actual) * 0.3);
    }

    public virtual void TestWithRandomRegex()
    {
        for (int i = 0; i < 100; i++)
        {
            RegExp regExp = new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.NONE);
            Org.Apache.Lucene.Util.Automaton.Automaton nfa = regExp.ToAutomaton();
            if (nfa.IsDeterministic())
            {
                i--;
                continue;
            }

            Org.Apache.Lucene.Util.Automaton.Automaton dfa = Operations.Determinize(nfa, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
            NFARunAutomaton candidate = new NFARunAutomaton(nfa);
            AutomatonTestUtil.RandomAcceptedStrings randomStringGen;
            try
            {
                randomStringGen = new AutomatonTestUtil.RandomAcceptedStrings(dfa);
            }
            catch (ArgumentException e)
            {
                i--;
                // sometimes the automaton accept nothing and throw this exception
                continue;
            }

            for (int round = 0; round < 20; round++)
            {
                // test order of accepted strings and random (likely rejected) strings alternatively to make
                // sure caching system works correctly
                if (Random().NextBoolean())
                {
                    TestAcceptedString(regExp, randomStringGen, candidate, 10);
                    TestRandomString(regExp, dfa, candidate, 10);
                }
                else
                {
                    TestRandomString(regExp, dfa, candidate, 10);
                    TestAcceptedString(regExp, randomStringGen, candidate, 10);
                }
            }
        }
    }

    public virtual void TestRandomAccessTransition()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton nfa = new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.NONE).ToAutomaton();
        while (nfa.IsDeterministic())
        {
            nfa = new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.NONE).ToAutomaton();
        }

        NFARunAutomaton runAutomaton1, runAutomaton2;
        runAutomaton1 = new NFARunAutomaton(nfa);
        runAutomaton2 = new NFARunAutomaton(nfa);
        AssertRandomAccessTransition(runAutomaton1, runAutomaton2, 0, new HashSet());
    }

    private void AssertRandomAccessTransition(NFARunAutomaton automaton1, NFARunAutomaton automaton2, int state, HashSet<int> visited)
    {
        if (visited.Contains(state))
        {
            return;
        }

        visited.Add(state);
        Transition t1 = new Transition();
        Transition t2 = new Transition();
        automaton1.InitTransition(state, t1);
        if (Random().NextBoolean())
        {
            // init is not really necessary for t2
            automaton2.InitTransition(state, t2);
        }

        int numStates = automaton2.GetNumTransitions(state);
        for (int i = 0; i < numStates; i++)
        {
            automaton1.GetNextTransition(t1);
            automaton2.GetTransition(state, i, t2);
            AssertEquals(t1.ToString(), t2.ToString());
            AssertRandomAccessTransition(automaton1, automaton2, t1.dest, visited);
        }
    }

    public virtual void TestRandomAutomatonQuery()
    {
        int docNum = 50;
        int automatonNum = 50;
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        HashSet<string> vocab = new HashSet();
        HashSet<string> perDocVocab = new HashSet();
        for (int i = 0; i < docNum; i++)
        {
            perDocVocab.Clear();
            int termNum = Random().NextInt(20) + 30;
            while (perDocVocab.Count < termNum)
            {
                string randomString;
                while ((randomString = TestUtil.RandomUnicodeString(Random())).Length() == 0)
                {
                }

                perDocVocab.Add(randomString);
                vocab.Add(randomString);
            }

            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            document.Add(NewTextField(FIELD, perDocVocab.Stream().Reduce("", ((s1, s2) => s1 + " " + s2)), Field.Store.NO));
            writer.AddDocument(document);
        }

        writer.Commit();
        IndexReader reader = DirectoryReader.Open(directory);
        IndexSearcher searcher = new IndexSearcher(reader);
        HashSet<string> foreignVocab = new HashSet();
        while (foreignVocab.Count < vocab.Count)
        {
            string randomString;
            while ((randomString = TestUtil.RandomUnicodeString(Random())).Length() == 0)
            {
            }

            foreignVocab.Add(randomString);
        }

        List<string> vocabList = new List(vocab);
        List<string> foreignVocabList = new List(foreignVocab);
        HashSet<string> perQueryVocab = new HashSet();
        for (int i = 0; i < automatonNum; i++)
        {
            perQueryVocab.Clear();
            int termNum = Random().NextInt(40) + 30;
            while (perQueryVocab.Count < termNum)
            {
                if (Random().NextBoolean())
                {
                    perQueryVocab.Add(vocabList[Random().NextInt(vocabList.Count)]);
                }
                else
                {
                    perQueryVocab.Add(foreignVocabList[Random().NextInt(foreignVocabList.Count)]);
                }
            }

            Org.Apache.Lucene.Util.Automaton.Automaton a = null;
            foreach (string term in perQueryVocab)
            {
                if (a == null)
                {
                    a = Automata.MakeString(term);
                }
                else
                {
                    a = Operations.Union(a, Automata.MakeString(term));
                }
            }

            if (a.IsDeterministic())
            {
                i--;
                continue;
            }

            AutomatonQuery dfaQuery = new AutomatonQuery(new Term(FIELD), Operations.Determinize(a, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT));
            AutomatonQuery nfaQuery = new AutomatonQuery(new Term(FIELD), a);
            AssertNotNull(nfaQuery.GetCompiled().nfaRunAutomaton);
            AssertEquals(searcher.Count(dfaQuery), searcher.Count(nfaQuery));
        }

        reader.Dispose();
        writer.Dispose();
        directory.Dispose();
    }

    private void TestAcceptedString(RegExp regExp, AutomatonTestUtil.RandomAcceptedStrings randomStringGen, NFARunAutomaton candidate, int repeat)
    {
        for (int n = 0; n < repeat; n++)
        {
            int[] acceptedString = randomStringGen.GetRandomAcceptedString(Random());
            AssertTrue("regExp: " + regExp + " testString: " + DummyArrays.ToString(acceptedString), candidate.Run(acceptedString));
        }
    }

    private void TestRandomString(RegExp regExp, Org.Apache.Lucene.Util.Automaton.Automaton dfa, NFARunAutomaton candidate, int repeat)
    {
        for (int n = 0; n < repeat; n++)
        {
            int[] randomString = Random().Ints(Random().NextInt(50), 0, Character.MAX_CODE_POINT).ToArray();
            AssertEquals("regExp: " + regExp + " testString: " + DummyArrays.ToString(randomString), Operations.Run(dfa, new IntsRef(randomString, 0, randomString.Length)), candidate.Run(randomString));
        }
    }
}