using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;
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
public class TestCompiledAutomaton : LuceneTestCase
{
    private CompiledAutomaton Build(int determinizeWorkLimit, params string[] strings)
    {
        IList<BytesRef> terms = new List<BytesRef>();
        foreach (string s in strings)
        {
            terms.Add(new BytesRef(s));
        }

        Collections.Sort(terms);
        Lucene.Util.Automaton.Automaton a = Automata.MakeStringUnion(terms);
        return new CompiledAutomaton(a, true, false, false);
    }

    private void TestFloor(CompiledAutomaton c, string input, string expected)
    {
        BytesRef b = new BytesRef(input);
        BytesRef result = c.Floor(b, new BytesRefBuilder());
        if (expected == null)
        {
            AssertNull(result);
        }
        else
        {
            AssertNotNull(result);
            AssertEquals("actual=" + result.Utf8ToString() + " vs expected=" + expected + " (input=" + input + ")", result, new BytesRef(expected));
        }
    }

    private void TestTerms(int determinizeWorkLimit, string[] terms)
    {
        CompiledAutomaton c = Build(determinizeWorkLimit, terms);
        BytesRef[] termBytes = new BytesRef[terms.Length];
        for (int idx = 0; idx < terms.Length; idx++)
        {
            termBytes[idx] = new BytesRef(terms[idx]);
        }

        DummyArrays.Sort(termBytes);
        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: terms in unicode order");
            foreach (BytesRef t in termBytes)
            {
                DummySystem.@out.Println("  " + t.Utf8ToString());
            } // System.out.println(c.utf8.toDot());
        }

        for (int iter = 0; iter < 100 * RANDOM_MULTIPLIER; iter++)
        {
            string s = Random().NextInt(10) == 1 ? terms[Random().NextInt(terms.Length)] : RandomString();
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: floor(" + s + ")");
            }

            int loc = DummyArrays.BinarySearch(termBytes, new BytesRef(s));
            string expected;
            if (loc >= 0)
            {
                expected = s;
            }
            else
            {
                // term doesn't exist
                loc = -(loc + 1);
                if (loc == 0)
                {
                    expected = null;
                }
                else
                {
                    expected = termBytes[loc - 1].Utf8ToString();
                }
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("  expected=" + expected);
            }

