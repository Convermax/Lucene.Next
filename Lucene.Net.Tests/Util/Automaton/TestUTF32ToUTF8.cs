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
public class TestUTF32ToUTF8 : LuceneTestCase
{
    public override void SetUp()
    {
        base.SetUp();
    }

    private static readonly int MAX_UNICODE = 0x10FFFF;
    private bool Matches(ByteRunAutomaton a, int code)
    {
        char[] chars = Character.ToChars(code);
        byte[] b = new byte[UnicodeUtil.MaxUTF8Length(chars.Length)];
        int len = UnicodeUtil.UTF16toUTF8(chars, 0, chars.Length, b);
        return a.Run(b, 0, len);
    }

    private void TestOne(Random r, ByteRunAutomaton a, int startCode, int endCode, int iters)
    {
        // Verify correct ints are accepted
        int nonSurrogateCount;
        bool ovSurStart;
        if (endCode < UnicodeUtil.UNI_SUR_HIGH_START || startCode > UnicodeUtil.UNI_SUR_LOW_END)
        {
            // no overlap w/ surrogates
            nonSurrogateCount = endCode - startCode + 1;
            ovSurStart = false;
        }
        else if (IsSurrogate(startCode))
        {
            // start of range overlaps surrogates
            nonSurrogateCount = endCode - startCode + 1 - (UnicodeUtil.UNI_SUR_LOW_END - startCode + 1);
            ovSurStart = false;
        }
        else if (IsSurrogate(endCode))
        {
            // end of range overlaps surrogates
            ovSurStart = true;
            nonSurrogateCount = endCode - startCode + 1 - (endCode - UnicodeUtil.UNI_SUR_HIGH_START + 1);
        }
        else
        {
            // range completely subsumes surrogates
            ovSurStart = true;
            nonSurrogateCount = endCode - startCode + 1 - (UnicodeUtil.UNI_SUR_LOW_END - UnicodeUtil.UNI_SUR_HIGH_START + 1);
        }

        if (!(nonSurrogateCount > 0))
            Debug.Fail("nonSurrogateCount>0");
        for (int iter = 0; iter < iters; iter++)
        {
            int code = startCode + r.NextInt(nonSurrogateCount);
            if (IsSurrogate(code))
            {
                if (ovSurStart)
                {
                    code = UnicodeUtil.UNI_SUR_LOW_END + 1 + (code - UnicodeUtil.UNI_SUR_HIGH_START);
                }
                else
                {
                    code = UnicodeUtil.UNI_SUR_LOW_END + 1 + (code - startCode);
                }
            }

            if (!(code >= startCode && code <= endCode))
                Debug.Fail("code=" + code + " start=" + startCode + " end=" + endCode);
            if (!(!IsSurrogate(code)))
                Debug.Fail("!IsSurrogate(code)");
            AssertTrue("DFA for range " + startCode + "-" + endCode + " failed to match code=" + code, Matches(a, code));
        }

        // Verify invalid ints are not accepted
        int invalidRange = MAX_UNICODE - (endCode - startCode + 1);
        if (invalidRange > 0)
        {
            for (int iter = 0; iter < iters; iter++)
            {
                int x = TestUtil.NextInt(r, 0, invalidRange - 1);
                int code;
                if (x >= startCode)
                {
                    code = endCode + 1 + x - startCode;
                }
                else
                {
                    code = x;
                }

                if ((code >= UnicodeUtil.UNI_SUR_HIGH_START && code <= UnicodeUtil.UNI_SUR_HIGH_END) || (code >= UnicodeUtil.UNI_SUR_LOW_START && code <= UnicodeUtil.UNI_SUR_LOW_END))
                {
                    iter--;
                    continue;
                }

                AssertFalse("DFA for range " + startCode + "-" + endCode + " matched invalid code=" + code, Matches(a, code));
            }
        }
    }

    // Evenly picks random code point from the 4 "buckets"
    // (bucket = same #bytes when encoded to utf8)
    private int GetCodeStart(Random r)
    {
        switch (r.NextInt(4))
        {
            case 0:
                return TestUtil.NextInt(r, 0, 128);
            case 1:
                return TestUtil.NextInt(r, 128, 2048);
            case 2:
                return TestUtil.NextInt(r, 2048, 65536);
            default:
                return TestUtil.NextInt(r, 65536, 1 + MAX_UNICODE);
                break;
        }
    }

    private static bool IsSurrogate(int code)
    {
        return code >= UnicodeUtil.UNI_SUR_HIGH_START && code <= UnicodeUtil.UNI_SUR_LOW_END;
    }

    public virtual void TestRandomRanges()
    {
        Random r = Random();
        int ITERS = AtLeast(10);
        int ITERS_PER_DFA = AtLeast(100);
        for (int iter = 0; iter < ITERS; iter++)
        {
            int x1 = GetCodeStart(r);
            int x2 = GetCodeStart(r);
            int startCode, endCode;
            if (x1 < x2)
            {
                startCode = x1;
                endCode = x2;
            }
            else
            {
                startCode = x2;
                endCode = x1;
            }

            if (IsSurrogate(startCode) && IsSurrogate(endCode))
            {
                iter--;
                continue;
            }

            Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeCharRange(startCode, endCode);
            TestOne(r, new ByteRunAutomaton(a), startCode, endCode, ITERS_PER_DFA);
        }
    }

