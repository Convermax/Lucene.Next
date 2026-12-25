using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Codecs.Lucene103.BlockTree.TrieBuilder;

namespace Lucene.Codecs.Lucene103.BlockTree;

public class TestTrie : LuceneTestCase
{
    public virtual void TestStrategyChoose()
    {
        // bits use 32 bytes while reverse_array use 31 bytes, choose reverse_array
        AssertSame(ChildSaveStrategy.ReverseArray, ChildSaveStrategyExtensions.Choose(0, 255, 226));
        // bits use 32 bytes while array use 31 bytes, choose array
        AssertSame(ChildSaveStrategy.Array, ChildSaveStrategyExtensions.Choose(0, 255, 32));
        // array and bits both use 32 position bytes, we choose bits.
        AssertSame(ChildSaveStrategy.Bits, ChildSaveStrategyExtensions.Choose(0, 255, 33));
        // reverse_array and bits both use 32 position bytes, we choose bits.
        AssertSame(ChildSaveStrategy.Bits, ChildSaveStrategyExtensions.Choose(0, 255, 225));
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
        Func<byte[]> supplier = () =>
        {
            byte[] bytes = new byte[65535];
            for (int i = 1; i < bytes.Length; i++)
            {
                bytes[i] = (byte)Random().NextInt(i / 256 + 1);
            }

            return bytes;
        };
        TestTrieLookup(supplier, 5);
    }

    public virtual void TestOneByteTerms()
    {
        // heavily test single byte terms to generate various label distribution.
        Func<byte[]> supplier = () => new byte[]
        {
            (byte)Random().NextInt()
        }

        ;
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
        foreach (var entry in expected.GetEntrySet())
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
            foreach (var entry in expected.GetEntrySet())
            {
                if (entry.GetKey().Equals(new BytesRef("")))
                {
                    continue;
                }

                TrieBuilder add = TrieBuilder.BytesRefToTrie(entry.GetKey(), entry.GetValue());
                trieBuilder.Append(add);
            }

            using (Directory directory = NewDirectory())
            {
                using (IndexOutput index = directory.CreateOutput("index", IOContext.Default))
                using (IndexOutput meta = directory.CreateOutput("meta", IOContext.Default))
                {
                    trieBuilder.Save(meta, index);
                }

                using (IndexInput indexIn = directory.OpenInput("index", IOContext.Default))
                using (IndexInput metaIn = directory.OpenInput("meta", IOContext.Default))
                {
                    long start = metaIn.ReadVLong();
                    long rootFP = metaIn.ReadVLong();
                    long end = metaIn.ReadVLong();
                    TrieReader reader = new TrieReader(indexIn.Slice("outputs", start, end - start), rootFP);
                    foreach (KeyValuePair<BytesRef, TrieBuilder.Output> entry in expected.GetEntrySet())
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
                                int mismatch1 = Arrays.Mismatch(lastK.Bytes, lastK.Offset, lastK.Offset + lastK.Length, key.Bytes, key.Offset, key.Offset + key.Length);
                                int mismatch2 = Arrays.Mismatch(k.Bytes, k.Offset, k.Offset + k.Length, key.Bytes, key.Offset, key.Offset + key.Length);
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
            bytes[i] = (byte)random.NextInt(1 << (i % 9));
        }

        return bytes;
    }

    private static void AssertResult(TrieReader reader, BytesRef term, TrieBuilder.Output expected)
    {
        TrieReader.Node parent = reader.root;
        TrieReader.Node child = new TrieReader.Node();
        for (int i = 0; i < term.Length; i++)
        {
            TrieReader.Node found = reader.LookupChild(term.Bytes[i + term.Offset] & 0xFF, parent, child);
            JUnitAssert.AssertNotNull(found);
            parent = child;
            child = new TrieReader.Node();
        }

        AssertTrue(parent.HasOutput);
        AssertEquals(expected.Fp, parent.outputFp);
        AssertEquals(expected.HasTerms, parent.hasTerms);
        if (expected.FloorData == null)
        {
            AssertFalse(parent.IsFloor);
        }
        else
        {
            byte[] bytes = new byte[expected.FloorData.Length];
            parent.FloorData(reader).ReadBytes(bytes, 0, bytes.Length);
            AssertArrayEquals(BytesRef.DeepCopyOf(expected.FloorData).Bytes, bytes);
        }
    }

    private static void AssertNotFoundOnLevelN(TrieReader reader, BytesRef term, int n)
    {
        TrieReader.Node parent = reader.root;
        TrieReader.Node child = new TrieReader.Node();
        for (int i = 0; i < term.Length; i++)
        {
            TrieReader.Node found = reader.LookupChild(term.Bytes[i + term.Offset] & 0xFF, parent, child);
            if (i == n)
            {
                AssertNull(found);
                break;
            }

            JUnitAssert.AssertNotNull(found);
            parent = child;
            child = new TrieReader.Node();
        }
    }
}
