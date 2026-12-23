using static Lucene.Codecs.Lucene103.Blocktree.TrieBuilder;
using Lucene.Store;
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

namespace Lucene.Codecs.Lucene103.Blocktree;
public class TestTrie : LuceneTestCase
{
    public virtual void TestStrategyChoose()
    {
        // bits use 32 bytes while reverse_array use 31 bytes, choose reverse_array
        AssertSame(ChildSaveStrategy.REVERSE_ARRAY, ChildSaveStrategyUtils.Choose(0, 255, 226));
        // bits use 32 bytes while array use 31 bytes, choose array
        AssertSame(ChildSaveStrategy.ARRAY, ChildSaveStrategyUtils.Choose(0, 255, 32));
        // array and bits both use 32 position bytes, we choose bits.
        AssertSame(ChildSaveStrategy.BITS, ChildSaveStrategyUtils.Choose(0, 255, 33));
        // reverse_array and bits both use 32 position bytes, we choose bits.
        AssertSame(ChildSaveStrategy.BITS, ChildSaveStrategyUtils.Choose(0, 255, 225));
    }

    public virtual void TestRandomTerms()
    {
        Func<byte[]> supplier = TestTrie.RandomBytes;
        TestTrieBuilder(supplier, AtLeast(1000));
        TestTrieLookup(supplier, 12);
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestVeryLongTerms()
    {
        Func<byte[]> supplier = (() =>
        {
            byte[] bytes = new byte[65535];
            for (int i = 1; i < bytes.Length; i++)
            {
                bytes[i] = (byte)(Random().NextInt(i / 256 + 1));
            }

            return bytes;
        });
        TestTrieLookup(supplier, 5);
    }

    public virtual void TestOneByteTerms()
    {
        // heavily test single byte terms to generate various label distribution.
        Func<byte[]> supplier = (() => new byte[]
        {
            (byte)(Random().NextInt())
        }

        );
        int round = AtLeast(5);
        for (int i = 0; i < round; i++)
        {
            TestTrieLookup(supplier, 10);
        }
    }

    private void TestTrieBuilder(Func<byte[]> randomBytesSupplier, int count)
    {
        IDictionary<BytesRef, TrieBuilder.Output> expected = new TreeMap<BytesRef, TrieBuilder.Output>();
        expected.Put(new BytesRef(""), new TrieBuilder.Output(0L, false, new BytesRef("emptyOutput")));
        for (int i = 0; i < count; i++)
        {
            BytesRef key = new BytesRef(randomBytesSupplier.Get());
            TrieBuilder.Output value = new TrieBuilder.Output(Random().NextLong(1L << 62), Random().NextBoolean(), new BytesRef(randomBytesSupplier.Get()));
            expected.Put(key, value);
        }

        TrieBuilder trieBuilder = TrieBuilder.BytesRefToTrie(new BytesRef(""), new TrieBuilder.Output(0L, false, new BytesRef("emptyOutput")));
        foreach (var entry in expected.EntrySet())
        {
            if (entry.GetKey().Equals(new BytesRef("")))
            {
                continue;
            }

            TrieBuilder add = TrieBuilder.BytesRefToTrie(entry.GetKey(), entry.GetValue());
            trieBuilder.Append(add);
        }

        IDictionary<BytesRef, TrieBuilder.Output> actual = new TreeMap<BytesRef, TrieBuilder.Output>();
        trieBuilder.Visit((k, v) => actual.Put(k, v));
        AssertEquals(expected, actual);
    }

    private void TestTrieLookup(Func<byte[]> randomBytesSupplier, int round)
    {
        for (int iter = 1; iter <= round; iter++)
        {
            IDictionary<BytesRef, TrieBuilder.Output> expected = new TreeMap<BytesRef, TrieBuilder.Output>();
            expected.Put(new BytesRef(""), new TrieBuilder.Output(0L, false, new BytesRef("emptyOutput")));
            int n = 1 << iter;
            for (int i = 0; i < n; i++)
            {
                BytesRef key = new BytesRef(randomBytesSupplier.Get());
                TrieBuilder.Output value = new TrieBuilder.Output(Random().NextLong(1L << 62), Random().NextBoolean(), Random().NextBoolean() ? null : new BytesRef(randomBytesSupplier.Get()));
                expected.Put(key, value);
            }

            TrieBuilder trieBuilder = TrieBuilder.BytesRefToTrie(new BytesRef(""), new TrieBuilder.Output(0L, false, new BytesRef("emptyOutput")));
            foreach (var entry in expected.EntrySet())
            {
                if (entry.GetKey().Equals(new BytesRef("")))
                {
                    continue;
                }

                TrieBuilder add = TrieBuilder.BytesRefToTrie(entry.GetKey(), entry.GetValue());
                trieBuilder.Append(add);
            }

            using (Lucene.Store.Directory directory = NewDirectory())
            {
                using (Lucene.Store.IndexOutput index = directory.CreateOutput("index", IOContext.DEFAULT))
                using (Lucene.Store.IndexOutput meta = directory.CreateOutput("meta", IOContext.DEFAULT))
                {
                    trieBuilder.Save(meta, index);
                }

                using (IndexInput indexIn = directory.OpenInput("index", IOContext.DEFAULT))
                using (IndexInput metaIn = directory.OpenInput("meta", IOContext.DEFAULT))
                {
                    long start = metaIn.ReadVLong();
                    long rootFP = metaIn.ReadVLong();
                    long end = metaIn.ReadVLong();
                    TrieReader reader = new TrieReader(indexIn.Slice("outputs", start, end - start), rootFP);
                    foreach (KeyValuePair<BytesRef, TrieBuilder.Output> entry in expected.EntrySet())
                    {
                        AssertResult(reader, entry.GetKey(), entry.GetValue());
                    }

                    int testNotFound = AtLeast(100);
                    for (int i = 0; i < testNotFound; i++)
                    {
                        BytesRef key = new BytesRef(RandomBytes());
                        while (expected.ContainsKey(key))
                        {
                            key = new BytesRef(RandomBytes());
                        }

                        BytesRef lastK = new BytesRef();
                        foreach (BytesRef k in expected.KeySet())
                        {
                            if (k.CompareTo(key) > 0)
                            {
                                if (Asserts.Enabled && !(lastK.CompareTo(key) < 0))
                                    throw new InvalidOperationException("lastK.CompareTo(key)<0");
                                int mismatch1 = DummyArrays.Mismatch(lastK.bytes, lastK.offset, lastK.offset + lastK.length, key.bytes, key.offset, key.offset + key.length);
                                int mismatch2 = DummyArrays.Mismatch(k.bytes, k.offset, k.offset + k.length, key.bytes, key.offset, key.offset + key.length);
                                AssertNotFoundOnLevelN(reader, key, Math.Max(mismatch1, mismatch2));
                                break;
                            }

                            lastK = k;
                        }
                    }
                }
            }
        }
    }

    private static byte[] RandomBytes()
    {
        var random = NonAssertingRandom(Random());
        byte[] bytes = new byte[random.NextInt(256) + 1];
        for (int i = 1; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(random.NextInt(1 << (i % 9)));
        }

        return bytes;
    }

    private static void AssertResult(TrieReader reader, BytesRef term, TrieBuilder.Output expected)
    {
        TrieReader.Node parent = reader.root;
        TrieReader.Node child = new TrieReader.Node();
        for (int i = 0; i < term.length; i++)
        {
            TrieReader.Node found = reader.LookupChild(term.bytes[i + term.offset] & 0xFF, parent, child);
            DummyAssert.AssertNotNull(found);
            parent = child;
            child = new TrieReader.Node();
        }

        AssertTrue(parent.HasOutput());
        AssertEquals(expected.fp, parent.outputFp);
        AssertEquals(expected.hasTerms, parent.hasTerms);
        if (expected.floorData == null)
        {
            AssertFalse(parent.IsFloor());
        }
        else
        {
            byte[] bytes = new byte[expected.floorData.length];
            parent.FloorData(reader).ReadBytes(bytes, 0, bytes.Length);
            AssertArrayEquals(BytesRef.DeepCopyOf(expected.floorData).bytes, bytes);
        }
    }

    private static void AssertNotFoundOnLevelN(TrieReader reader, BytesRef term, int n)
    {
        TrieReader.Node parent = reader.root;
        TrieReader.Node child = new TrieReader.Node();
        for (int i = 0; i < term.length; i++)
        {
            TrieReader.Node found = reader.LookupChild(term.bytes[i + term.offset] & 0xFF, parent, child);
            if (i == n)
            {
                AssertNull(found);
                break;
            }

            DummyAssert.AssertNotNull(found);
            parent = child;
            child = new TrieReader.Node();
        }
    }
}