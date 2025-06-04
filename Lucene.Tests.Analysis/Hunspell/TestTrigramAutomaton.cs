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

namespace Lucene.Analysis.Hunspell;
public class TestTrigramAutomaton : LuceneTestCase
{
    public virtual void TestSameScore()
    {
        CheckScores("look", "looked");
        CheckScores("look", "cool");
        CheckScores("abracadabra", "abraham");
    }

    public virtual void TestRandomized()
    {
        string[] alphabet = new[]
        {
            "a",
            "b",
            "c",
            "aa",
            "ab",
            "abc",
            "ccc",
            "𐏑",
            "𐏒",
            "𐏒𐏑",
            "𐏒𐏒"
        };
        for (int i = 0; i < 100; i++)
        {
            CheckScores(RandomConcatenation(alphabet), RandomConcatenation(alphabet));
        }
    }

    private string RandomConcatenation(string[] alphabet)
    {
        return Random().Ints(0, alphabet.Length).Limit(Random().NextInt(20) + 1).MapToObj(((i) => alphabet[i])).Collect(Collectors.Joining());
    }

    private void CheckScores(string s1, string s2)
    {
        string message = "Fails: checkScores(\"" + s1 + "\", \"" + s2 + "\")";
        AssertEquals(message, GeneratingSuggester.NgramScore(3, s1, s2, false), new TrigramAutomaton(s1).NgramScore(new CharsRef(s2)));
        AssertEquals(message, GeneratingSuggester.NgramScore(3, s2, s1, false), new TrigramAutomaton(s2).NgramScore(new CharsRef(s1)));
    }
}