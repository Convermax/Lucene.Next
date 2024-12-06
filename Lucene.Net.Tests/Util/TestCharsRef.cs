using Lucene.Tests.Util;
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
public class TestCharsRef : LuceneTestCase
{
    public virtual void TestUTF16InUTF8Order()
    {
        int numStrings = AtLeast(1000);
        BytesRef[] utf8 = new BytesRef[numStrings];
        CharsRef[] utf16 = new CharsRef[numStrings];
        for (int i = 0; i < numStrings; i++)
        {
            string s = TestUtil.RandomUnicodeString(Random());
            utf8[i] = new BytesRef(s);
            utf16[i] = new CharsRef(s);
        }

        DummyArrays.Sort(utf8);
        DummyArrays.Sort(utf16, CharsRef.GetUTF16SortedAsUTF8Comparator());
        for (int i = 0; i < numStrings; i++)
        {
            AssertEquals(utf8[i].Utf8ToString(), utf16[i].ToString());
        }
    }

    public virtual void TestAppend()
    {
        CharsRefBuilder @ref = new CharsRefBuilder();
        StringBuilder builder = new StringBuilder();
        int numStrings = AtLeast(10);
        for (int i = 0; i < numStrings; i++)
        {
            char[] charArray = TestUtil.RandomRealisticUnicodeString(Random(), 1, 100).ToCharArray();
            int offset = Random().NextInt(charArray.Length);
            int length = charArray.Length - offset;
            builder.Append(charArray, offset, length);
            @ref.Append(charArray, offset, length);
        }

        AssertEquals(builder.ToString(), @ref.Get().ToString());
    }

    public virtual void TestCopy()
    {
        int numIters = AtLeast(10);
        for (int i = 0; i < numIters; i++)
        {
            CharsRefBuilder @ref = new CharsRefBuilder();
            char[] charArray = TestUtil.RandomRealisticUnicodeString(Random(), 1, 100).ToCharArray();
            int offset = Random().NextInt(charArray.Length);
            int length = charArray.Length - offset;
            string str = new string (charArray, offset, length);
            @ref.CopyChars(charArray, offset, length);
            AssertEquals(str, @ref.ToString());
        }
    }

    // LUCENE-3590: fix charsequence to fully obey interface
    public virtual void TestCharSequenceCharAt()
    {
        CharsRef c = new CharsRef("abc");
        AssertEquals('b', c.CharAt(1));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            c.CharAt(-1);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            c.CharAt(3);
        }));
    }

    // LUCENE-3590: fix off-by-one in subsequence, and fully obey interface
    // LUCENE-4671: fix subSequence
    public virtual void TestCharSequenceSubSequence()
    {
        CharSequence[] sequences = new[]
        {
            new CharsRef("abc"),
            new CharsRef("0abc".ToCharArray(), 1, 3),
            new CharsRef("abc0".ToCharArray(), 0, 3),
            new CharsRef("0abc0".ToCharArray(), 1, 3)
        };
        foreach (CharSequence c in sequences)
        {
            DoTestSequence(c);
        }
    }

    private void DoTestSequence(ICharSequence c)
    {
        // slice
        AssertEquals("a", c.SubSequence(0, 1).ToString());
        // mid subsequence
        AssertEquals("b", c.SubSequence(1, 2).ToString());
        // end subsequence
        AssertEquals("bc", c.SubSequence(1, 3).ToString());
        // empty subsequence
        AssertEquals("", c.SubSequence(0, 0).ToString());
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            c.SubSequence(-1, 1);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            c.SubSequence(0, -1);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            c.SubSequence(0, 4);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            c.SubSequence(2, 1);
        }));
    }

    public virtual void TestInvalidDeepCopy()
    {
        CharsRef from = new CharsRef(new char[] { 'a', 'b' }, 0, 2);
        // now invalid
        from.offset += 1;
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            CharsRef.DeepCopyOf(from);
        }));
    }
}