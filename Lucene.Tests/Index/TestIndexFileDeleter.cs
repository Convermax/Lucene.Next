using Lucene.Codecs.Simpletext;
using Lucene.Document;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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

namespace Lucene.Index;
public class TestIndexFileDeleter : LuceneTestCase
{
    public virtual void TestDeleteLeftoverFiles()
    {
        Lucene.Store.Directory dir = NewDirectory();
        MergePolicy mergePolicy = NewLogMergePolicy(10);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(10).SetMergePolicy(mergePolicy).SetUseCompoundFile(true));
        // This test expects all of its segments to be in CFS
        writer.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        writer.GetConfig().GetCodec().CompoundFormat().SetMaxCFSSegmentSizeMB(double.PositiveInfinity);
        int i;
        for (i = 0; i < 35; i++)
        {
            AddDoc(writer, i);
        }

        writer.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        writer.GetConfig().SetUseCompoundFile(false);
        for (; i < 45; i++)
        {
            AddDoc(writer, i);
        }

        writer.Dispose();
        // Delete one doc so we get a .del file:
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NoMergePolicy.INSTANCE).SetUseCompoundFile(true));
        Term searchTerm = new Term("id", "7");
        writer.DeleteDocuments(searchTerm);
        writer.Dispose();
        // read in index to try to not depend on codec-specific filenames so much
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        Lucene.Index.SegmentInfo si0 = sis.Info(0).info;
        Lucene.Index.SegmentInfo si1 = sis.Info(1).info;
        Lucene.Index.SegmentInfo si3 = sis.Info(3).info;
        // Now, artificially create an extra .del file & extra
        // .s0 file:
        string[] files = dir.ListAll();
        /*
         for(int j=0;j<files.length;j++) {
         System.out.println(j + ": " + files[j]);
         }
         */
        // TODO: fix this test better
        string ext = ".liv";
        // Create a bogus separate del file for a
        // segment that already has a separate del file:
        CopyFile(dir, "_0_1" + ext, "_0_2" + ext);
        // Create a bogus separate del file for a
        // segment that does not yet have a separate del file:
        CopyFile(dir, "_0_1" + ext, "_1_1" + ext);
        // Create a bogus separate del file for a
        // non-existent segment:
        CopyFile(dir, "_0_1" + ext, "_188_1" + ext);
        string[] cfsFiles0 = si0.GetCodec() is SimpleTextCodec ? new string[]
        {
            "_0.scf"
        }

        : new string[]
        {
            "_0.cfs",
            "_0.cfe"
        };
        // Create a bogus segment file:
        CopyFile(dir, cfsFiles0[0], "_188.cfs");
        // Create a bogus fnm file when the CFS already exists:
        CopyFile(dir, cfsFiles0[0], "_0.fnm");
        // Create a bogus cfs file shadowing a non-cfs segment:
        // TODO: assert is bogus (relies upon codec-specific filenames)
        AssertTrue(SlowFileExists(dir, "_3.fdt") || SlowFileExists(dir, "_3.fld"));
        string[] cfsFiles3 = si3.GetCodec() is SimpleTextCodec ? new string[]
        {
            "_3.scf"
        }

        : new string[]
        {
            "_3.cfs",
            "_3.cfe"
        };
        foreach (string f in cfsFiles3)
        {
            AssertFalse(SlowFileExists(dir, f));
        }

        string[] cfsFiles1 = si1.GetCodec() is SimpleTextCodec ? new string[]
        {
            "_1.scf"
        }

        : new string[]
        {
            "_1.cfs",
            "_1.cfe"
        };
        CopyFile(dir, cfsFiles1[0], "_3.cfs");
        string[] filesPre = dir.ListAll();
        // Open & close a writer: it should delete the above files and nothing more:
        writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.Dispose();
        string[] files2 = dir.ListAll();
        dir.Dispose();
        DummyArrays.Sort(files);
        DummyArrays.Sort(files2);
        HashSet<string> dif = DifFiles(files, files2);
        if (!DummyArrays.Equals(files, files2))
        {
            Fail("IndexFileDeleter failed to delete unreferenced extra files: should have deleted " + (filesPre.Length - files.Length) + " files but only deleted " + (filesPre.Length - files2.Length) + "; expected files:\n    " + AsString(files) + "\n  actual files:\n    " + AsString(files2) + "\ndiff: " + dif);
        }
    }

    private static HashSet<string> DifFiles(string[] files1, string[] files2)
    {
        HashSet<string> set1 = new HashSet<string>();
        HashSet<string> set2 = new HashSet<string>();
        HashSet<string> extra = new HashSet<string>();
        Collections.AddAll(set1, files1);
        Collections.AddAll(set2, files2);
        foreach (string o in set1)
        {
            if (!set2.Contains(o))
            {
                extra.Add(o);
            }
        }

        foreach (string o in set2)
        {
            if (!set1.Contains(o))
            {
                extra.Add(o);
            }
        }

        return extra;
    }

    private string AsString(string[] l)
    {
        string s = "";
        for (int i = 0; i < l.Length; i++)
        {
            if (i > 0)
            {
                s += "\n    ";
            }

            s += l[i];
        }

        return s;
    }

    public virtual void CopyFile(Lucene.Store.Directory dir, string src, string dest)
    {
        IndexInput @in = dir.OpenInput(src, NewIOContext(Random()));
        Lucene.Store.IndexOutput @out = dir.CreateOutput(dest, NewIOContext(Random()));
        byte[] b = new byte[1024];
        long remainder = @in.Length();
        while (remainder > 0)
        {
            int len = (int)(Math.Min(b.Length, remainder));
            @in.ReadBytes(b, 0, len);
            @out.WriteBytes(b, len);
            remainder -= len;
        }

        @in.Dispose();
        @out.Dispose();
    }

    private void AddDoc(Lucene.Index.IndexWriter writer, int id)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("content", "aaa", Field.Store.NO));
        doc.Add(NewStringField("id", Convert.ToString(id), Field.Store.NO));
        writer.AddDocument(doc);
    }

    public virtual void TestVirusScannerDoesntCorruptIndex()
    {
        System.IO.FileSystemInfo path = CreateTempDir();
        Lucene.Store.Directory dir = NewFSDirectory(AddVirusChecker(path));
        TestUtil.DisableVirusChecker(dir);
        // add empty commit
        new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null)).Dispose();
        // add a trash unreferenced file
        dir.CreateOutput("_0.si", IOContext.DEFAULT).Dispose();
        // start virus scanner
        TestUtil.EnableVirusChecker(dir);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null));
        iw.AddDocument(new Lucene.Document.Document());
        // stop virus scanner
        TestUtil.DisableVirusChecker(dir);
        iw.Commit();
        iw.Dispose();
        dir.Dispose();
    }

    public virtual void TestNoSegmentsDotGenInflation()
    {
        Lucene.Store.Directory dir = NewMockDirectory();
        // empty commit
        new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null)).Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.GetGeneration());
        // no inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(1, sis.GetGeneration());
        dir.Dispose();
    }

    public virtual void TestSegmentsInflation()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // TODO: allow falling back more than one commit
        dir.SetCheckIndexOnClose(false);
        // empty commit
        new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null)).Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.GetGeneration());
        // add trash commit
        dir.CreateOutput(IndexFileNames.SEGMENTS + "_2", IOContext.DEFAULT).Dispose();
        // ensure inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(2, sis.GetGeneration());
        // add another trash commit
        dir.CreateOutput(IndexFileNames.SEGMENTS + "_4", IOContext.DEFAULT).Dispose();
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(4, sis.GetGeneration());
        dir.Dispose();
    }

    public virtual void TestSegmentNameInflation()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // empty commit
        new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null)).Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(0, sis.counter);
        // no inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(0, sis.counter);
        // add trash per-segment file
        dir.CreateOutput(IndexFileNames.SegmentFileName("_0", "", "foo"), IOContext.DEFAULT).Dispose();
        // ensure inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(1, sis.counter);
        // add trash per-segment file
        dir.CreateOutput(IndexFileNames.SegmentFileName("_3", "", "foo"), IOContext.DEFAULT).Dispose();
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(4, sis.counter);
        // ensure we write _4 segment next
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null));
        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        iw.Dispose();
        sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals("_4", sis.Info(0).info.name);
        AssertEquals(5, sis.counter);
        dir.Dispose();
    }

    public virtual void TestGenerationInflation()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // initial commit
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null));
        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        iw.Dispose();
        // no deletes: start at 1
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.Info(0).GetNextDelGen());
        // no inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(1, sis.Info(0).GetNextDelGen());
        // add trash per-segment deletes file
        dir.CreateOutput(IndexFileNames.FileNameFromGeneration("_0", "del", 2), IOContext.DEFAULT).Dispose();
        // ensure inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(3, sis.Info(0).GetNextDelGen());
        dir.Dispose();
    }

    public virtual void TestTrashyFile()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // TODO: maybe handle such trash better elsewhere...
        dir.SetCheckIndexOnClose(false);
        // empty commit
        new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null)).Dispose();
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.GetGeneration());
        // add trash file
        dir.CreateOutput(IndexFileNames.SEGMENTS + "_", IOContext.DEFAULT).Dispose();
        // no inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(1, sis.GetGeneration());
        dir.Dispose();
    }

    public virtual void TestTrashyGenFile()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // initial commit
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(null));
        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        iw.Dispose();
        // no deletes: start at 1
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
        AssertEquals(1, sis.Info(0).GetNextDelGen());
        // add trash file
        dir.CreateOutput("_1_A", IOContext.DEFAULT).Dispose();
        // no inflation
        InflateGens(sis, DummyArrays.AsList(dir.ListAll()), InfoStream.GetDefault());
        AssertEquals(1, sis.Info(0).GetNextDelGen());
        dir.Dispose();
    }

    // IFD's inflater is "raw" and expects to only see codec files,
    // and rightfully so, it filters them out.
    internal static void InflateGens(SegmentInfos sis, ICollection<string> files, InfoStream stream)
    {
        IList<string> filtered = new List<string>();
        foreach (string file in files)
        {
            if (IndexFileNames.CODEC_FILE_PATTERN.Matcher(file).Matches() || file.StartsWith(IndexFileNames.SEGMENTS) || file.StartsWith(IndexFileNames.PENDING_SEGMENTS))
            {
                filtered.Add(file);
            }
        }

        IndexFileDeleter.InflateGens(sis, filtered, stream);
    }

    // LUCENE-5919
    public virtual void TestExcInDecRef()
    {
        MockDirectoryWrapper dir = NewMockDirectory();
        // disable slow things: we don't rely upon sleeps here.
        dir.SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        dir.SetUseSlowOpenClosers(false);
        AtomicBoolean doFailExc = new AtomicBoolean();
        dir.FailOn(new AnonymousFailure(doFailExc));
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        MergeScheduler ms = iwc.GetMergeScheduler();
        if (ms is ConcurrentMergeScheduler)
        {
            ConcurrentMergeScheduler suppressFakeFail = new AnonymousConcurrentMergeScheduler();
            ConcurrentMergeScheduler cms = (ConcurrentMergeScheduler)(ms);
            suppressFakeFail.SetMaxMergesAndThreads(cms.GetMaxMergeCount(), cms.GetMaxThreadCount());
            iwc.SetMergeScheduler(suppressFakeFail);
        }

        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        // Since we hit exc during merging, a partial
        // forceMerge can easily return when there are still
        // too many segments in the index:
        w.SetDoRandomForceMergeAssert(false);
        doFailExc.Set(true);
        int ITERS = AtLeast(1000);
        for (int iter = 0; iter < ITERS; iter++)
        {
            try
            {
                if (Random().NextInt(10) == 5)
                {
                    w.Commit();
                }
                else if (Random().NextInt(10) == 7)
                {
                    w.GetReader().Dispose();
                }
                else
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(NewTextField("field", "some text", Field.Store.NO));
                    w.AddDocument(doc);
                }
            }
            catch (Exception t)
            {
                if (t.ToString().Contains("fake fail") || (t.GetCause() != null && t.GetCause().ToString().Contains("fake fail")) || t is ObjectDisposedException)
                {
                }
                else
                {
                    throw t;
                }
            }
        }

        doFailExc.Set(false);
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousFailure : MockDirectoryWrapper.Failure
    {
        private AtomicBoolean doFailExc;

        public AnonymousFailure(AtomicBoolean doFailExc)
        {
            this.doFailExc = doFailExc;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFailExc.Get() && Random().NextInt(4) == 1)
            {
                if (CallStackContains(typeof(IndexFileDeleter), "decRef"))
                {
                    throw new Exception("fake fail");
                }
            }
        }
    }

    private sealed class AnonymousConcurrentMergeScheduler : ConcurrentMergeScheduler
    {
        protected override void HandleMergeException(Exception exc)
        {
            // suppress only FakeIOException:
            if (exc is Exception && exc.GetMessage().Equals("fake fail"))
            {
            }
            else if (exc is InvalidOperationException && exc.GetCause() != null && "fake fail".Equals(exc.GetCause().GetMessage()))
            {
            }
            else
            {
                base.HandleMergeException(exc);
            }
        }
    }

    // LUCENE-6835: make sure best-effort to not create an "apparently but not really" corrupt index
    // is working:
    public virtual void TestExcInDeleteFile()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: iter=" + iter);
            }

            MockDirectoryWrapper dir = NewMockDirectory();
            AtomicBoolean doFailExc = new AtomicBoolean();
            dir.FailOn(new AnonymousFailure1(doFailExc));
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.SetMergeScheduler(new SerialMergeScheduler());
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
            w.AddDocument(new Lucene.Document.Document());
            // makes segments_1
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: now commit");
            }

            w.Commit();
            w.AddDocument(new Lucene.Document.Document());
            doFailExc.Set(true);
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: now close");
            }

            try
            {
                w.Dispose();
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: no exception (ok)");
                }
            }
            catch (MockDirectoryWrapper.FakeIOException fioe)
            {
                // good
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: got expected exception:");
                    fioe.PrintStackTrace(DummySystem.@out);
                }
            }
            catch (Exception re)
            {
                AssertTrue(re.GetCause() is MockDirectoryWrapper.FakeIOException);
                // good
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: got expected exception:");
                    re.PrintStackTrace(DummySystem.@out);
                }
            }

            doFailExc.Set(false);
            AssertFalse(w.w.IsOpen());
            foreach (string name in dir.ListAll())
            {
                if (name.StartsWith(IndexFileNames.SEGMENTS))
                {
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("TEST: now read " + name);
                    }

                    SegmentInfos.ReadCommit(dir, name);
                }
            }

            dir.Dispose();
        }
    }

    private sealed class AnonymousFailure1 : MockDirectoryWrapper.Failure
    {
        private AtomicBoolean doFailExc;

        public AnonymousFailure1(AtomicBoolean doFailExc)
        {
            this.doFailExc = doFailExc;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (doFailExc.Get() && Random().NextInt(4) == 1)
            {
                if (CallStackContains(typeof(MockDirectoryWrapper), "deleteFile"))
                {
                    throw new MockDirectoryWrapper.FakeIOException();
                }
            }
        }
    }

    public virtual void TestThrowExceptionWhileDeleteCommits()
    {
        using (MockDirectoryWrapper dir = NewMockDirectory())
        {
            AtomicBoolean failOnDeleteCommits = new AtomicBoolean();
            dir.FailOn(new AnonymousFailure2(failOnDeleteCommits));
            SnapshotDeletionPolicy snapshotDeletionPolicy = new SnapshotDeletionPolicy(new KeepOnlyLastCommitDeletionPolicy());
            Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetIndexDeletionPolicy(snapshotDeletionPolicy);
            using (RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config))
            {
                writer.AddDocument(new Lucene.Document.Document());
                writer.Commit();
                IndexCommit snapshotCommit = snapshotDeletionPolicy.Snapshot();
                int commits = TestUtil.NextInt(Random(), 1, 3);
                for (int i = 0; i < commits; i++)
                {
                    writer.AddDocument(new Lucene.Document.Document());
                    writer.Commit();
                }

                snapshotDeletionPolicy.Release(snapshotCommit);
                failOnDeleteCommits.Set(true);
                try
                {
                    writer.w.DeleteUnusedFiles();
                }
                catch (System.IO.IOException e)
                {
                    AssertTrue(e is MockDirectoryWrapper.FakeIOException);
                }

                failOnDeleteCommits.Set(false);
                for (int c = 0; c < commits; c++)
                {
                    writer.AddDocument(new Lucene.Document.Document());
                    writer.Commit();
                }
            }
        }
    }

    private sealed class AnonymousFailure2 : MockDirectoryWrapper.Failure
    {
        private AtomicBoolean failOnDeleteCommits;

        public AnonymousFailure2(AtomicBoolean failOnDeleteCommits)
        {
            this.failOnDeleteCommits = failOnDeleteCommits;
        }

        public override void Eval(MockDirectoryWrapper dir)
        {
            if (failOnDeleteCommits.Get())
            {
                if (CallStackContains(typeof(IndexFileDeleter), "deleteCommits") && CallStackContains(typeof(MockDirectoryWrapper), "deleteFile") && Random().NextInt(4) == 1)
                {
                    throw new MockDirectoryWrapper.FakeIOException();
                }
            }
        }
    }
}