            TestFloor(c, s, expected);
        }
    }

    public virtual void TestRandom()
    {
        int numTerms = AtLeast(400);
        HashSet<string> terms = new HashSet<string>();
        while (terms.Count != numTerms)
        {
            terms.Add(RandomString());
        }

        TestTerms(numTerms * 100, terms.ToArray<String[]>());
    }

    private string RandomString()
    {
        return TestUtil.RandomRealisticUnicodeString(Random());
    }

    public virtual void TestBasic()
    {
        CompiledAutomaton c = Build(Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, "fob", "foo", "goo");
        TestFloor(c, "goo", "goo");
        TestFloor(c, "ga", "foo");
        TestFloor(c, "g", "foo");
        TestFloor(c, "foc", "fob");
        TestFloor(c, "foz", "foo");
        TestFloor(c, "f", null);
        TestFloor(c, "", null);
        TestFloor(c, "aa", null);
        TestFloor(c, "zzz", "goo");
    }

    // LUCENE-6367
    public virtual void TestBinaryAll()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int state = a.CreateState();
        a.SetAccept(state, true);
        a.AddTransition(state, state, 0, 0xff);
        a.FinishState();
        CompiledAutomaton ca = new CompiledAutomaton(a, false, true, true);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.ALL, ca.type);
    }

    // LUCENE-6367
    public virtual void TestUnicodeAll()
    {
        Lucene.Util.Automaton.Automaton a = new Lucene.Util.Automaton.Automaton();
        int state = a.CreateState();
        a.SetAccept(state, true);
        a.AddTransition(state, state, 0, Character.MaxCodePoint);
        a.FinishState();
        CompiledAutomaton ca = new CompiledAutomaton(a, false, true, false);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.ALL, ca.type);
    }

    // LUCENE-6367
    public virtual void TestBinarySingleton()
    {
        // This is just ascii so we can pretend it's binary:
        Lucene.Util.Automaton.Automaton a = Automata.MakeString("foobar");
        CompiledAutomaton ca = new CompiledAutomaton(a, true, true, true);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.SINGLE, ca.type);
    }

    // LUCENE-6367
    public virtual void TestUnicodeSingleton()
    {
        Lucene.Util.Automaton.Automaton a = Automata.MakeString(TestUtil.RandomRealisticUnicodeString(Random()));
        CompiledAutomaton ca = new CompiledAutomaton(a, true, true, false);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.SINGLE, ca.type);
    }

    public virtual void TestNfaCompiledAutomatonEqualsAndHashCode()
    {
        Lucene.Util.Automaton.Automaton nfa1 = MakeSimpleNfa('a');
        Lucene.Util.Automaton.Automaton nfa2 = MakeSimpleNfa('a');
        AssertNotSame(nfa1, nfa2);
        CompiledAutomaton ca1 = new CompiledAutomaton(nfa1, false, true, true);
        CompiledAutomaton ca2 = new CompiledAutomaton(nfa2, false, true, true);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.NORMAL, ca1.type);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.NORMAL, ca2.type);
        AssertNotNull(ca1.nfaRunAutomaton);
        AssertNotNull(ca2.nfaRunAutomaton);
        AssertEquals(ca1, ca2);
        AssertEquals(ca1.GetHashCode(), ca2.GetHashCode());
    }

    public virtual void TestNfaCompiledAutomatonHashCodeIsStableForStructuralEquals()
    {
        CompiledAutomaton ca1 = new CompiledAutomaton(MakeSimpleNfa('z'), false, true, true);
        CompiledAutomaton ca2 = new CompiledAutomaton(MakeSimpleNfa('z'), false, true, true);
        CompiledAutomaton ca3 = new CompiledAutomaton(MakeSimpleNfa('z'), false, true, true);
        AssertEquals(ca1, ca2);
        AssertEquals(ca2, ca3);
        AssertEquals(ca1.GetHashCode(), ca2.GetHashCode());
        AssertEquals(ca2.GetHashCode(), ca3.GetHashCode());
    }

    public virtual void TestNfaCompiledAutomatonNotEquals()
    {
        CompiledAutomaton ca1 = new CompiledAutomaton(MakeSimpleNfa('a'), false, true, true);
        CompiledAutomaton ca2 = new CompiledAutomaton(MakeSimpleNfa('b'), false, true, true);
        AssertNotEquals(ca1, ca2);
    }

    public virtual void TestDfaCompiledAutomatonEqualsAndHashCode()
    {
        CompiledAutomaton ca1 = new CompiledAutomaton(MakeDeterministicNormalAutomaton('a', 'b'), false, false, true);
        CompiledAutomaton ca2 = new CompiledAutomaton(MakeDeterministicNormalAutomaton('a', 'b'), false, false, true);
        AssertNotNull(ca1.runAutomaton);
        AssertNotNull(ca2.runAutomaton);
        AssertNull(ca1.nfaRunAutomaton);
        AssertNull(ca2.nfaRunAutomaton);
        AssertEquals(ca1, ca2);
        AssertEquals(ca1.GetHashCode(), ca2.GetHashCode());
    }

    public virtual void TestDfaCompiledAutomatonNotEquals()
    {
        CompiledAutomaton ca1 = new CompiledAutomaton(MakeDeterministicNormalAutomaton('a', 'b'), false, false, true);
        CompiledAutomaton ca2 = new CompiledAutomaton(MakeDeterministicNormalAutomaton('a', 'c'), false, false, true);
        AssertNotEquals(ca1, ca2);
    }

    public virtual void TestDfaAndNfaCompiledAutomataAreNotEqual()
    {
        CompiledAutomaton dfa = new CompiledAutomaton(MakeDeterministicNormalAutomaton('a', 'b'), false, false, true);
        CompiledAutomaton nfa = new CompiledAutomaton(MakeSimpleNfa('a'), false, true, true);
        AssertNotNull(dfa.runAutomaton);
        AssertNull(dfa.nfaRunAutomaton);
        AssertNull(nfa.runAutomaton);
        AssertNotNull(nfa.nfaRunAutomaton);
        AssertNotEquals(dfa, nfa);
        AssertNotEquals(nfa, dfa);
    }

    public virtual void TestVisitUsesMatchingCallbackForNfaAutomaton()
    {
        CompiledAutomaton ca = new CompiledAutomaton(MakeSimpleNfa('a'), false, true, true);
        Query parent = new TermQuery(new Term("f", "x"));
        bool[] matchingCalled = new bool[1];
        QueryVisitor visitor = new AnonymousQueryVisitor(matchingCalled);
        ca.Visit(visitor, parent, "f");
        AssertTrue(matchingCalled[0]);
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        public override void ConsumeTermsMatching(Query query, string field, Func<ByteRunnable> automaton)
        {
            matchingCalled[0] = true;
            AssertNotNull(automaton.Get());
        }

        private readonly bool[] matchingCalled;
        public AnonymousQueryVisitor(bool[] matchingCalled)
        {
            this.matchingCalled = matchingCalled;
        }
    }

    public virtual void TestRamBytesUsed()
    {
        Lucene.Util.Automaton.Automaton a = Operations.Determinize(new RegExp(".*foo.*bar.*baz.*").ToAutomaton(), int.MaxValue);
        CompiledAutomaton ca = new CompiledAutomaton(a, false, true, false);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.NORMAL, ca.type);
        AssertNotNull(ca.runAutomaton);
        long reported = ca.RamBytesUsed();
        long actual = RamUsageTester.RamUsed(ca);
        AssertEquals((double)(actual), (double)(reported), (double)(actual) * 0.10);
    }

    private static Lucene.Util.Automaton.Automaton MakeSimpleNfa(char ch)
    {
        return MakeDeterministicNormalAutomaton(ch, ch);
    }

    private static Lucene.Util.Automaton.Automaton MakeDeterministicNormalAutomaton(char first, char second)
    {
        Lucene.Util.Automaton.Automaton automaton = new Lucene.Util.Automaton.Automaton();
        int start = automaton.CreateState();
        int accept1 = automaton.CreateState();
        int accept2 = automaton.CreateState();
        automaton.SetAccept(accept1, true);
        automaton.SetAccept(accept2, true);
        automaton.AddTransition(start, accept1, first, first);
        automaton.AddTransition(start, accept2, second, second);
        automaton.FinishState();
        return automaton;
    }
}