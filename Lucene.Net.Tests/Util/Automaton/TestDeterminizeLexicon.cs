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
public class TestDeterminizeLexicon : LuceneTestCase
{
    private IList<Org.Apache.Lucene.Util.Automaton.Automaton> automata = new List();
    private IList<string> terms = new List();
    public virtual void TestLexicon()
    {
        int num = AtLeast(1);
        for (int i = 0; i < num; i++)
        {
            automata.Clear();
            terms.Clear();
            for (int j = 0; j < 5000; j++)
            {
                string randomString = TestUtil.RandomUnicodeString(Random());
                terms.Add(randomString);
                automata.Add(Automata.MakeString(randomString));
            }

            AssertLexicon();
        }
    }

    public virtual void AssertLexicon()
    {
        Collections.Shuffle(automata, Random());
        Org.Apache.Lucene.Util.Automaton.Automaton lex = Operations.Union(automata);
        lex = Operations.Determinize(lex, 1000000);
        AssertTrue(AutomatonTestUtil.IsFinite(lex));
        foreach (string s in terms)
        {
            AssertTrue(Operations.Run(lex, s));
        }

        if (TEST_NIGHTLY)
        {
            // TODO: very wasteful of RAM to do this without minimizing first.
            ByteRunAutomaton lexByte = new ByteRunAutomaton(lex, false);
            foreach (string s in terms)
            {
                byte[] bytes = s.GetBytes(StandardCharsets.UTF_8);
                AssertTrue(lexByte.Run(bytes, 0, bytes.Length));
            }
        }
    }
}