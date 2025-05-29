using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Codecs.Uniformsplit;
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

namespace Org.Apache.Lucene.Codecs.Uniformsplit;
public class TestFSTDictionary : LuceneTestCase
{
    public virtual void TestEmptyTermSupported()
    {
        FSTDictionary indexDictionary = CreateFSTDictionary(Collections.SingletonList(new BytesRef()), new int[] { 588 });
        AssertEquals(588, indexDictionary.Browser().SeekBlock(new BytesRef()));
    }

    public virtual void TestRepeatedTermNotAllowed()
    {
        foreach (BytesRef term in new BytesRef[]
        {
            new BytesRef(),
            new BytesRef("a")
        }

        )
        {
            try
            {
                CreateFSTDictionary(Arrays.AsList(term, term), new int[] { 0, 1 });
                Fail("Expected exception not thrown");
            }
            catch (Exception e)
            {
                AssertSame(typeof(NotSupportedException), e.GetType());
            }
        }
    }

    public virtual void TestRepeatedOutputAllowed()
    {
        BytesRef[] terms = new[]
        {
            new BytesRef("a"),
            new BytesRef("b")
        };
        FSTDictionary indexDictionary = CreateFSTDictionary(Arrays.AsList(terms), new int[] { 588, 588 });
        AssertEquals(588, indexDictionary.Browser().SeekBlock(new BytesRef("a")));
        AssertEquals(588, indexDictionary.Browser().SeekBlock(new BytesRef("b")));
    }

    public virtual void TestSerialization()
    {
        IList<string> vocab = DummyArrays.AsList("aswoon", "asyl", "asyla", "asyllabic");
        foreach (bool shouldEncode in new bool[]
        {
            false,
            true
        }

        )
        {
            FSTDictionary srcDictionary = CreateFSTDictionary(vocab);
            FSTDictionary fstDictionary = SerializeAndReadDictionary(srcDictionary, shouldEncode);
            AssertNotSame(srcDictionary, fstDictionary);
            AssertEquals(-1L, fstDictionary.Browser().SeekBlock(new BytesRef()));
            AssertNotSame(-1L, fstDictionary.Browser().SeekBlock(new BytesRef("aswoon")));
            AssertNotSame(-1L, fstDictionary.Browser().SeekBlock(new BytesRef("z")));
        }
    }

    public virtual void TestSerializationEmptyTerm()
    {
        foreach (bool shouldEncode in new bool[]
        {
            false,
            true
        }

        )
        {
            FSTDictionary srcDictionary = CreateFSTDictionary(Collections.SingletonList(new BytesRef()), new int[1]);
            FSTDictionary fstDictionary = SerializeAndReadDictionary(srcDictionary, shouldEncode);
            AssertNotSame(srcDictionary, fstDictionary);
            AssertEquals(0, fstDictionary.Browser().SeekBlock(new BytesRef()));
        }
    }

    public virtual void TestCommonPrefixes()
    {
        IList<string> vocab = new List();
        vocab.Add("aswoon");
        vocab.Add("asyl");
        vocab.Add("asyla");
        vocab.Add("asyllabic");
        vocab.Add("asylum");
        vocab.Add("asylums");
        vocab.Add("asymmetric");
        vocab.Add("asymmetrical");
        vocab.Add("asymmetrically");
        vocab.Add("asymmetries");
        vocab.Add("asymmetry");
        vocab.Add("asymptomatic");
        vocab.Add("asymptomatically");
        vocab.Add("asymptote");
        vocab.Add("asymptotes");
        vocab.Add("asymptotic");
        vocab.Add("asymptotical");
        vocab.Add("asymptotically");
        vocab.Add("asynapses");
        vocab.Add("asynapsis");
        int[] blockFPs = new int[vocab.Count];
        for (int i = 0; i < blockFPs.Length; i++)
        {
            blockFPs[i] = i;
        }

        IList<BytesRef> blockKeys = vocab.Stream().Map(BytesRef.New()).ToList();
        FSTDictionary indexDictionary = CreateFSTDictionary(blockKeys, blockFPs);
        IndexDictionary.Browser browser = indexDictionary.Browser();
        for (int i = 0; i < vocab.Count; i++)
        {
            AssertEquals(blockFPs[i], browser.SeekBlock(blockKeys[i]));
        }

        AssertEquals(blockFPs[vocab.Count - 1], browser.SeekBlock(new BytesRef("zoo")));
        AssertEquals(-1, browser.SeekBlock(new BytesRef("A")));
        AssertEquals(blockFPs[9], browser.SeekBlock(new BytesRef("asymmetriesz")));
    }

    private static FSTDictionary CreateFSTDictionary(IList<BytesRef> blockKeys, int[] blockFPs)
    {
        FSTDictionary.Builder builder = new FSTDictionary.Builder();
        for (int i = 0; i < blockKeys.Count; i++)
        {
            builder.Add(blockKeys[i], blockFPs[i]);
        }

        return builder.Build();
    }

    private static FSTDictionary CreateFSTDictionary(IList<string> vocab)
    {
        FSTDictionary.Builder builder = new FSTDictionary.Builder();
        for (int i = 0; i < vocab.Count; i++)
        {
            builder.Add(new BytesRef(vocab[i]), i);
        }

        return builder.Build();
    }

    private static FSTDictionary SerializeAndReadDictionary(FSTDictionary srcDictionary, bool shouldEncrypt)
    {
        ByteBuffersDataOutput output = ByteBuffersDataOutput.NewResettableInstance();
        srcDictionary.Write(output, shouldEncrypt ? Rot13CypherTestUtil.GetBlockEncoder() : null);
        // We must load the FST on-heap since we use a ByteBuffersDataInput which is not an instance of
        // IndexInput.
        return FSTDictionary.Read(output.ToDataInput(), shouldEncrypt ? Rot13CypherTestUtil.GetBlockDecoder() : null, true);
    }
}