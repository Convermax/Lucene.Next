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

namespace Lucene.Analysis.Tokenattributes;
public class TestCharTermAttributeImpl : LuceneTestCase
{
    public virtual void TestResize()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, content.Length);
        for (int i = 0; i < 2000; i++)
        {
            t.ResizeBuffer(i);
            AssertTrue(i <= t.Buffer().Length);
            AssertEquals("hello", t.ToString());
        }
    }

    public virtual void TestSetLength()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, content.Length);
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            t.SetLength(-1);
        }));
    }

    public virtual void TestGrow()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        StringBuilder buf = new StringBuilder("ab");
        for (int i = 0; i < 20; i++)
        {
            char[] content = buf.ToString().ToCharArray();
            t.CopyBuffer(content, 0, content.Length);
            AssertEquals(buf.Length, t.Length());
            AssertEquals(buf.ToString(), t.ToString());
            buf.Append(buf.ToString());
        }

        AssertEquals(1048576, t.Length());
        // now as a StringBuilder, first variant
        t = new CharTermAttributeImpl();
        buf = new StringBuilder("ab");
        for (int i = 0; i < 20; i++)
        {
            t.SetEmpty().Append(buf);
            AssertEquals(buf.Length, t.Length());
            AssertEquals(buf.ToString(), t.ToString());
            buf.Append(t);
        }

        AssertEquals(1048576, t.Length());
        // Test for slow growth to a long term
        t = new CharTermAttributeImpl();
        buf = new StringBuilder("a");
        for (int i = 0; i < 20000; i++)
        {
            t.SetEmpty().Append(buf);
            AssertEquals(buf.Length, t.Length());
            AssertEquals(buf.ToString(), t.ToString());
            buf.Append("a");
        }

        AssertEquals(20000, t.Length());
    }

    public virtual void TestToString()
    {
        char[] b = new[]
        {
            'a',
            'l',
            'o',
            'h',
            'a'
        };
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        t.CopyBuffer(b, 0, 5);
        AssertEquals("aloha", t.ToString());
        t.SetEmpty().Append("hi there");
        AssertEquals("hi there", t.ToString());
    }

    public virtual void TestClone()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, 5);
        char[] buf = t.Buffer();
        CharTermAttributeImpl copy = AssertCloneIsEqual(t);
        AssertEquals(t.ToString(), copy.ToString());
        AssertNotSame(buf, copy.Buffer());
    }

    public virtual void TestEquals()
    {
        CharTermAttributeImpl t1a = new CharTermAttributeImpl();
        char[] content1a = "hello".ToCharArray();
        t1a.CopyBuffer(content1a, 0, 5);
        CharTermAttributeImpl t1b = new CharTermAttributeImpl();
        char[] content1b = "hello".ToCharArray();
        t1b.CopyBuffer(content1b, 0, 5);
        CharTermAttributeImpl t2 = new CharTermAttributeImpl();
        char[] content2 = "hello2".ToCharArray();
        t2.CopyBuffer(content2, 0, 6);
        AssertTrue(t1a.Equals(t1b));
        AssertFalse(t1a.Equals(t2));
        AssertFalse(t2.Equals(t1b));
    }

    public virtual void TestCopyTo()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        CharTermAttributeImpl copy = AssertCopyIsEqual(t);
        AssertEquals("", t.ToString());
        AssertEquals("", copy.ToString());
        t = new CharTermAttributeImpl();
        char[] content = "hello".ToCharArray();
        t.CopyBuffer(content, 0, 5);
        char[] buf = t.Buffer();
        copy = AssertCopyIsEqual(t);
        AssertEquals(t.ToString(), copy.ToString());
        AssertNotSame(buf, copy.Buffer());
    }

    public virtual void TestAttributeReflection()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        t.Append("foobar");
        TestUtil.AssertAttributeReflection(t, new AnonymousDictionary());
    }

    private sealed class AnonymousDictionary : Dictionary<string, object>
    {
        internal AnonymousDictionary()
        {
            this.Put(typeof(CharTermAttribute).GetName() + "#term", "foobar");
            this.Put(typeof(TermToBytesRefAttribute).GetName() + "#bytes", new BytesRef("foobar"));
        }
    }

    public virtual void TestCharSequenceInterface()
    {
        string s = "0123456789";
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        t.Append(s);
        AssertEquals(s.Length, t.Length());
        AssertEquals("12", t.SubSequence(1, 3).ToString());
        AssertEquals(s, t.SubSequence(0, s.Length).ToString());
        AssertTrue("01\\d+".Matches(t));
        AssertTrue("34".Matches(t.SubSequence(3, 5)));
        AssertEquals(s.SubSequence(3, 7).ToString(), t.SubSequence(3, 7).ToString());
        for (int i = 0; i < s.Length; i++)
        {
            AssertTrue(t.CharAt(i) == s.CharAt(i));
        }
    }

    public virtual void TestAppendableInterface()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        Formatter formatter = new Formatter(t, Locale.ROOT);
        formatter.Format("%d", 1234);
        AssertEquals("1234", t.ToString());
        formatter.Format("%d", 5678);
        AssertEquals("12345678", t.ToString());
        t.Append('9');
        AssertEquals("123456789", t.ToString());
        t.Append(CharBuffer.Wrap("0"));
        AssertEquals("1234567890", t.ToString());
        t.Append(CharBuffer.Wrap("0123456789"), 1, 3);
        AssertEquals("123456789012", t.ToString());
        t.Append(CharBuffer.Wrap(CharBuffer.Wrap("0123456789".ToCharArray())), 3, 5);
        AssertEquals("12345678901234", t.ToString());
        t.Append(CharBuffer.Wrap(t));
        AssertEquals("1234567890123412345678901234", t.ToString());
        t.Append(CharBuffer.Wrap(new StringBuilder("0123456789")), 5, 7);
        AssertEquals("123456789012341234567890123456", t.ToString());
        t.Append(CharBuffer.Wrap(new StringBuffer(t)));
        AssertEquals("123456789012341234567890123456123456789012341234567890123456", t.ToString());
        // very weird, to test if a subSlice is wrapped correct :)
        CharBuffer buf = CharBuffer.Wrap("0123456789".ToCharArray(), 3, 5);
        AssertEquals("34567", buf.ToString());
        t.SetEmpty().Append(CharBuffer.Wrap(buf), 1, 2);
        AssertEquals("4", t.ToString());
        CharTermAttribute t2 = new CharTermAttributeImpl();
        t2.Append("test");
        t.Append(CharBuffer.Wrap(t2));
        AssertEquals("4test", t.ToString());
        t.Append(CharBuffer.Wrap(t2), 1, 2);
        AssertEquals("4teste", t.ToString());
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            t.Append(CharBuffer.Wrap(t2), 1, 5);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            t.Append(CharBuffer.Wrap(t2), 1, 0);
        }));
        t.Append(CharBuffer.Wrap((string?)null));
        AssertEquals("4testenull", t.ToString());
    }

    public virtual void TestAppendableInterfaceWithLongSequences()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        t.Append(CharBuffer.Wrap("01234567890123456789012345678901234567890123456789"));
        t.Append(CharBuffer.Wrap(CharBuffer.Wrap("01234567890123456789012345678901234567890123456789".ToCharArray())), 3, 50);
        AssertEquals("0123456789012345678901234567890123456789012345678934567890123456789012345678901234567890123456789", t.ToString());
        t.SetEmpty().Append(CharBuffer.Wrap(new StringBuilder("01234567890123456789")), 5, 17);
        AssertEquals("567890123456", t.ToString());
        t.Append(new StringBuffer(t));
        AssertEquals((CharSequence)("567890123456567890123456"), t.ToString());
        // very weird, to test if a subSlice is wrapped correct :)
        CharBuffer buf = CharBuffer.Wrap("012345678901234567890123456789".ToCharArray(), 3, 15);
        AssertEquals("345678901234567", buf.ToString());
        t.SetEmpty().Append(buf, 1, 14);
        AssertEquals("4567890123456", t.ToString());
        // finally use a completely custom CharSequence that is not caught by instanceof checks
        string longTestString = "012345678901234567890123456789";
        t.Append(new AnonymousCharSequence(longTestString));
        AssertEquals("4567890123456" + longTestString, t.ToString());
    }

    private sealed class AnonymousCharSequence : ICharSequence
    {
        private string longTestString;

        public AnonymousCharSequence(string longTestString)
        {
            this.longTestString = longTestString;
        }

        public char CharAt(int i)
        {
            return longTestString.CharAt(i);
        }

        public int Length()
        {
            return longTestString.Length;
        }

        public ICharSequence SubSequence(int start, int end)
        {
            return longTestString.SubSequence(start, end);
        }

        public override string ToString()
        {
            return longTestString;
        }

        public ICharSequence Subsequence(int startIndex, int length)
        {
            throw new NotImplementedException();
        }
        public char this[int index] => throw new NotImplementedException();

        public bool HasValue => throw new NotImplementedException();

        int ICharSequence.Length => throw new NotImplementedException();
    }

    public virtual void TestNonCharSequenceAppend()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        t.Append("0123456789");
        t.Append("0123456789");
        AssertEquals("01234567890123456789", t.ToString());
        t.Append(new StringBuilder("0123456789"));
        AssertEquals("012345678901234567890123456789", t.ToString());
        CharTermAttribute t2 = new CharTermAttributeImpl();
        t2.Append("test");
        t.Append(t2);
        AssertEquals("012345678901234567890123456789test", t.ToString());
        t.Append((string)(null));
        t.Append((StringBuilder)(null));
        t.Append((CharTermAttribute)(null));
        AssertEquals("012345678901234567890123456789testnullnullnull", t.ToString());
    }

    public virtual void TestExceptions()
    {
        CharTermAttributeImpl t = new CharTermAttributeImpl();
        t.Append("test");
        AssertEquals("test", t.ToString());
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            t.CharAt(-1);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            t.CharAt(4);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            t.SubSequence(0, 5);
        }));
        ExpectThrows<IndexOutOfBoundsException>(typeof(IndexOutOfBoundsException), (() =>
        {
            t.SubSequence(5, 0);
        }));
    }

    public static T AssertCloneIsEqual<T>(T att)
        where T : AttributeImpl
    {
        T clone = (T)(att.Clone());
        AssertEquals("Clone must be equal", att, clone);
        AssertEquals("Clone's hashcode must be equal", att.GetHashCode(), clone.GetHashCode());
        return clone;
    }

    public static T AssertCopyIsEqual<T>(T att)
        where T : AttributeImpl
    {
        T copy = (T)(att.GetType().GetConstructor().Invoke(null));
        att.CopyTo(copy);
        AssertEquals("Copied instance must be equal", att, copy);
        AssertEquals("Copied instance's hashcode must be equal", att.GetHashCode(), copy.GetHashCode());
        return copy;
    } /*

  // test speed of the dynamic instanceof checks in append(CharSequence),
  // to find the best max length for the generic while (start<end) loop:
  public void testAppendPerf() {
    CharTermAttributeImpl t = new CharTermAttributeImpl();
    final int count = 32;
    CharSequence[] csq = new CharSequence[count * 6];
    final StringBuilder sb = new StringBuilder();
    for (int i=0,j=0; i<count; i++) {
      sb.append(i%10);
      final String testString = sb.toString();
      CharTermAttribute cta = new CharTermAttributeImpl();
      cta.append(testString);
      csq[j++] = cta;
      csq[j++] = testString;
      csq[j++] = new StringBuilder(sb);
      csq[j++] = new StringBuffer(sb);
      csq[j++] = CharBuffer.wrap(testString.toCharArray());
      csq[j++] = new CharSequence() {
        public char charAt(int i) { return testString.charAt(i); }
        public int length() { return testString.length(); }
        public CharSequence subSequence(int start, int end) { return testString.subSequence(start, end); }
        public String toString() { return testString; }
      };
    }

    Random rnd = newRandom();
    long startTime = System.currentTimeMillis();
    for (int i=0; i<100000000; i++) {
      t.setEmpty().append(csq[rnd.nextInt(csq.length)]);
    }
    long endTime = System.currentTimeMillis();
    System.out.println("Time: " + (endTime-startTime)/1000.0 + " s");
  }

  */
}