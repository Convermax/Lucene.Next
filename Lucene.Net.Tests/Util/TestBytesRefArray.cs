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
public class TestBytesRefArray : LuceneTestCase
{
    public virtual void TestAppend()
    {
        Random random = Random();
        BytesRefArray list = new BytesRefArray(Counter.NewCounter());
        IList<string> stringList = new List<string>();
        for (int j = 0; j < 2; j++)
        {
            if (j > 0 && random.NextBoolean())
            {
                list.Clear();
                stringList.Clear();
            }

            int entries = AtLeast(500);
            BytesRefBuilder spare = new BytesRefBuilder();
            int initSize = list.Count();
            for (int i = 0; i < entries; i++)
            {
                string randomRealisticUnicodeString = TestUtil.RandomRealisticUnicodeString(random);
                spare.CopyChars(CharBuffer.Wrap(randomRealisticUnicodeString));
                AssertEquals(i + initSize, list.Append(spare.Get()));
                stringList.Add(randomRealisticUnicodeString);
            }

            for (int i = 0; i < entries; i++)
            {
                AssertNotNull(list.Get(spare, i));
                AssertEquals("entry " + i + " doesn't match", stringList[i], spare.Get().Utf8ToString());
            }

            // check random
            for (int i = 0; i < entries; i++)
            {
                int e = random.NextInt(entries);
                AssertNotNull(list.Get(spare, e));
                AssertEquals("entry " + i + " doesn't match", stringList[e], spare.Get().Utf8ToString());
            }

            for (int i = 0; i < 2; i++)
            {
                BytesRefIterator iterator = list.GetEnumerator();
                foreach (string @string in stringList)
                {
                    AssertEquals(@string, iterator.Next().Utf8ToString());
                }
            }
        }
    }

    public virtual void TestSort()
    {
        Random random = Random();
        BytesRefArray list = new BytesRefArray(Counter.NewCounter());
        IList<string> stringList = new List<string>();
        for (int j = 0; j < 5; j++)
        {
            if (j > 0 && random.NextBoolean())
            {
                list.Clear();
                stringList.Clear();
            }

            int entries = AtLeast(200);
            BytesRefBuilder spare = new BytesRefBuilder();
            int initSize = list.Count();
            for (int subi = 0; subi < entries; subi++)
            {
                string randomRealisticUnicodeString = TestUtil.RandomRealisticUnicodeString(random);
                spare.CopyChars(CharBuffer.Wrap(randomRealisticUnicodeString));
                AssertEquals(initSize + subi, list.Append(spare.Get()));
                stringList.Add(randomRealisticUnicodeString);
            }

            Collections.Sort(stringList, TestUtil.STRING_CODEPOINT_COMPARATOR);
            BytesRefIterator iter = list.GetEnumerator(Random().NextBoolean() ? Comparator.NaturalOrder<BytesRef>() : BytesRefComparator.NATURAL);
            int i = 0;
            BytesRef next;
            while ((next = iter.Next()) != null)
            {
                AssertEquals("entry " + i + " doesn't match", stringList[i], next.Utf8ToString());
                i++;
            }

            AssertNull(iter.Next());
            AssertEquals(i, stringList.Count);
        }
    }

    public virtual void TestStableSort()
    {
        Random random = Random();
        BytesRefArray list = new BytesRefArray(Counter.NewCounter());
        IList<string> stringList = new List<string>();
        for (int j = 0; j < 5; j++)
        {
            if (j > 0 && random.NextBoolean())
            {
                list.Clear();
                stringList.Clear();
            }

            int entries = AtLeast(200);
            string[] values = new string[20];
            for (int subi = 0; subi < values.Length; subi++)
            {
                values[subi] = TestUtil.RandomRealisticUnicodeString(random);
            }

            BytesRefBuilder spare = new BytesRefBuilder();
            int initSize = list.Count();
            for (int subi = 0; subi < entries; subi++)
            {
                string randomRealisticUnicodeString = RandomPicks.RandomFrom(random, values);
                spare.CopyChars(CharBuffer.Wrap(randomRealisticUnicodeString));
                AssertEquals(initSize + subi, list.Append(spare.Get()));
                stringList.Add(randomRealisticUnicodeString);
            }

            Collections.Sort(stringList, TestUtil.STRING_CODEPOINT_COMPARATOR);
            BytesRefArray.SortState state = list.Sort(Random().NextBoolean() ? Comparator.NaturalOrder<BytesRef>() : BytesRefComparator.NATURAL, true);
            BytesRefArray.IndexedBytesRefIterator iter = list.GetEnumerator(state);
            int i = 0;
            int lastOrd = -1;
            BytesRef last = null;
            BytesRef next;
            while ((next = iter.Next()) != null)
            {
                AssertEquals("entry " + i + " doesn't match", stringList[i], next.Utf8ToString());
                i++;
                if (next.Equals(last))
                {
                    AssertTrue("sort not stable: " + iter.Ord() + " <= " + lastOrd, iter.Ord() > lastOrd);
                }

                last = BytesRef.DeepCopyOf(next);
                lastOrd = iter.Ord();
            }

            AssertNull(iter.Next());
            AssertEquals(i, stringList.Count);
        }
    }
}
