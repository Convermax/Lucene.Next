using Lucene.Tests.Util;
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

namespace Lucene.Util;
public class TestUnicodeUtil : LuceneTestCase
{
    public virtual void TestCodePointCount()
    {
        // Check invalid codepoints.
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0x80, 'z', 'z', 'z'));
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xc0 - 1, 'z', 'z', 'z'));
        // Check 5-byte and longer sequences.
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xf8, 'z', 'z', 'z'));
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xfc, 'z', 'z', 'z'));
        // Check improperly terminated codepoints.
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xc2));
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xe2));
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xe2, 0x82));
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xf0));
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xf0, 0xa4));
        AssertcodePointCountThrowsAssertionOn(AsByteArray('z', 0xf0, 0xa4, 0xad));
        // Check some typical examples (multibyte).
        AssertEquals(0, UnicodeUtil.CodePointCount(NewBytesRef(AsByteArray())));
        AssertEquals(3, UnicodeUtil.CodePointCount(NewBytesRef(AsByteArray('z', 'z', 'z'))));
        AssertEquals(2, UnicodeUtil.CodePointCount(NewBytesRef(AsByteArray('z', 0xc2, 0xa2))));
        AssertEquals(2, UnicodeUtil.CodePointCount(NewBytesRef(AsByteArray('z', 0xe2, 0x82, 0xac))));
        AssertEquals(2, UnicodeUtil.CodePointCount(NewBytesRef(AsByteArray('z', 0xf0, 0xa4, 0xad, 0xa2))));
        // And do some random stuff.
        int num = AtLeast(50000);
        for (int i = 0; i < num; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            byte[] utf8 = new byte[UnicodeUtil.MaxUTF8Length(s.Length)];
            int utf8Len = UnicodeUtil.UTF16toUTF8(CharBuffer.Wrap(s), 0, s.Length, utf8);
            AssertEquals(s.CodePointCount(0, s.Length), UnicodeUtil.CodePointCount(NewBytesRef(utf8, 0, utf8Len)));
        }
    }

    private byte[] AsByteArray(params int[] ints)
    {
        byte[] asByteArray = new byte[ints.Length];
        for (int i = 0; i < ints.Length; i++)
        {
            asByteArray[i] = (byte)(ints[i]);
        }

        return asByteArray;
    }

    private void AssertcodePointCountThrowsAssertionOn(params byte[] bytes)
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            UnicodeUtil.CodePointCount(NewBytesRef(bytes));
        }));
    }

    public virtual void TestUTF8toUTF32()
    {
        int[] utf32 = new int[0];
        int num = AtLeast(50000);
        for (int i = 0; i < num; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            byte[] utf8 = new byte[UnicodeUtil.MaxUTF8Length(s.Length)];
            int utf8Len = UnicodeUtil.UTF16toUTF8(CharBuffer.Wrap(s), 0, s.Length, utf8);
            utf32 = ArrayUtil.Grow(utf32, utf8Len);
            int utf32Len = UnicodeUtil.UTF8toUTF32(NewBytesRef(utf8, 0, utf8Len), utf32);
            int[] codePoints = s.CodePoints().ToArray();
            if (!DummyArrays.Equals(codePoints, 0, codePoints.Length, utf32, 0, codePoints.Length))
            {
                DummySystem.@out.Println("FAILED");
                for (int j = 0; j < s.Length; j++)
                {
                    DummySystem.@out.Println("  char[" + j + "]=" + Integer.ToHexString(s.CharAt(j)));
                }

                DummySystem.@out.Println();
                AssertEquals(codePoints.Length, utf32Len);
                for (int j = 0; j < codePoints.Length; j++)
                {
                    DummySystem.@out.Println("  " + Integer.ToHexString(utf32[j]) + " vs " + Integer.ToHexString(codePoints[j]));
                }

                Fail("mismatch");
            }
        }
    }

    public virtual void TestUTF8CodePointAt()
    {
        int num = AtLeast(50000);
        UnicodeUtil.UTF8CodePoint reuse = null;
        for (int i = 0; i < num; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            byte[] utf8 = new byte[UnicodeUtil.MaxUTF8Length(s.Length)];
            int utf8Len = UnicodeUtil.UTF16toUTF8(CharBuffer.Wrap(s), 0, s.Length, utf8);
            int[] expected = s.CodePoints().ToArray();
            int pos = 0;
            int expectedUpto = 0;
            while (pos < utf8Len)
            {
                reuse = UnicodeUtil.CodePointAt(utf8, pos, reuse);
                AssertEquals(expected[expectedUpto], reuse.codePoint);
                expectedUpto++;
                pos += reuse.numBytes;
            }

            AssertEquals(utf8Len, pos);
            AssertEquals(expected.Length, expectedUpto);
        }
    }

    public virtual void TestUTF8SpanMultipleBytes()
    {
        Automaton.Automaton.Builder b = new Automaton.Automaton.Builder();
        // start state:
        int s1 = b.CreateState();
        // single end accept state:
        int s2 = b.CreateState();
        b.SetAccept(s2, true);
        // utf8 codepoint length range from [1,2]
        b.AddTransition(s1, s2, 0x7F, 0x80);
        // utf8 codepoint length range from [2,3]
        b.AddTransition(s1, s2, 0x7FF, 0x800);
        // utf8 codepoint length range from [3,4]
        b.AddTransition(s1, s2, 0xFFFF, 0x10000);
        Lucene.Util.Automaton.Automaton a = b.Finish();
        CompiledAutomaton c = new CompiledAutomaton(a);
        FiniteStringsIterator it = new FiniteStringsIterator(c.automaton);
        int termCount = 0;
        for (IntsRef r = it.Next(); r != null; r = it.Next())
        {
            termCount++;
        }

        AssertEquals(6, termCount);
    }

    public virtual void TestNewString()
    {
        int[] codePoints = new[]
        {
            Character.ToCodePoint(Character.MinHighSurrogate, Character.MaxLowSurrogate),
            Character.ToCodePoint(Character.MaxHighSurrogate, Character.MinLowSurrogate),
            Character.MaxHighSurrogate,
            'A',
            -1
        };
        string cpString = "" + Character.MinHighSurrogate + Character.MaxLowSurrogate + Character.MaxHighSurrogate + Character.MinLowSurrogate + Character.MaxHighSurrogate+ 'A';
        int[][] tests = new[]
        {
            new[]
            {
                0,
                1,
                0,
                2
            },
            new[]
            {
                0,
                2,
                0,
                4
            },
            new[]
            {
                1,
                1,
                2,
                2
            },
            new[]
            {
                1,
                2,
                2,
                3
            },
            new[]
            {
                1,
                3,
                2,
                4
            },
            new[]
            {
                2,
                2,
                4,
                2
            },
            new[]
            {
                2,
                3,
                0,
                -1
            },
            new[]
            {
                4,
                5,
                0,
                -1
            },
            new[]
            {
                3,
                -1,
                0,
                -1
            }
        };
        for (int i = 0; i < tests.Length; ++i)
        {
            int[] t = tests[i];
            int s = t[0];
            int c = t[1];
            int rs = t[2];
            int rc = t[3];
            try
            {
                string str = UnicodeUtil.NewString(codePoints, s, c);
                AssertFalse(rc == -1);
                AssertEquals(cpString.SubstringFromTo(rs, rs + rc), str);
                continue;
            }
            catch (IndexOutOfBoundsException _)
            {
            }
            catch (ArgumentException _)
            {
            }

            AssertTrue(rc == -1);
        }
    }

    public virtual void TestUTF8UTF16CharsRef()
    {
        int num = AtLeast(3989);
        for (int i = 0; i < num; i++)
        {
            string unicode = TestUtil.RandomRealisticUnicodeString(Random());
            BytesRef @ref = NewBytesRef(unicode);
            CharsRefBuilder cRef = new CharsRefBuilder();
            cRef.CopyUTF8Bytes(@ref);
            AssertEquals(cRef.ToString(), unicode);
        }
    }

    public virtual void TestCalcUTF16toUTF8Length()
    {
        int num = AtLeast(5000);
        for (int i = 0; i < num; i++)
        {
            string unicode = TestUtil.RandomUnicodeString(Random());
            byte[] utf8 = new byte[UnicodeUtil.MaxUTF8Length(unicode.Length)];
            int len = UnicodeUtil.UTF16toUTF8(CharBuffer.Wrap(unicode), 0, unicode.Length, utf8);
            AssertEquals(len, UnicodeUtil.CalcUTF16toUTF8Length(unicode, 0, unicode.Length));
        }
    }
}