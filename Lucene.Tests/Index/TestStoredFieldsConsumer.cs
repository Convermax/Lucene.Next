using Lucene.Codecs;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestStoredFieldsConsumer : LuceneTestCase
{
    public virtual void TestFinish()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig();
        SegmentInfo si = new SegmentInfo(dir, Version.LATEST, null, "_0", -1, false, false, iwc.GetCodec(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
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

        private readonly Codec codec;
        private readonly Directory dir;
        private readonly SegmentInfo si;
        private readonly AtomicInt32 startDocCounter;
        private readonly AtomicInt32 finishDocCounter;
        public AnonymousStoredFieldsConsumer(Codec codec, Directory dir, SegmentInfo si, AtomicInt32 startDocCounter, AtomicInt32 finishDocCounter) : base(codec, dir, si)
        {
            this.dir = dir;
            this.si = si;
            this.startDocCounter = startDocCounter;
            this.finishDocCounter = finishDocCounter;
        }
    }
}
