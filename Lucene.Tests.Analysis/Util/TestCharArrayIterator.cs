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

namespace Lucene.Analysis.Util;
public class TestCharArrayIterator : LuceneTestCase
{
    public virtual void TestWordInstance()
    {
        DoTests(CharArrayIterator.NewWordInstance());
    }

    public virtual void TestConsumeWordInstance()
    {
        // we use the default locale, as it's randomized by LuceneTestCase
        BreakIterator bi = BreakIterator.GetWordInstance(Locale.GetDefault());
        CharArrayIterator ci = CharArrayIterator.NewWordInstance();
        for (int i = 0; i < 10000; i++)
        {
            char[] text = TestUtil.RandomUnicodeString(Random()).ToCharArray();
            ci.SetText(text, 0, text.Length);
            Consume(bi, ci);
        }
    }

    public virtual void TestSentenceInstance()
    {
        DoTests(CharArrayIterator.NewSentenceInstance());
    }

    public virtual void TestConsumeSentenceInstance()
    {
        // we use the default locale, as it's randomized by LuceneTestCase
        BreakIterator bi = BreakIterator.GetSentenceInstance(Locale.GetDefault());
        CharArrayIterator ci = CharArrayIterator.NewSentenceInstance();
        for (int i = 0; i < 10000; i++)
        {
            char[] text = TestUtil.RandomUnicodeString(Random()).ToCharArray();
            ci.SetText(text, 0, text.Length);
            Consume(bi, ci);
        }
    }

    private void DoTests(CharArrayIterator ci)
    {
        // basics
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        AssertEquals(0, ci.GetBeginIndex());
        AssertEquals(7, ci.GetEndIndex());
        AssertEquals(0, ci.GetIndex());
        AssertEquals('t', ci.Current());
        AssertEquals('e', ci.Next());
        AssertEquals('g', ci.Last());
        AssertEquals('n', ci.Previous());
        AssertEquals('t', ci.First());
        AssertEquals(CharacterIterator.DONE, ci.Previous());
        // first()
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        ci.Next();
        // Sets the position to getBeginIndex() and returns the character at that position.
        AssertEquals('t', ci.First());
        AssertEquals(ci.GetBeginIndex(), ci.GetIndex());
        // or DONE if the text is empty
        ci.SetText(new char[] { }, 0, 0);
        AssertEquals(CharacterIterator.DONE, ci.First());
        // last()
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        // Sets the position to getEndIndex()-1 (getEndIndex() if the text is empty)
        // and returns the character at that position.
        AssertEquals('g', ci.Last());
        AssertEquals(ci.GetIndex(), ci.GetEndIndex() - 1);
        // or DONE if the text is empty
        ci.SetText(new char[] { }, 0, 0);
        AssertEquals(CharacterIterator.DONE, ci.Last());
        AssertEquals(ci.GetEndIndex(), ci.GetIndex());
        // current()
        // Gets the character at the current position (as returned by getIndex()).
        ci.SetText("testing".ToCharArray(), 0, "testing".Length);
        AssertEquals('t', ci.Current());
        ci.Last();
        ci.Next();
        // or DONE if the current position is off the end of the text.
        AssertEquals(CharacterIterator.DONE, ci.Current());
        // next()
        ci.SetText("te".ToCharArray(), 0, 2);
        // Increments the iterator's index by one and returns the character at the new index.
        AssertEquals('e', ci.Next());
        AssertEquals(1, ci.GetIndex());
        // or DONE if the new position is off the end of the text range.
        AssertEquals(CharacterIterator.DONE, ci.Next());
        AssertEquals(ci.GetEndIndex(), ci.GetIndex());
        // setIndex()
        ci.SetText("test".ToCharArray(), 0, "test".Length);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            ci.SetIndex(5);
        }));
        // clone()
        char[] text = "testing".ToCharArray();
        ci.SetText(text, 0, text.Length);
        ci.Next();
        CharArrayIterator ci2 = ci.Clone();
        AssertEquals(ci.GetIndex(), ci2.GetIndex());
        AssertEquals(ci.Next(), ci2.Next());
        AssertEquals(ci.Last(), ci2.Last());
    }

    private void Consume(BreakIterator bi, CharacterIterator ci)
    {
        bi.SetText(ci);
        while (bi.Next() != BreakIterator.DONE)
        {
        }
    }
}