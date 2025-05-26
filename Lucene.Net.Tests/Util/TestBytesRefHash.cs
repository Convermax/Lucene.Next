using Org.Apache.Lucene.Tests.Util;
using static Org.Apache.Lucene.Util.BytesRefHash;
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

namespace Org.Apache.Lucene.Util;
public class TestBytesRefHash : LuceneTestCase
{
    internal BytesRefHash hash;
    internal ByteBlockPool pool;
    public override void SetUp()
    {
        base.SetUp();
        pool = NewPool();
        hash = NewHash(pool);
    }

    private ByteBlockPool NewPool()
    {
        return Random().NextBoolean() && pool != null ? pool : new ByteBlockPool(new RecyclingByteBlockAllocator(Random().NextInt(25)));
    }

    private BytesRefHash NewHash(ByteBlockPool blockPool)
    {
        int initSize = 2 << 1 + Random().NextInt(5);
        return Random().NextBoolean() ? new BytesRefHash(blockPool) : new BytesRefHash(blockPool, initSize, new BytesRefHash.DirectBytesStartArray(initSize));
    }

    /// <summary>
    /// Test method for {@link org.apache.lucene.util.BytesRefHash#size()}.
    /// </summary>
    public virtual void TestSize()
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            int mod = 1 + Random().NextInt(39);
            for (int i = 0; i < 797; i++)
            {
                string str;
                do
                {
                    str = TestUtil.RandomRealisticUnicodeString(Random(), 1000);
                }
                while (str.Length() == 0);
                @ref.CopyChars(str);
                int count = hash.Count();
                int key = hash.Add(@ref.Get());
                if (key < 0)
                    AssertEquals(hash.Count, count);
                else
                    AssertEquals(hash.Count, count + 1);
                if (i % mod == 0)
                {
                    hash.Clear();
                    AssertEquals(0, hash.Count);
                    hash.Reinit();
                }
            }
        }
    }

    /// <summary>
    /// Test method for {@link org.apache.lucene.util.BytesRefHash#get(int, BytesRef)} .
    /// </summary>
    public virtual void TestGet()
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        BytesRef scratch = new BytesRef();
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            Dictionary<string, int> strings = new Dictionary();
            int uniqueCount = 0;
            for (int i = 0; i < 797; i++)
            {
                string str;
                do
                {
                    str = TestUtil.RandomRealisticUnicodeString(Random(), 1000);
                }
                while (str.Length() == 0);
                @ref.CopyChars(str);
                int count = hash.Count();
                int key = hash.Add(@ref.Get());
                if (key >= 0)
                {
                    AssertNull(strings.Put(str, Integer.ValueOf(key)));
                    AssertEquals(uniqueCount, key);
                    uniqueCount++;
                    AssertEquals(hash.Count, count + 1);
                }
                else
                {
                    AssertTrue((-key) - 1 < count);
                    AssertEquals(hash.Count, count);
                }
            }

            foreach (Entry<string, int> entry in strings.EntrySet())
            {
                @ref.CopyChars(entry.GetKey());
                AssertEquals(@ref.Get(), hash.Get(entry.GetValue().IntValue(), scratch));
            }

            hash.Clear();
            AssertEquals(0, hash.Count);
            hash.Reinit();
        }
    }

    /// <summary>
    /// Test method for {@link org.apache.lucene.util.BytesRefHash#compact()}.
    /// </summary>
    public virtual void TestCompact()
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            int numEntries = 0;
            int size = 797;
            Org.Apache.Lucene.Util.BitSet bits = new Org.Apache.Lucene.Util.BitSet(size);
            for (int i = 0; i < size; i++)
            {
                string str;
                do
                {
                    str = TestUtil.RandomRealisticUnicodeString(Random(), 1000);
                }
                while (str.Length() == 0);
                @ref.CopyChars(str);
                int key = hash.Add(@ref.Get());
                if (key < 0)
                {
                    AssertTrue(bits[(-key) - 1]);
                }
                else
                {
                    AssertFalse(bits[key]);
                    bits.Set(key);
                    numEntries++;
                }
            }

            AssertEquals(hash.Count, bits.Cardinality());
            AssertEquals(numEntries, bits.Cardinality());
            AssertEquals(numEntries, hash.Count);
            int[] compact = hash.Compact();
            AssertTrue(numEntries < compact.Length);
            for (int i = 0; i < numEntries; i++)
            {
                bits[compact[i]] = false;
            }

            AssertEquals(0, bits.Cardinality());
            hash.Clear();
            AssertEquals(0, hash.Count);
            hash.Reinit();
        }
    }

    /// <summary>
    /// Test method for {@link org.apache.lucene.util.BytesRefHash#sort()}.
    /// </summary>
    public virtual void TestSort()
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            // Sorts by unicode code point order (is there a simple way, e.g. a Collator?)
            SortedSet<string> strings = new TreeSet(TestUtil.STRING_CODEPOINT_COMPARATOR);
            for (int i = 0; i < 797; i++)
            {
                string str;
                do
                {
                    str = TestUtil.RandomRealisticUnicodeString(Random(), 1000);
                }
                while (str.Length() == 0);
                @ref.CopyChars(str);
                hash.Add(@ref.Get());
                strings.Add(str);
            }

            for (int iter = 0; iter < 3; iter++)
            {
                // Test duplicate sort on a BytesRefHash instance work well. This makes no sense but some
                // users need that.
                int[] sort = hash.Sort();
                AssertTrue(strings.Count < sort.Length);
                int i = 0;
                BytesRef scratch = new BytesRef();
                foreach (string @string in strings)
                {
                    @ref.CopyChars(@string);
                    AssertEquals(@ref.Get(), hash.Get(sort[i++], scratch));
                }
            }

            hash.Clear();
            AssertEquals(0, hash.Count);
            hash.Reinit();
        }
    }

    /// <summary>
    /// Test method for {@link
    /// org.apache.lucene.util.BytesRefHash#add(org.apache.lucene.util.BytesRef)} .
    /// </summary>
    public virtual void TestAdd()
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        BytesRef scratch = new BytesRef();
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            HashSet<string> strings = new HashSet();
            int uniqueCount = 0;
            for (int i = 0; i < 797; i++)
            {
                string str;
                do
                {
                    str = TestUtil.RandomRealisticUnicodeString(Random(), 1000);
                }
                while (str.Length() == 0);
                @ref.CopyChars(str);
                int count = hash.Count();
                int key = hash.Add(@ref.Get());
                if (key >= 0)
                {
                    AssertTrue(strings.Add(str));
                    AssertEquals(uniqueCount, key);
                    AssertEquals(hash.Count, count + 1);
                    uniqueCount++;
                }
                else
                {
                    AssertFalse(strings.Add(str));
                    AssertTrue((-key) - 1 < count);
                    AssertEquals(str, hash.Get((-key) - 1, scratch).Utf8ToString());
                    AssertEquals(count, hash.Count);
                }
            }

            AssertAllIn(strings, hash);
            hash.Clear();
            AssertEquals(0, hash.Count);
            hash.Reinit();
        }
    }

    public virtual void TestFind()
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        BytesRef scratch = new BytesRef();
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            HashSet<string> strings = new HashSet();
            int uniqueCount = 0;
            for (int i = 0; i < 797; i++)
            {
                string str;
                do
                {
                    str = TestUtil.RandomRealisticUnicodeString(Random(), 1000);
                }
                while (str.Length() == 0);
                @ref.CopyChars(str);
                int count = hash.Count();
                // hash.add(ref);
                int key = hash.Find(@ref.Get());
                if (key >= 0)
                {
                    // string found in hash
                    AssertFalse(strings.Add(str));
                    AssertTrue(key < count);
                    AssertEquals(str, hash.Get(key, scratch).Utf8ToString());
                    AssertEquals(count, hash.Count);
                }
                else
                {
                    key = hash.Add(@ref.Get());
                    AssertTrue(strings.Add(str));
                    AssertEquals(uniqueCount, key);
                    AssertEquals(hash.Count, count + 1);
                    uniqueCount++;
                }
            }

            AssertAllIn(strings, hash);
            hash.Clear();
            AssertEquals(0, hash.Count);
            hash.Reinit();
        }
    }

    public virtual void TestConcurrentAccessToBytesRefHash()
    {
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            int numStrings = 797;
            IList<string> strings = new List(numStrings);
            for (int i = 0; i < numStrings; i++)
            {
                string str = TestUtil.RandomRealisticUnicodeString(Random(), 1, 1000);
                hash.Add(NewBytesRef(str));
                AssertTrue(strings.Add(str));
            }

            int hashSize = hash.Count();
            AtomicInt32 notFound = new AtomicInt32();
            AtomicInt32 notEquals = new AtomicInt32();
            AtomicInt32 wrongSize = new AtomicInt32();
            int numThreads = AtLeast(3);
            CountDownLatch latch = new CountDownLatch(numThreads);
            ThreadWrapper[] threads = new ThreadWrapper[numThreads];
            for (int i = 0; i < threads.Length; i++)
            {
                int loops = AtLeast(100);
                threads[i] = new ThreadWrapper((() =>
                {
                    BytesRef scratch = new BytesRef();
                    latch.CountDown();
                    try
                    {
                        latch.Await();
                    }
                    catch (InterruptedException e)
                    {
                        Thread.CurrentThread().Interrupt();
                        throw new Exception(e);
                    }

                    for (int k = 0; k < loops; k++)
                    {
                        BytesRef find = NewBytesRef(strings[k % strings.Count]);
                        int id = hash.Find(find);
                        if (id < 0)
                        {
                            notFound.IncrementAndGet();
                        }
                        else
                        {
                            BytesRef get = hash.Get(id, scratch);
                            if (!get.BytesEquals(find))
                            {
                                notEquals.IncrementAndGet();
                            }
                        }

                        if (hash.Count != hashSize)
                        {
                            wrongSize.IncrementAndGet();
                        }
                    }
                }), "t" + i);
            }

            foreach (ThreadWrapper t in threads)
                t.Start();
            foreach (ThreadWrapper t in threads)
                t.Join();
            AssertEquals(0, notFound.Get());
            AssertEquals(0, notEquals.Get());
            AssertEquals(0, wrongSize.Get());
            hash.Clear();
            AssertEquals(0, hash.Count);
            hash.Reinit();
        }
    }

    [Test(expected: typeof(MaxBytesLengthExceededException))]
    public virtual void TestLargeValue()
    {
        int[] sizes = new int[]
        {
            Random().NextInt(5),
            ByteBlockPool.BYTE_BLOCK_SIZE - 33 + Random().NextInt(31),
            ByteBlockPool.BYTE_BLOCK_SIZE - 1 + Random().NextInt(37)
        };
        BytesRef @ref = new BytesRef();
        for (int i = 0; i < sizes.Length; i++)
        {
            @ref.bytes = new byte[sizes[i]];
            @ref.offset = 0;
            @ref.length = sizes[i];
            try
            {
                AssertEquals(i, hash.Add(@ref));
            }
            catch (MaxBytesLengthExceededException e)
            {
                if (i < sizes.Length - 1)
                    Fail("unexpected exception at size: " + sizes[i]);
                throw e;
            }
        }
    }

    /// <summary>
    /// Test method for {@link org.apache.lucene.util.BytesRefHash#addByPoolOffset(int)} .
    /// </summary>
    public virtual void TestAddByPoolOffset()
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        BytesRef scratch = new BytesRef();
        BytesRefHash offsetHash = NewHash(pool);
        int num = AtLeast(2);
        for (int j = 0; j < num; j++)
        {
            HashSet<string> strings = new HashSet();
            int uniqueCount = 0;
            for (int i = 0; i < 797; i++)
            {
                string str;
                do
                {
                    str = TestUtil.RandomRealisticUnicodeString(Random(), 1000);
                }
                while (str.Length() == 0);
                @ref.CopyChars(str);
                int count = hash.Count();
                int key = hash.Add(@ref.Get());
                if (key >= 0)
                {
                    AssertTrue(strings.Add(str));
                    AssertEquals(uniqueCount, key);
                    AssertEquals(hash.Count, count + 1);
                    int offsetKey = offsetHash.AddByPoolOffset(hash.ByteStart(key));
                    AssertEquals(uniqueCount, offsetKey);
                    AssertEquals(offsetHash.Count, count + 1);
                    uniqueCount++;
                }
                else
                {
                    AssertFalse(strings.Add(str));
                    AssertTrue((-key) - 1 < count);
                    AssertEquals(str, hash.Get((-key) - 1, scratch).Utf8ToString());
                    AssertEquals(count, hash.Count);
                    int offsetKey = offsetHash.AddByPoolOffset(hash.ByteStart((-key) - 1));
                    AssertTrue((-offsetKey) - 1 < count);
                    AssertEquals(str, hash.Get((-offsetKey) - 1, scratch).Utf8ToString());
                    AssertEquals(count, hash.Count);
                }
            }

            AssertAllIn(strings, hash);
            foreach (string @string in strings)
            {
                @ref.CopyChars(@string);
                int key = hash.Add(@ref.Get());
                BytesRef bytesRef = offsetHash.Get((-key) - 1, scratch);
                AssertEquals(@ref.Get(), bytesRef);
            }

            hash.Clear();
            AssertEquals(0, hash.Count);
            offsetHash.Clear();
            AssertEquals(0, offsetHash.Count);
            // init for the next round
            hash.Reinit();
            offsetHash.Reinit();
        }
    }

    private void AssertAllIn(HashSet<string> strings, BytesRefHash hash)
    {
        BytesRefBuilder @ref = new BytesRefBuilder();
        BytesRef scratch = new BytesRef();
        int count = hash.Count();
        foreach (string @string in strings)
        {
            @ref.CopyChars(@string);
            // add again to check duplicates
            int key = hash.Add(@ref.Get());
            AssertEquals(@string, hash.Get((-key) - 1, scratch).Utf8ToString());
            AssertEquals(count, hash.Count);
            AssertTrue("key: " + key + " count: " + count + " string: " + @string, key < count);
        }
    }
}
