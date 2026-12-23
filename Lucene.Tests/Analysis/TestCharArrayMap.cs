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

namespace Lucene.Analysis;
public class TestCharArrayMap : LuceneTestCase
{
    public virtual void DoRandom(int iter, bool ignoreCase)
    {
        CharArrayMap<int> map = new CharArrayMap<int>(1, ignoreCase);
        Dictionary<string, int> hmap = new Dictionary<string, int>();
        char[] key;
        for (int i = 0; i < iter; i++)
        {
            int len = Random().NextInt(5);
            key = new char[len];
            for (int j = 0; j < key.Length; j++)
            {
                key[j] = (char)(Random().NextInt(127));
            }

            string keyStr = new string (key);
            string hmapKey = ignoreCase ? keyStr.ToLowerCase(Locale.ROOT) : keyStr;
            int val = Random().NextInt();
            object o1 = map.Put(key, val);
            object o2 = hmap.Put(hmapKey, val);
            AssertEquals(o1, o2);
            // add it again with the string method
            AssertEquals(val, map.Put(keyStr, val));
            AssertEquals(val, map.TryGetValue(key, 0, key.Length, out int ival) ? ival : (int?)null);
            AssertEquals(val, map.GetValueOrDefaultNullable(key, null));
            AssertEquals(val, map.GetValueOrDefaultNullable(keyStr, null));
            AssertEquals(hmap.Count, map.Count);
        }
    }

    public virtual void DoTestCharArrayMap()
    {
        int num = 5 * RANDOM_MULTIPLIER;
        for (int i = 0; i < num; i++)
        {
            // pump this up for more random testing
            DoRandom(1000, false);
            DoRandom(1000, true);
        }
    }

