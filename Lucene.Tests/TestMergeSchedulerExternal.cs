using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene;

public class TestMergeSchedulerExternal : LuceneTestCase
{
    internal volatile bool mergeCalled;
    internal volatile bool mergeThreadCreated;
    internal volatile bool excCalled;
    internal volatile InfoStream infoStream;
    private class MyMergeScheduler : ConcurrentMergeScheduler
    {
        public MyMergeScheduler(TestMergeSchedulerExternal pclass)
        {
            this.pclass = pclass;
        }

        private class MyMergeThread : ConcurrentMergeScheduler.MergeThread
        {
            public MyMergeThread(MyMergeScheduler pclass, IMergeSource mergeSource, MergePolicy.OneMerge merge) : base(pclass, mergeSource, merge)
            {
                this.pclass = pclass;
                this.pclass.pclass.mergeThreadCreated = true;
            }

            private readonly MyMergeScheduler pclass;
        }

        protected override MergeThread GetMergeThread(IMergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            MergeThread thread = new MyMergeThread(this, mergeSource, merge);
            thread.SetDaemon(true);
            thread.Name = "MyMergeThread";
            return thread;
        }

        protected override void HandleMergeException(Exception t)
        {
            this.pclass.excCalled = true;
            if (infoStream.IsEnabled("IW"))
            {
                infoStream.Message("IW", "TEST: now handleMergeException");
            }
        }

        protected override void DoMerge(IMergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            this.pclass.mergeCalled = true;
            base.DoMerge(mergeSource, merge);
        }

        private readonly TestMergeSchedulerExternal pclass;
    }

    private class FailOnlyOnMerge : MockDirectoryWrapper.Failure
    {
        public FailOnlyOnMerge(TestMergeSchedulerExternal pclass)
        {
            this.pclass = pclass;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContainsAnyOf("DoMerge"))
            {
                IOException ioe = new IOException("now failing during merge");
                StringWriter sw = new StringWriter();
                ioe.PrintStackTrace(sw);
                if (this.pclass.infoStream.IsEnabled("IW"))
                {
                    this.pclass.infoStream.Message("IW", "TEST: now throw exc:\n" + sw);
                }

                throw ioe;
            }
        }

        private readonly TestMergeSchedulerExternal pclass;
    }

    public override void Dispose()
    {
        base.Dispose();
        infoStream = null;
    }

    public virtual void TestSubclassConcurrentMergeScheduler()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(new FailOnlyOnMerge(this));
        Document doc = new Document();
        Field idField = NewStringField("id", "", Field.Store.Yes);
        doc.Add(idField);
        MyMergeScheduler mergeScheduler = new MyMergeScheduler(this);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergeScheduler = mergeScheduler;
        iwc.MaxBufferedDocs = 2;
        iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        iwc.MergePolicy = NewLogMergePolicy();
        MemoryStream baos = new MemoryStream();
        StreamWriter baoswriter = new StreamWriter(baos, Encoding.UTF8);
        baoswriter.AutoFlush = true;
        infoStream = new PrintStreamInfoStream(baoswriter);
        iwc.InfoStream = infoStream;
        IndexWriter writer = new IndexWriter(dir, iwc);
        LogMergePolicy logMP = (LogMergePolicy)writer.Config.MergePolicy;
        logMP.MergeFactor = 10;
        try
        {
            for (int i = 0; i < 60; i++)
            {
                writer.AddDocument(doc);
            }
        }
        catch (InvalidOperationException)
        {
        }

        mergeScheduler.Sync();
        writer.Rollback();
        try
        {
            AssertTrue(mergeThreadCreated);
            AssertTrue(mergeCalled);
            AssertTrue(excCalled);
        }
        catch (InvalidOperationException)
        {
            JavaSystem.Out.Println("TEST FAILED; IW infoStream output:");
            JavaSystem.Out.Println(baos.ToString(Encoding.UTF8));
            throw;
        }

        dir.Dispose();
    }

    private class ReportingMergeScheduler : MergeScheduler
    {
        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            MergePolicy.OneMerge merge;
            while ((merge = mergeSource.GetNextMerge()) != null)
            {
                if (LuceneTestCaseParent.Verbose)
                {
                    JavaSystem.Out.Println("executing merge " + merge.SegString());
                }

                mergeSource.Merge(merge);
            }
        }

        public override void Dispose()
        {
        }
    }

    public virtual void TestCustomMergeScheduler()
    {
        // we don't really need to execute anything, just to make sure the custom MS
        // compiles. But ensure that it can be used as well, e.g., no other hidden
        // dependencies or something. Therefore, don't use any random API !
        Directory dir = new ByteBuffersDirectory();
        IndexWriterConfig conf = new IndexWriterConfig(null);
        conf.MergeScheduler = new ReportingMergeScheduler();
        IndexWriter writer = new IndexWriter(dir, conf);
        writer.AddDocument(new Document());
        // trigger flush
        writer.Commit();
        writer.AddDocument(new Document());
        // trigger flush
        writer.Commit();
        writer.ForceMerge(1);
        writer.Dispose();
        dir.Dispose();
    }
}
