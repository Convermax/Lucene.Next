using Lucene.Codecs;
using Lucene.Index;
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
using Version = Org.Apache.Lucene.Util.Version;

namespace Lucene.Tests.Index;
public abstract class BaseLiveDocsFormatTestCase : LuceneTestCase
{
    /// <summary>
    /// Returns the codec to run tests against
    /// </summary>
    protected abstract Codec GetCodec();
    private Codec savedCodec;
    public BaseLiveDocsFormatTestCase()
    {
        base.SetUp();
        // set the default codec, so adding test cases to this isn't fragile
        savedCodec = Codec.GetDefault();
        Codec.SetDefault(GetCodec());
    }

    public override void Dispose()
    {
        // restore
        Codec.SetDefault(savedCodec);
        base.Dispose();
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
            liveDocs.Set(0, maxDoc);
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

        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "foo", maxDoc, Random().NextBoolean(), false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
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