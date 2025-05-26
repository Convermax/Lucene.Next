using Org.Apache.Lucene.Tests.Util;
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
public class TestCompiledAutomaton : LuceneTestCase
{
    private CompiledAutomaton Build(int determinizeWorkLimit, params string[] strings)
    {
        IList<BytesRef> terms = new List();
        foreach (string s in strings)
        {
            terms.Add(new BytesRef(s));
        }

        Collections.Sort(terms);
        Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeStringUnion(terms);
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
            System.@out.Println("\nTEST: terms in unicode order");
            foreach (BytesRef t in termBytes)
            {
                System.@out.Println("  " + t.Utf8ToString());
            } // System.out.println(c.utf8.toDot());
        }

        for (int iter = 0; iter < 100 * RANDOM_MULTIPLIER; iter++)
        {
            string s = Random().NextInt(10) == 1 ? terms[Random().NextInt(terms.Length)] : RandomString();
            if (VERBOSE)
            {
                System.@out.Println("\nTEST: floor(" + s + ")");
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
                System.@out.Println("  expected=" + expected);
            }

            TestFloor(c, s, expected);
        }
    }

    public virtual void TestRandom()
    {
        int numTerms = AtLeast(400);
        HashSet<string> terms = new HashSet();
        while (terms.Count != numTerms)
        {
            terms.Add(RandomString());
        }

        TestTerms(numTerms * 100, terms.ToArray(new string[terms.Count]));
    }

    private string RandomString()
    {
        // return _TestUtil.randomSimpleString(random);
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
        Org.Apache.Lucene.Util.Automaton.Automaton a = new Org.Apache.Lucene.Util.Automaton.Automaton();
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
        Org.Apache.Lucene.Util.Automaton.Automaton a = new Org.Apache.Lucene.Util.Automaton.Automaton();
        int state = a.CreateState();
        a.SetAccept(state, true);
        a.AddTransition(state, state, 0, Character.MAX_CODE_POINT);
        a.FinishState();
        CompiledAutomaton ca = new CompiledAutomaton(a, false, true, false);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.ALL, ca.type);
    }

    // LUCENE-6367
    public virtual void TestBinarySingleton()
    {
        // This is just ascii so we can pretend it's binary:
        Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString("foobar");
        CompiledAutomaton ca = new CompiledAutomaton(a, true, true, true);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.SINGLE, ca.type);
    }

    // LUCENE-6367
    public virtual void TestUnicodeSingleton()
    {
        Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString(TestUtil.RandomRealisticUnicodeString(Random()));
        CompiledAutomaton ca = new CompiledAutomaton(a, true, true, false);
        AssertEquals(CompiledAutomaton.AUTOMATON_TYPE.SINGLE, ca.type);
    }
}