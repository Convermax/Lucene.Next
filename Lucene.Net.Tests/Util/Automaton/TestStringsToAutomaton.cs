using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Tests.Util.Automaton;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Fst;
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
public class TestStringsToAutomaton : LuceneTestCase
{
    public virtual void TestBasic()
    {
        IList<BytesRef> terms = BasicTerms();
        Collections.Sort(terms);
        Org.Apache.Lucene.Util.Automaton.Automaton a = Build(terms, false);
        CheckAutomaton(terms, a, false);
        CheckMinimized(a);
    }

    public virtual void TestBasicBinary()
    {
        IList<BytesRef> terms = BasicTerms();
        Collections.Sort(terms);
        Org.Apache.Lucene.Util.Automaton.Automaton a = Build(terms, true);
        CheckAutomaton(terms, a, true);
        CheckMinimized(a);
    }

    public virtual void TestRandomMinimized()
    {
        int iters = RandomizedTest.IsNightly() ? 20 : 5;
        for (int i = 0; i < iters; i++)
        {
            bool buildBinary = Random().NextBoolean();
            int size = Random().NextInt(2, 50);
            HashSet<BytesRef> terms = new HashSet();
            IList<Org.Apache.Lucene.Util.Automaton.Automaton> automatonList = new List(size);
            for (int j = 0; j < size; j++)
            {
                if (buildBinary)
                {
                    BytesRef t = TestUtil.RandomBinaryTerm(Random(), 8);
                    terms.Add(t);
                    automatonList.Add(Automata.MakeBinary(t));
                }
                else
                {
                    string s = TestUtil.RandomRealisticUnicodeString(Random(), 8);
                    terms.Add(NewBytesRef(s));
                    automatonList.Add(Automata.MakeString(s));
                }
            }

            IList<BytesRef> sortedTerms = terms.Stream().Sorted().ToList();
            Org.Apache.Lucene.Util.Automaton.Automaton expected = MinimizationOperations.Minimize(Operations.Union(automatonList), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
            Org.Apache.Lucene.Util.Automaton.Automaton actual = Build(sortedTerms, buildBinary);
            AssertSameAutomaton(expected, actual);
        }
    }

    public virtual void TestRandomUnicodeOnly()
    {
        TestRandom(false);
    }

    public virtual void TestRandomBinary()
    {
        TestRandom(true);
    }

    public virtual void TestLargeTerms()
    {
        byte[] b10k = new byte[10000];
        DummyArrays.Fill(b10k, (byte)('a'));
        ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => Build(Collections.Singleton(new BytesRef(b10k)), false)));
        AssertTrue(e.GetMessage().StartsWith("This builder doesn't allow terms that are larger than " + Automata.MAX_STRING_UNION_TERM_LENGTH + " UTF-8 bytes"));
        byte[] b1k = ArrayUtil.CopyOfSubArray(b10k, 0, 1000);
        // no exception
        Build(Collections.Singleton(new BytesRef(b1k)), false);
    }

    private void TestRandom(bool allowBinary)
    {
        int iters = RandomizedTest.IsNightly() ? 50 : 10;
        for (int i = 0; i < iters; i++)
        {
            int size = Random().NextInt(500, 2000);
            HashSet<BytesRef> terms = new HashSet(size);
            for (int j = 0; j < size; j++)
            {
                if (allowBinary && Random().NextInt(10) < 2)
                {
                    // Sometimes random bytes term that isn't necessarily valid unicode
                    terms.Add(NewBytesRef(TestUtil.RandomBinaryTerm(Random())));
                }
                else
                {
                    terms.Add(NewBytesRef(TestUtil.RandomRealisticUnicodeString(Random())));
                }
            }

            IList<BytesRef> sorted = terms.Stream().Sorted().ToList();
            Org.Apache.Lucene.Util.Automaton.Automaton a = Build(sorted, allowBinary);
            CheckAutomaton(sorted, a, allowBinary);
        }
    }

    private void CheckAutomaton(IList<BytesRef> expected, Org.Apache.Lucene.Util.Automaton.Automaton a, bool isBinary)
    {
        CompiledAutomaton c = new CompiledAutomaton(a, true, false, isBinary);
        ByteRunAutomaton runAutomaton = c.runAutomaton;
        // Make sure every expected term is accepted
        foreach (BytesRef t in expected)
        {
            string readable = isBinary ? t.ToString() : t.Utf8ToString();
            AssertTrue(readable + " should be found but wasn't", runAutomaton.Run(t.bytes, t.offset, t.length));
        }

        // Make sure every term produced by the automaton is expected
        BytesRefBuilder scratch = new BytesRefBuilder();
        FiniteStringsIterator it = new FiniteStringsIterator(c.automaton);
        for (IntsRef r = it.Next(); r != null; r = it.Next())
        {
            BytesRef t = Util.ToBytesRef(r, scratch);
            AssertTrue(expected.Contains(t));
        }
    }

    private void CheckMinimized(Org.Apache.Lucene.Util.Automaton.Automaton a)
    {
        Org.Apache.Lucene.Util.Automaton.Automaton minimized = MinimizationOperations.Minimize(a, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        AssertSameAutomaton(minimized, a);
    }

    private static void AssertSameAutomaton(Org.Apache.Lucene.Util.Automaton.Automaton a, Org.Apache.Lucene.Util.Automaton.Automaton b)
    {
        AssertEquals(a.GetNumStates(), b.GetNumStates());
        AssertEquals(a.GetNumTransitions(), b.GetNumTransitions());
        AssertTrue(AutomatonTestUtil.SameLanguage(a, b));
    }

    private IList<BytesRef> BasicTerms()
    {
        IList<BytesRef> terms = new List();
        terms.Add(NewBytesRef("dog"));
        terms.Add(NewBytesRef("day"));
        terms.Add(NewBytesRef("dad"));
        terms.Add(NewBytesRef("cats"));
        terms.Add(NewBytesRef("cat"));
        return terms;
    }

    private Org.Apache.Lucene.Util.Automaton.Automaton Build(Collection<BytesRef> terms, bool asBinary)
    {
        if (Random().NextBoolean())
        {
            return StringsToAutomaton.Build(terms, asBinary);
        }
        else
        {
            return StringsToAutomaton.Build(new Org.Apache.Lucene.Index.PrefixCodedTerms.TermIterator(terms), asBinary);
        }
    }

    private sealed class TermIterator : BytesRefIterator
    {
        private readonly IEnumerator<BytesRef> it;
        internal TermIterator(Collection<BytesRef> terms)
        {
            this.it = terms.GetEnumerator();
        }

        public BytesRef Next()
        {
            if (it.HasNext() == false)
            {
                return null;
            }

            return it.Next();
        }
    }
}