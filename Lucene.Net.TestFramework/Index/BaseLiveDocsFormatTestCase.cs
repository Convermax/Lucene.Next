using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Tests.Index;
public abstract class BaseLiveDocsFormatTestCase : LuceneTestCase
{
    /// <summary>
    /// Returns the codec to run tests against
    /// </summary>
    protected abstract Codec GetCodec();
    private Codec savedCodec;
    public override void SetUp()
    {
        base.SetUp();
        // set the default codec, so adding test cases to this isn't fragile
        savedCodec = Codec.GetDefault();
        Codec.SetDefault(GetCodec());
    }

    public override void TearDown()
    {
        // restore
        Codec.SetDefault(savedCodec);
        base.TearDown();
    }

    public virtual void TestDenseLiveDocs()
    {
        int maxDoc = TestUtil.NextInt(Random(), 3, 1000);
        TestSerialization(maxDoc, maxDoc - 1, false);
        TestSerialization(maxDoc, maxDoc - 1, true);
    }

    public virtual void TestEmptyLiveDocs()
    {
        int maxDoc = TestUtil.NextInt(Random(), 3, 1000);
        TestSerialization(maxDoc, 0, false);
        TestSerialization(maxDoc, 0, true);
    }

    public virtual void TestSparseLiveDocs()
    {
        int maxDoc = TestUtil.NextInt(Random(), 3, 1000);
        TestSerialization(maxDoc, 1, false);
        TestSerialization(maxDoc, 1, true);
    }

    [Monster("Uses lots of memory")]
    public virtual void TestOverflow()
    {
        TestSerialization(IndexWriter.MAX_DOCS, IndexWriter.MAX_DOCS - 7, false);
    }

    private void TestSerialization(int maxDoc, int numLiveDocs, bool fixedBitSet)
    {
        Codec codec = Codec.GetDefault();
        LiveDocsFormat format = codec.LiveDocsFormat();
        FixedBitSet liveDocs = new FixedBitSet(maxDoc);
        if (numLiveDocs > maxDoc / 2)
        {
            liveDocs[0] = maxDoc;
            for (int i = 0; i < maxDoc - numLiveDocs; ++i)
            {
                int clearBit;
                do
                {
                    clearBit = Random().NextInt(maxDoc);
                }
                while (liveDocs[clearBit] == false);
                liveDocs.Clear(clearBit);
            }
        }
        else
        {
            for (int i = 0; i < numLiveDocs; ++i)
            {
                int setBit;
                do
                {
                    setBit = Random().NextInt(maxDoc);
                }
                while (liveDocs[setBit]);
                liveDocs.Set(setBit);
            }
        }

        Bits bits;
        if (fixedBitSet)
        {
            bits = liveDocs;
        }
        else
        {
            // Make sure the impl doesn't only work with a FixedBitSet
            bits = new AnonymousBits(liveDocs);
        }

        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.SegmentInfo si = new Org.Apache.Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "foo", maxDoc, Random().NextBoolean(), false, codec, Collections.EmptyMap(), StringHelper.RandomId(), Collections.EmptyMap(), null);
        SegmentCommitInfo sci = new SegmentCommitInfo(si, 0, 0, 0, -1, -1, StringHelper.RandomId());
        format.WriteLiveDocs(bits, dir, sci, maxDoc - numLiveDocs, IOContext.DEFAULT);
        sci = new SegmentCommitInfo(si, maxDoc - numLiveDocs, 0, 1, -1, -1, StringHelper.RandomId());
        Bits bits2 = format.ReadLiveDocs(dir, sci, IOContext.READONCE);
        AssertEquals(maxDoc, bits2.Length());
        for (int i = 0; i < maxDoc; ++i)
        {
            AssertEquals(bits[i], bits2[i]);
        }

        dir.Dispose();
    }

    private sealed class AnonymousBits : Bits
    {
        public bool Get(int index)
        {
            return liveDocs[index];
        }

        public int Length()
        {
            return liveDocs.Length();
        }

        private readonly FixedBitSet liveDocs;
        public AnonymousBits(FixedBitSet liveDocs)
        {
            this.liveDocs = liveDocs;
        }
    }
}