using static Lucene.Analysis.CharacterUtils;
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

namespace Lucene.Analysis;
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
        AssertEquals(1024, newCharacterBuffer.GetBuffer().Length);
        AssertEquals(0, newCharacterBuffer.GetOffset());
        AssertEquals(0, newCharacterBuffer.GetLength());
        newCharacterBuffer = CharacterUtils.NewCharacterBuffer(2);
        AssertEquals(2, newCharacterBuffer.GetBuffer().Length);
        AssertEquals(0, newCharacterBuffer.GetOffset());
        AssertEquals(0, newCharacterBuffer.GetLength());
        // length must be >= 2
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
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

    public virtual void TestAsciiFoldMatchesToLowerCase()
    {
        for (int c = 0; c < 128; c++)
        {
            AssertEquals(CharUtils.ToLower(c), UnicodeUtil.FoldCase(c));
        }
    }

    public virtual void TestFoldExceptions()
    {
        AssertEquals(0x03BC, UnicodeUtil.FoldCase(0x00B5));
        AssertEquals(0x0073, UnicodeUtil.FoldCase(0x017F));
        AssertEquals(0x03C3, UnicodeUtil.FoldCase(0x03C2));
        AssertEquals('0', UnicodeUtil.FoldCase('0'));
        AssertEquals('a', UnicodeUtil.FoldCase('a'));
        AssertEquals('a', UnicodeUtil.FoldCase('A'));
    }

    public virtual void TestFoldIdempotent()
    {
        for (int c = 0; c <= 0xFFFF; c++)
        {
            int folded = UnicodeUtil.FoldCase(c);
            AssertEquals("Not idempotent at U+" + Integer.ToHexString(c), folded, UnicodeUtil.FoldCase(folded));
        }
    }

    public virtual void TestSimpleCaseFold()
    {
        char[] buf = "ABcΣσς".ToCharArray();
        CharacterUtils.SimpleCaseFold(buf, 0, buf.Length);
        AssertEquals("abcσσσ", new string(buf));
    }

    public virtual void TestSimpleCaseFoldRandom()
    {
        for (int iter = 0; iter < 100; iter++)
        {
            string s = TestUtil.RandomUnicodeString(Random(), 100);
            char[] buf = s.ToCharArray();
            CharacterUtils.SimpleCaseFold(buf, 0, buf.Length);
            char[] buf2 = new string(buf).ToCharArray();
            CharacterUtils.SimpleCaseFold(buf2, 0, buf2.Length);
            AssertArrayEquals(buf, buf2);
        }
    }
}