    public virtual void TestMethods()
    {
        CharArrayMap<int> cm = new CharArrayMap<int>(2, false);
        Dictionary<string, int> hm = new Dictionary<string, int>();
        hm.Put("foo", 1);
        hm.Put("bar", 2);
        cm.PutAll(hm);
        AssertEquals(hm.Count, cm.Count);
        hm.Put("baz", 3);
        cm.PutAll(hm);
        AssertEquals(hm.Count, cm.Count);
        ICollection<object> cs = cm.KeySet();
        int n = 0;
        foreach (object o in cs)
        {
            AssertTrue(cm.ContainsKey(o));
            char[] co = (char[])(o);
            AssertTrue(cm.ContainsKey(co, 0, co.Length));
            n++;
        }

        AssertEquals(hm.Count, n);
        AssertEquals(hm.Count, cs.Count);
        AssertEquals(cm.Count, cs.Count);
        cs.Clear();
        AssertEquals(0, cs.Count);
        AssertEquals(0, cm.Count);
        // keySet() should not allow adding new keys
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() =>
        {
            cs.Add("test");
        }));
        cm.PutAll(hm);
        AssertEquals(hm.Count, cs.Count);
        AssertEquals(cm.Count, cs.Count);
        var iter1 = cm.EntrySet().GetEnumerator();
        n = 0;
        while (iter1.MoveNext())
        {
            var entry = iter1.Current;
            object key = entry.GetKey();
            int val = entry.GetValue();
            AssertEquals(cm.GetValueOrDefaultNullable(key, null), val);
            entry.SetValue(val * 100);
            AssertEquals(val * 100, (int)(cm.GetValueOrDefaultNullable(key, null)));
            n++;
        }

        AssertEquals(hm.Count, n);
        cm.Clear();
        cm.PutAll(hm);
        AssertEquals(cm.Count, n);
        CharArrayMap<int>.EntryIterator iter2 = cm.EntrySet().GetEnumerator();
        n = 0;
        while (iter2.HasNext())
        {
            char[] keyc = iter2.NextKey();
            int val = iter2.CurrentValue();
            AssertEquals(hm[new string (keyc)], val);
            iter2.SetValue(val * 100);
            AssertEquals(val * 100, (int)(cm.GetValueOrDefaultNullable(keyc, null)));
            n++;
        }

        AssertEquals(hm.Count, n);
        cm.EntrySet().Clear();
        AssertEquals(0, cm.Count);
        AssertEquals(0, cm.EntrySet().Size());
        AssertTrue(cm.IsEmpty());
    }

    // TODO: break this up into simpler test methods vs. "telling a story"
    public virtual void TestModifyOnUnmodifiable()
    {
        CharArrayMap<int> map = new CharArrayMap<int>(2, false);
        map.Put("foo", 1);
        map.Put("bar", 2);
        int size = map.Count();
        AssertEquals(2, size);
        AssertTrue(map.ContainsKey("foo"));
        AssertEquals(1, map.GetValueOrDefaultNullable("foo", null));
        AssertTrue(map.ContainsKey("bar"));
        AssertEquals(2, map.GetValueOrDefaultNullable("bar", null));
        CharArrayMap<int> unmodifiableMap = CharArrayMap<int>.UnmodifiableMap(map);
        AssertEquals("Map size changed due to unmodifiableMap call", size, unmodifiableMap.Count);
        string NOT_IN_MAP = "SirGallahad";
        AssertFalse("Test String already exists in map", unmodifiableMap.ContainsKey(NOT_IN_MAP));
        AssertNull("Test String already exists in map", unmodifiableMap.GetValueOrDefaultNullable(NOT_IN_MAP, null));
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => unmodifiableMap.Put(NOT_IN_MAP.ToCharArray(), 3)));
        AssertFalse("Test String has been added to unmodifiable map", unmodifiableMap.ContainsKey(NOT_IN_MAP));
        AssertNull("Test String has been added to unmodifiable map", unmodifiableMap.GetValueOrDefaultNullable(NOT_IN_MAP, null));
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => unmodifiableMap.Put(NOT_IN_MAP, 3)));
        AssertFalse("Test String has been added to unmodifiable map", unmodifiableMap.ContainsKey(NOT_IN_MAP));
        AssertNull("Test String has been added to unmodifiable map", unmodifiableMap.GetValueOrDefaultNullable(NOT_IN_MAP, null));
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => unmodifiableMap.Put(new StringBuilder(NOT_IN_MAP), 3)));
        AssertFalse("Test String has been added to unmodifiable map", unmodifiableMap.ContainsKey(NOT_IN_MAP));
        AssertNull("Test String has been added to unmodifiable map", unmodifiableMap.GetValueOrDefaultNullable(NOT_IN_MAP, null));
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), unmodifiableMap.Clear);
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => unmodifiableMap.EntrySet().Clear()));
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => unmodifiableMap.KeySet().Clear()));
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => unmodifiableMap.Put((object)(NOT_IN_MAP), 3)));
        AssertFalse("Test String has been added to unmodifiable map", unmodifiableMap.ContainsKey(NOT_IN_MAP));
        AssertNull("Test String has been added to unmodifiable map", unmodifiableMap.GetValueOrDefaultNullable(NOT_IN_MAP, null));
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        ExpectThrows<NotSupportedException>(typeof(NotSupportedException), (() => unmodifiableMap.PutAll(Collections.SingletonMap(NOT_IN_MAP, 3))));
        AssertFalse("Test String has been added to unmodifiable map", unmodifiableMap.ContainsKey(NOT_IN_MAP));
        AssertNull("Test String has been added to unmodifiable map", unmodifiableMap.GetValueOrDefaultNullable(NOT_IN_MAP, null));
        AssertEquals("Size of unmodifiable map has changed", size, unmodifiableMap.Count);
        AssertTrue(unmodifiableMap.ContainsKey("foo"));
        AssertEquals(1, unmodifiableMap.GetValueOrDefaultNullable("foo", null));
        AssertTrue(unmodifiableMap.ContainsKey("bar"));
        AssertEquals(2, unmodifiableMap.GetValueOrDefaultNullable("bar", null));
    }

    public virtual void TestToString()
    {
        CharArrayMap<int> cm = new CharArrayMap<int>(Collections.SingletonMap((object)"test", 1), false);
        AssertEquals("[test]", cm.KeySet().ToString());
        AssertEquals("[1]", cm.Values.ToString());
        AssertEquals("[test=1]", cm.EntrySet().ToString());
        AssertEquals("{test=1}", cm.ToString());
        cm.Put("test2", 2);
        AssertTrue(cm.KeySet().ToString().Contains(", "));
        AssertTrue(cm.Values.ToString().Contains(", "));
        AssertTrue(cm.EntrySet().ToString().Contains(", "));
        AssertTrue(cm.ToString().Contains(", "));
    }
}
