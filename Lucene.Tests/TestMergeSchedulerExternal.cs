using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.MergePolicy;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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
using System.Text.Unicode;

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
            public MyMergeThread(MyMergeScheduler pclass, MergeSource mergeSource, MergePolicy.OneMerge merge) : base(pclass, mergeSource, merge)
            {
                this.pclass = pclass;
                this.pclass.pclass.mergeThreadCreated = true;
            }

            private readonly MyMergeScheduler pclass;
        }

        protected override MergeThread GetMergeThread(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            MergeThread thread = new MyMergeThread(this, mergeSource, merge);
            thread.SetDaemon(true);
            thread.SetName("MyMergeThread");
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

        protected override void DoMerge(MergeSource mergeSource, MergePolicy.OneMerge merge)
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
            if (CallStackContainsAnyOf("doMerge"))
            {
                System.IO.IOException ioe = new System.IO.IOException("now failing during merge");
                System.IO.StringWriter sw = new System.IO.StringWriter();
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
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = NewStringField("id", "", Field.Store.YES);
        doc.Add(idField);
        MyMergeScheduler mergeScheduler = new MyMergeScheduler(this);
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(mergeScheduler).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy());
        System.IO.MemoryStream baos = new System.IO.MemoryStream();
        System.IO.StreamWriter baoswriter = new System.IO.StreamWriter(baos, Encoding.UTF8);
        baoswriter.AutoFlush = true;
        infoStream = new PrintStreamInfoStream(baoswriter);
        iwc.SetInfoStream(infoStream);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        LogMergePolicy logMP = (LogMergePolicy)(writer.GetConfig().GetMergePolicy());
        logMP.SetMergeFactor(10);
        try
        {
            for (int i = 0; i < 60; i++)
            {
                writer.AddDocument(doc);
            }
        }
        catch (InvalidOperationException _)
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
        catch (InvalidOperationException ae)
        {
            DummySystem.@out.Println("TEST FAILED; IW infoStream output:");
            DummySystem.@out.Println(baos.ToString(Encoding.UTF8));
            throw;
        }

        dir.Dispose();
    }

    private class ReportingMergeScheduler : MergeScheduler
    {
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            Lucene.Index.MergePolicy.OneMerge merge;
            while ((merge = mergeSource.GetNextMerge()) != null)
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("executing merge " + merge.SegString());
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
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig(null);
        conf.SetMergeScheduler(new ReportingMergeScheduler());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        writer.AddDocument(new Lucene.Document.Document());
        // trigger flush
        writer.Commit();
        writer.AddDocument(new Lucene.Document.Document());
        // trigger flush
        writer.Commit();
        writer.ForceMerge(1);
        writer.Dispose();
        dir.Dispose();
    }
}