    public virtual void TestSpecialCase()
    {
        RegExp re = new RegExp(".?");
        Org.Apache.Lucene.Util.Automaton.Automaton automaton = re.ToAutomaton();
        CharacterRunAutomaton cra = new CharacterRunAutomaton(automaton);
        ByteRunAutomaton bra = new ByteRunAutomaton(automaton);
        // make sure character dfa accepts empty string
        AssertTrue(cra.IsAccept(0));
        AssertTrue(cra.Run(""));
        AssertTrue(cra.Run(new char[0], 0, 0));
        // make sure byte dfa accepts empty string
        AssertTrue(bra.IsAccept(0));
        AssertTrue(bra.Run(new byte[0], 0, 0));
    }

    public virtual void TestSpecialCase2()
    {
        RegExp re = new RegExp(".+ݵ");
        string input = "\ufadc�렋\U000a6868V\U000a6cc1��ݵ";
        Org.Apache.Lucene.Util.Automaton.Automaton automaton = re.ToAutomaton();
        automaton = Operations.Determinize(automaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        CharacterRunAutomaton cra = new CharacterRunAutomaton(automaton);
        ByteRunAutomaton bra = new ByteRunAutomaton(automaton);
        AssertTrue(cra.Run(input));
        byte[] bytes = input.GetBytes(StandardCharsets.UTF_8);
        // this one fails!
        AssertTrue(bra.Run(bytes, 0, bytes.Length));
    }

    public virtual void TestSpecialCase3()
    {
        RegExp re = new RegExp("(\\鯺)*(.)*\\Ӕ");
        string input = "峽�닷3凗㚒\U000e43b3ն\U000c8862SщӔ";
        Org.Apache.Lucene.Util.Automaton.Automaton automaton = re.ToAutomaton();
        automaton = Operations.Determinize(automaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
        CharacterRunAutomaton cra = new CharacterRunAutomaton(automaton);
        ByteRunAutomaton bra = new ByteRunAutomaton(automaton);
        AssertTrue(cra.Run(input));
        byte[] bytes = input.GetBytes(StandardCharsets.UTF_8);
        AssertTrue(bra.Run(bytes, 0, bytes.Length));
    }

    public virtual void TestRandomRegexes()
    {
        int num = AtLeast(50);
        for (int i = 0; i < num; i++)
        {
            Org.Apache.Lucene.Util.Automaton.Automaton automaton = new RegExp(AutomatonTestUtil.RandomRegexp(Random()), RegExp.NONE).ToAutomaton();
            automaton = Operations.Determinize(automaton, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT);
            AssertAutomaton(automaton);
        }
    }

    public virtual void TestSingleton()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            string s = TestUtil.RandomRealisticUnicodeString(Random());
            Org.Apache.Lucene.Util.Automaton.Automaton a = Automata.MakeString(s);
            Org.Apache.Lucene.Util.Automaton.Automaton utf8 = new UTF32ToUTF8().Convert(a);
            IntsRefBuilder ints = new IntsRefBuilder();
            Util.ToIntsRef(new BytesRef(s), ints);
            HashSet<IntsRef> set = new HashSet();
            set.Add(ints.Get());
            AssertEquals(set, TestOperations.GetFiniteStrings(utf8));
        }
    }

    private void AssertAutomaton(Org.Apache.Lucene.Util.Automaton.Automaton automaton)
    {
        CharacterRunAutomaton cra = new CharacterRunAutomaton(automaton);
        ByteRunAutomaton bra = new ByteRunAutomaton(automaton);
        AutomatonTestUtil.RandomAcceptedStrings ras = new AutomatonTestUtil.RandomAcceptedStrings(automaton);
        int num = AtLeast(1000);
        for (int i = 0; i < num; i++)
        {
            string @string;
            if (Random().NextBoolean())
            {
                // likely not accepted
                @string = TestUtil.RandomUnicodeString(Random());
            }
            else
            {
                // will be accepted
                int[] codepoints = ras.GetRandomAcceptedString(Random());
                try
                {
                    @string = UnicodeUtil.NewString(codepoints, 0, codepoints.Length);
                }
                catch (Exception e)
                {
                    System.@out.Println(codepoints.Length + " codepoints:");
                    for (int j = 0; j < codepoints.Length; j++)
                    {
                        System.@out.Println("  " + Integer.ToHexString(codepoints[j]));
                    }

                    throw e;
                }
            }

            byte[] bytes = @string.GetBytes(StandardCharsets.UTF_8);
            AssertEquals(cra.Run(@string), bra.Run(bytes, 0, bytes.Length));
        }
    }
}