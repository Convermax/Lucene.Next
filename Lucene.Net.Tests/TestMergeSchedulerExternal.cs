using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.MergePolicy;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene;
public class TestMergeSchedulerExternal : LuceneTestCase
{
    internal volatile bool mergeCalled;
    internal volatile bool mergeThreadCreated;
    internal volatile bool excCalled;
    internal static volatile InfoStream infoStream;
    private class MyMergeScheduler : ConcurrentMergeScheduler
    {
        private class MyMergeThread : ConcurrentMergeScheduler.MergeThread
        {
            public MyMergeThread(MergeSource mergeSource, MergePolicy.OneMerge merge) : base(mergeSource, merge)
            {
                this.pclass.pclass.mergeThreadCreated = true;
            }

            private readonly MyMergeScheduler pclass;
        }

        protected override MergeThread GetMergeThread(MergeSource mergeSource, MergePolicy.OneMerge merge)
        {
            MergeThread thread = new MyMergeThread(mergeSource, merge);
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
        private readonly TestMergeSchedulerExternal pclass;
    }

    private class FailOnlyOnMerge : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper dir)
        {
            if (CallStackContainsAnyOf("doMerge"))
            {
                System.IO.IOException ioe = new System.IO.IOException("now failing during merge");
                System.IO.StringWriter sw = new System.IO.StringWriter();
                PrintWriter pw = new PrintWriter(sw);
                ioe.PrintStackTrace(pw);
                if (infoStream.IsEnabled("IW"))
                {
                    infoStream.Message("IW", "TEST: now throw exc:\n" + sw);
                }

                throw ioe;
            }
        }
    }

    public static void AfterClass()
    {
        infoStream = null;
    }

    public virtual void TestSubclassConcurrentMergeScheduler()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        dir.FailOn(new FailOnlyOnMerge());
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field idField = NewStringField("id", "", Field.Store.YES);
        doc.Add(idField);
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new MyMergeScheduler()).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergePolicy(NewLogMergePolicy());
        System.IO.MemoryStream baos = new System.IO.MemoryStream();
        infoStream = new PrintStreamInfoStream(new System.IO.Stream(baos, true, UTF_8));
        iwc.SetInfoStream(infoStream);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        LogMergePolicy logMP = (LogMergePolicy)(writer.GetConfig().GetMergePolicy());
        logMP.SetMergeFactor(10);
        try
        {
            for (int i = 0; i < 60; i++)
            {
                writer.AddDocument(doc);
            }
        }
        catch (InvalidOperationException ise)
        {
        }

        try
        {
            ((MyMergeScheduler)(writer.GetConfig().GetMergeScheduler())).Sync();
        }
        catch (InvalidOperationException ise)
        {
        }

        writer.Rollback();
        try
        {
            AssertTrue(mergeThreadCreated);
            AssertTrue(mergeCalled);
            AssertTrue(excCalled);
        }
        catch (InvalidOperationException ae)
        {
            System.@out.Println("TEST FAILED; IW infoStream output:");
            System.@out.Println(baos.ToString(UTF_8));
            throw ae;
        }

        dir.Dispose();
    }

    private class ReportingMergeScheduler : MergeScheduler
    {
        public override void Merge(MergeSource mergeSource, MergeTrigger trigger)
        {
            Org.Apache.Lucene.Index.MergePolicy.OneMerge merge;
            while ((merge = mergeSource.GetNextMerge()) != null)
            {
                if (VERBOSE)
                {
                    System.@out.Println("executing merge " + merge.SegString());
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
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig conf = new Org.Apache.Lucene.Index.IndexWriterConfig(null);
        conf.SetMergeScheduler(new ReportingMergeScheduler());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, conf);
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        // trigger flush
        writer.Commit();
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        // trigger flush
        writer.Commit();
        writer.ForceMerge(1);
        writer.Dispose();
        dir.Dispose();
    }
}