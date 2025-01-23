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
using static Org.Apache.Lucene.Search.ConjunctionScorer;

namespace Lucene.Index;
public class TestTermsHashPerField : LuceneTestCase
{
    private static TermsHashPerField CreateNewHash(AtomicInt32 newCalled, AtomicInt32 addCalled)
    {
        IntBlockPool intBlockPool = new IntBlockPool();
        ByteBlockPool byteBlockPool = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
        ByteBlockPool termBlockPool = new ByteBlockPool(new ByteBlockPool.DirectAllocator());
        TermsHashPerField hash = new AnonymousTermsHashPerField(1, intBlockPool, byteBlockPool, termBlockPool, Counter.NewCounter(), null, "testfield", IndexOptions.DOCS_AND_FREQS, newCalled, addCalled);
        return hash;
    }

    private sealed class AnonymousTermsHashPerField : TermsHashPerField
    {
        private FreqProxTermsWriterPerField.FreqProxPostingsArray freqProxPostingsArray;
        internal override void NewTerm(int termID, int docID)
        {
            newCalled.IncrementAndGet();
            FreqProxTermsWriterPerField.FreqProxPostingsArray postings = freqProxPostingsArray;
            postings.lastDocIDs[termID] = docID;
            postings.lastDocCodes[termID] = docID << 1;
            postings.termFreqs[termID] = 1;
        }

        internal override void AddTerm(int termID, int docID)
        {
            addCalled.IncrementAndGet();
            FreqProxTermsWriterPerField.FreqProxPostingsArray postings = freqProxPostingsArray;
            if (docID != postings.lastDocIDs[termID])
            {
                if (1 == postings.termFreqs[termID])
                {
                    WriteVInt(0, postings.lastDocCodes[termID] | 1);
                }
                else
                {
                    WriteVInt(0, postings.lastDocCodes[termID]);
                    WriteVInt(0, postings.termFreqs[termID]);
                }

                postings.termFreqs[termID] = 1;
                postings.lastDocCodes[termID] = (docID - postings.lastDocIDs[termID]) << 1;
                postings.lastDocIDs[termID] = docID;
            }
            else
            {
                postings.termFreqs[termID] = checked(postings.termFreqs[termID] + 1);
            }
        }

        internal override void NewPostingsArray()
        {
            freqProxPostingsArray = (FreqProxTermsWriterPerField.FreqProxPostingsArray)(postingsArray);
        }

        internal override ParallelPostingsArray CreatePostingsArray(int size)
        {
            return new FreqProxTermsWriterPerField.FreqProxPostingsArray(size, true, false, false);
        }

        private readonly int streamCount;
        private readonly Lucene.Util.IntBlockPool intBlockPool;
        private readonly Lucene.Util.ByteBlockPool byteBlockPool;
        private readonly Lucene.Util.ByteBlockPool termBlockPool;
        private readonly Lucene.Util.Counter bytesUsed;
        private readonly Lucene.Index.TermsHashPerField nextPerField;
        private readonly string fieldName;
        private readonly Lucene.Index.IndexOptions indexOptions;
        private readonly AtomicInt32 newCalled;
        private readonly AtomicInt32 addCalled;
        public AnonymousTermsHashPerField(int streamCount, Lucene.Util.IntBlockPool intBlockPool, Lucene.Util.ByteBlockPool byteBlockPool, Lucene.Util.ByteBlockPool termBlockPool, Lucene.Util.Counter bytesUsed, Lucene.Index.TermsHashPerField nextPerField, string fieldName, Lucene.Index.IndexOptions indexOptions, AtomicInt32 newCalled, AtomicInt32 addCalled) : base(streamCount, intBlockPool, byteBlockPool, termBlockPool, bytesUsed, nextPerField, fieldName, indexOptions)
        {
            this.intBlockPool = intBlockPool;
            this.byteBlockPool = byteBlockPool;
            this.termBlockPool = termBlockPool;
            this.newCalled = newCalled;
            this.addCalled = addCalled;
        }
    }

    internal virtual bool AssertDocAndFreq(ByteSliceReader reader, FreqProxTermsWriterPerField.FreqProxPostingsArray postingsArray, int prevDoc, int termId, int doc, int frequency)
    {
        int docId = prevDoc;
        int freq;
        bool eof = reader.Eof();
        if (eof)
        {
            docId = postingsArray.lastDocIDs[termId];
            freq = postingsArray.termFreqs[termId];
        }
        else
        {
            int code = reader.ReadVInt();
            docId += code >>> 1;
            if ((code & 1) != 0)
            {
                freq = 1;
            }
            else
            {
                freq = reader.ReadVInt();
            }
        }

        AssertEquals("docID mismatch eof: " + eof, doc, docId);
        AssertEquals("freq mismatch eof: " + eof, frequency, freq);
        return eof;
    }

