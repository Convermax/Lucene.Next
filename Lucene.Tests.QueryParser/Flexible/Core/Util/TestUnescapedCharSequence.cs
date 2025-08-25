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

namespace Lucene.Queryparser.Flexible.Core.Util;
public class TestUnescapedCharSequence : LuceneTestCase
{
    private static readonly char[] wildcardChars = new[]
    {
        '*',
        '?'
    };
    [Test]
    public virtual void TestToStringEscaped()
    {
        char[] chars = new[]
        {
            'a',
            'b',
            'c',
            '\\',
            'e'
        };
        bool[] wasEscaped = new[]
        {
            false,
            true,
            true,
            false,
            false
        };
        UnescapedCharSequence sequence = new UnescapedCharSequence(chars, wasEscaped, 0, chars.Length);
        AssertEquals("a\\b\\c\\\\e", sequence.ToStringEscaped());
        AssertFalse(sequence.WasEscaped(0));
        AssertTrue(sequence.WasEscaped(1));
    }

    [Test]
    public virtual void TestToStringEscapedWithEnabledChars()
    {
        char[] chars = new[]
        {
            'a',
            'b',
            'c',
            '?',
            '*'
        };
        bool[] wasEscaped = new[]
        {
            true,
            true,
            true,
            true,
            true
        };
        UnescapedCharSequence sequence = new UnescapedCharSequence(chars, wasEscaped, 0, chars.Length);
        AssertEquals("abc\\?\\*", sequence.ToStringEscaped(wildcardChars));
    }

    [Test]
    public virtual void TestSubSequence()
    {
        UnescapedCharSequence sequence = new UnescapedCharSequence("abcdef");
        AssertEquals("bc", sequence.SubSequence(1, 3).ToString());
    }

    [Test]
    public virtual void TestToLowerCase()
    {
        UnescapedCharSequence sequence = new UnescapedCharSequence("ABC");
        AssertEquals("abc", UnescapedCharSequence.ToLowerCase(sequence, Locale.GetDefault()).ToString());
        AssertFalse(sequence.WasEscaped(0));
        AssertFalse(sequence.WasEscaped(1));
        AssertFalse(sequence.WasEscaped(2));
    }
}