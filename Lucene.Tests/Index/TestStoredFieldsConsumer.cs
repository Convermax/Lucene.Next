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

namespace Lucene.Index;
public class TestStoredFieldsConsumer : LuceneTestCase
{
    public virtual void TestFinish()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Lucene.Util.Version.LATEST, null, "_0", -1, false, false, iwc.GetCodec(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
        AtomicInt32 startDocCounter = new AtomicInt32(), finishDocCounter = new AtomicInt32();
        StoredFieldsConsumer consumer = new AnonymousStoredFieldsConsumer(iwc.GetCodec(), dir, si, startDocCounter, finishDocCounter);
        int numDocs = 3;
        consumer.Finish(numDocs);
        si.SetMaxDoc(numDocs);
        SegmentWriteState state = new SegmentWriteState(null, dir, si, new FieldInfos(new FieldInfo[0]), null, IOContext.Flush(new FlushInfo(numDocs, 10)));
        consumer.Flush(state, null);
        dir.Dispose();
        AssertEquals(numDocs, startDocCounter.Get());
        AssertEquals(numDocs, finishDocCounter.Get());
    }

    private sealed class AnonymousStoredFieldsConsumer : StoredFieldsConsumer
    {
        internal override void StartDocument(int docID)
        {
            base.StartDocument(docID);
            startDocCounter.IncrementAndGet();
        }

        internal override void FinishDocument()
        {
            base.FinishDocument();
            finishDocCounter.IncrementAndGet();
        }

        private readonly Lucene.Codecs.Codec codec;
        private readonly Lucene.Store.Directory dir;
        private readonly Lucene.Index.SegmentInfo si;
        private readonly AtomicInt32 startDocCounter;
        private readonly AtomicInt32 finishDocCounter;
        public AnonymousStoredFieldsConsumer(Lucene.Codecs.Codec codec, Lucene.Store.Directory dir, Lucene.Index.SegmentInfo si, AtomicInt32 startDocCounter, AtomicInt32 finishDocCounter) : base(codec, dir, si)
        {
            this.dir = dir;
            this.si = si;
            this.startDocCounter = startDocCounter;
            this.finishDocCounter = finishDocCounter;
        }
    }
}