    public virtual void TestAddAndUpdateTerm()
    {
        AtomicInt32 newCalled = new AtomicInt32(0);
        AtomicInt32 addCalled = new AtomicInt32(0);
        TermsHashPerField hash = CreateNewHash(newCalled, addCalled);
        hash.Start(null, true);
        // tid = 0;
        hash.Add(NewBytesRef("start"), 0);
        // tid = 1;
        hash.Add(NewBytesRef("foo"), 0);
        // tid = 2;
        hash.Add(NewBytesRef("bar"), 0);
        hash.Finish();
        hash.Add(NewBytesRef("bar"), 1);
        // tid = 3;
        hash.Add(NewBytesRef("foobar"), 1);
        hash.Add(NewBytesRef("bar"), 1);
        hash.Add(NewBytesRef("bar"), 1);
        hash.Add(NewBytesRef("foobar"), 1);
        // tid = 4;
        hash.Add(NewBytesRef("verylongfoobarbaz"), 1);
        hash.Finish();
        hash.Add(NewBytesRef("verylongfoobarbaz"), 2);
        // tid = 5;
        hash.Add(NewBytesRef("boom"), 2);
        hash.Finish();
        hash.Add(NewBytesRef("verylongfoobarbaz"), 3);
        // tid = 6;
        hash.Add(NewBytesRef("end"), 3);
        hash.Finish();
        AssertEquals(7, newCalled.Get());
        AssertEquals(6, addCalled.Get());
        ByteSliceReader reader = new ByteSliceReader();
        hash.InitReader(reader, 0, 0);
        AssertTrue(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 0, 0, 0, 1));
        hash.InitReader(reader, 1, 0);
        AssertTrue(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 0, 1, 0, 1));
        hash.InitReader(reader, 2, 0);
        AssertFalse(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 0, 2, 0, 1));
        AssertTrue(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 2, 2, 1, 3));
        hash.InitReader(reader, 3, 0);
        AssertTrue(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 0, 3, 1, 2));
        hash.InitReader(reader, 4, 0);
        AssertFalse(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 0, 4, 1, 1));
        AssertFalse(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 1, 4, 2, 1));
        AssertTrue(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 2, 4, 3, 1));
        hash.InitReader(reader, 5, 0);
        AssertTrue(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 0, 5, 2, 1));
        hash.InitReader(reader, 6, 0);
        AssertTrue(AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), 0, 6, 3, 1));
    }
    class Posting
    {
        public int termId = -1;
        public readonly TreeMap<int, int> docAndFreq = new TreeMap<int, int>();
    }

    public virtual void TestAddAndUpdateRandom()
    {
        AtomicInt32 newCalled = new AtomicInt32(0);
        AtomicInt32 addCalled = new AtomicInt32(0);
        TermsHashPerField hash = CreateNewHash(newCalled, addCalled);
        hash.Start(null, true);
        Dictionary<BytesRef, Posting> postingMap = new Dictionary<BytesRef, Posting>();
        int numStrings = 1 + Random().NextInt(200);
        for (int i = 0; i < numStrings; i++)
        {
            string randomString = RandomStrings.RandomRealisticUnicodeOfCodepointLengthBetween(Random(), 1, 10);
            postingMap.PutIfAbsent(NewBytesRef(randomString), new Posting());
        }

        IList<BytesRef> bytesRefs = new List<BytesRef>(postingMap.KeySet());
        Collections.Sort(bytesRefs);
        int numDocs = 1 + Random().NextInt(200);
        int termOrd = 0;
        for (int doc = 0; doc < numDocs; doc++)
        {
            int numTerms = 1 + Random().NextInt(200);
            for (int j = 0; j < numTerms; j++)
            {
                BytesRef @ref = RandomPicks.RandomFrom(Random(), bytesRefs);
                Posting posting = postingMap[@ref];
                if (posting.termId == -1)
                {
                    posting.termId = termOrd++;
                }

                posting.docAndFreq.Merge(doc, 1, (l, r) => l + r);
                hash.Add(@ref, doc);
            }

            hash.Finish();
        }

        IList<Posting> values = postingMap.Values().Stream().Filter(((x) => x.termId != -1)).Collect(Collectors.ToList<Posting>());
        // term order doesn't matter
        Collections.Shuffle(values, Random());
        ByteSliceReader reader = new ByteSliceReader();
        foreach (Posting p in values)
        {
            hash.InitReader(reader, p.termId, 0);
            bool eof = false;
            int prefDoc = 0;
            foreach (KeyValuePair<int, int> entry in p.docAndFreq.EntrySet())
            {
                AssertFalse("the reader must not be EOF here", eof);
                eof = AssertDocAndFreq(reader, (FreqProxTermsWriterPerField.FreqProxPostingsArray)(hash.postingsArray), prefDoc, p.termId, entry.GetKey(), entry.GetValue());
                prefDoc = entry.GetKey();
            }

            AssertTrue("the last posting must be EOF on the reader", eof);
        }
    }

    internal class Posting
    {
        internal int termId = -1;
        internal readonly TreeMap<int, int> docAndFreq = new TreeMap();
    }

    public virtual void TestWriteBytes()
    {
        for (int i = 0; i < 100; i++)
        {
            AtomicInt32 newCalled = new AtomicInt32(0);
            AtomicInt32 addCalled = new AtomicInt32(0);
            TermsHashPerField hash = CreateNewHash(newCalled, addCalled);
            hash.Start(null, true);
            // tid = 0;
            hash.Add(NewBytesRef("start"), 0);
            int size = TestUtil.NextInt(Random(), 50000, 100000);
            byte[] randomData = new byte[size];
            Random().NextBytes(randomData);
            int offset = 0;
            while (offset < randomData.Length)
            {
                int writeLength = Math.Min(randomData.Length - offset, TestUtil.NextInt(Random(), 1, 200));
                hash.WriteBytes(0, randomData, offset, writeLength);
                offset += writeLength;
            }

            ByteSliceReader reader = new ByteSliceReader();
            reader.Init(hash.bytePool, 0, hash.bytePool.byteOffset + hash.bytePool.byteUpto);
            foreach (byte expected in randomData)
            {
                AssertEquals(expected, reader.ReadByte());
            }
        }
    }
}