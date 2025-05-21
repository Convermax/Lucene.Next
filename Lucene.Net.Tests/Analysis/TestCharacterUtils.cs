using static Org.Apache.Lucene.Analysis.CharacterUtils;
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

namespace Org.Apache.Lucene.Analysis;
public class TestCharacterUtils : LuceneTestCase
{
    public virtual void TestLowerUpper()
    {
        System.IO.TextReader reader = new System.IO.StringReader("ABc");
        CharacterBuffer buffer = CharacterUtils.NewCharacterBuffer(3);
        AssertTrue(CharacterUtils.Fill(buffer, reader));
        AssertEquals(3, buffer.GetLength());
        CharacterUtils.ToLowerCase(buffer.GetBuffer(), 1, 3);
        AssertEquals("Abc", new string (buffer.GetBuffer()));
        CharacterUtils.ToUpperCase(buffer.GetBuffer(), 1, 3);
        AssertEquals("ABC", new string (buffer.GetBuffer()));
    }

    public virtual void TestConversions()
    {
        char[] orig = TestUtil.RandomUnicodeString(Random(), 100).ToCharArray();
        int[] buf = new int[orig.Length];
        char[] restored = new char[buf.Length];
        int o1 = TestUtil.NextInt(Random(), 0, Math.Min(5, orig.Length));
        int o2 = TestUtil.NextInt(Random(), 0, o1);
        int o3 = TestUtil.NextInt(Random(), 0, o1);
        int codePointCount = CharacterUtils.ToCodePoints(orig, o1, orig.Length - o1, buf, o2);
        int charCount = CharacterUtils.ToChars(buf, o2, codePointCount, restored, o3);
        AssertEquals(orig.Length - o1, charCount);
        AssertArrayEquals(ArrayUtil.CopyOfSubArray(orig, o1, o1 + charCount), ArrayUtil.CopyOfSubArray(restored, o3, o3 + charCount));
    }

    public virtual void TestNewCharacterBuffer()
    {
        CharacterBuffer newCharacterBuffer = CharacterUtils.NewCharacterBuffer(1024);
        AssertEquals(1024, newCharacterBuffer.GetBuffer().length);
        AssertEquals(0, newCharacterBuffer.GetOffset());
        AssertEquals(0, newCharacterBuffer.GetLength());
        newCharacterBuffer = CharacterUtils.NewCharacterBuffer(2);
        AssertEquals(2, newCharacterBuffer.GetBuffer().length);
        AssertEquals(0, newCharacterBuffer.GetOffset());
        AssertEquals(0, newCharacterBuffer.GetLength());
        // length must be >= 2
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            CharacterUtils.NewCharacterBuffer(1);
        }));
    }

    public virtual void TestFillNoHighSurrogate()
    {
        System.IO.TextReader reader = new System.IO.StringReader("helloworld");
        CharacterBuffer buffer = CharacterUtils.NewCharacterBuffer(6);
        AssertTrue(CharacterUtils.Fill(buffer, reader));
        AssertEquals(0, buffer.GetOffset());
        AssertEquals(6, buffer.GetLength());
        AssertEquals("hellow", new string (buffer.GetBuffer()));
        AssertFalse(CharacterUtils.Fill(buffer, reader));
        AssertEquals(4, buffer.GetLength());
        AssertEquals(0, buffer.GetOffset());
        AssertEquals("orld", new string (buffer.GetBuffer(), buffer.GetOffset(), buffer.GetLength()));
        AssertFalse(CharacterUtils.Fill(buffer, reader));
    }

    public virtual void TestFill()
    {
        string input = "1234𐐜789123\ud801𐐜\ud801";
        System.IO.TextReader reader = new System.IO.StringReader(input);
        CharacterBuffer buffer = CharacterUtils.NewCharacterBuffer(5);
        AssertTrue(CharacterUtils.Fill(buffer, reader));
        AssertEquals(4, buffer.GetLength());
        AssertEquals("1234", new string (buffer.GetBuffer(), buffer.GetOffset(), buffer.GetLength()));
        AssertTrue(CharacterUtils.Fill(buffer, reader));
        AssertEquals(5, buffer.GetLength());
        AssertEquals("𐐜789", new string (buffer.GetBuffer()));
        AssertTrue(CharacterUtils.Fill(buffer, reader));
        AssertEquals(4, buffer.GetLength());
        AssertEquals("123\ud801", new string (buffer.GetBuffer(), buffer.GetOffset(), buffer.GetLength()));
        AssertFalse(CharacterUtils.Fill(buffer, reader));
        AssertEquals(3, buffer.GetLength());
        AssertEquals("𐐜\ud801", new string (buffer.GetBuffer(), buffer.GetOffset(), buffer.GetLength()));
        AssertFalse(CharacterUtils.Fill(buffer, reader));
        AssertEquals(0, buffer.GetLength());
    }
}