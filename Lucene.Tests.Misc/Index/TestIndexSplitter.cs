using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.IndexWriterConfig;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Misc.Index;
public class TestIndexSplitter : LuceneTestCase
{
    public virtual void Test()
    {
        System.IO.FileSystemInfo dir = CreateTempDir(LuceneTestCase.GetTestClass().GetSimpleName());
        System.IO.FileSystemInfo destDir = CreateTempDir(LuceneTestCase.GetTestClass().GetSimpleName());
        Lucene.Store.Directory fsDir = NewFSDirectory(dir);
        // IndexSplitter.split makes its own commit directly with SIPC/SegmentInfos,
        // so the unreferenced files are expected.
        if (fsDir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(fsDir)).SetAssertNoUnrefencedFilesOnClose(false);
        }

        MergePolicy mergePolicy = new LogByteSizeMergePolicy();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(fsDir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMergePolicy(mergePolicy));
        iw.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        iw.GetConfig().GetCodec().CompoundFormat().SetMaxCFSSegmentSizeMB(double.PositiveInfinity);
        for (int x = 0; x < 100; x++)
        {
            Lucene.Document.Document doc = DocHelper.CreateDocument(x, "index", 5);
            iw.AddDocument(doc);
        }

        iw.Commit();
        for (int x = 100; x < 150; x++)
        {
            Lucene.Document.Document doc = DocHelper.CreateDocument(x, "index2", 5);
            iw.AddDocument(doc);
        }

        iw.Commit();
        for (int x = 150; x < 200; x++)
        {
            Lucene.Document.Document doc = DocHelper.CreateDocument(x, "index3", 5);
            iw.AddDocument(doc);
        }

        iw.Commit();
        Lucene.Index.DirectoryReader iwReader = DirectoryReader.Open(iw);
        AssertEquals(3, iwReader.Leaves().Count);
        iwReader.Dispose();
        iw.Dispose();
        // we should have 2 segments now
        IndexSplitter @is = new IndexSplitter(dir);
        string splitSegName = @is.infos.Info(1).info.name;
        @is.Split(destDir, new string[] { splitSegName });
        Lucene.Store.Directory fsDirDest = NewFSDirectory(destDir);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(fsDirDest);
        AssertEquals(50, r.MaxDoc());
        r.Dispose();
        fsDirDest.Dispose();
        // now test cmdline
        System.IO.FileSystemInfo destDir2 = CreateTempDir(LuceneTestCase.GetTestClass().GetSimpleName());
        IndexSplitter.Main(new string[] { dir.ToAbsolutePath().ToString(), destDir2.ToAbsolutePath().ToString(), splitSegName });
        Lucene.Store.Directory fsDirDest2 = NewFSDirectory(destDir2);
        SegmentInfos sis = SegmentInfos.ReadLatestCommit(fsDirDest2);
        AssertEquals(1, sis.Size());
        r = DirectoryReader.Open(fsDirDest2);
        AssertEquals(50, r.MaxDoc());
        r.Dispose();
        fsDirDest2.Dispose();
        // now remove the copied segment from src
        IndexSplitter.Main(new string[] { dir.ToAbsolutePath().ToString(), "-d", splitSegName });
        r = DirectoryReader.Open(fsDir);
        AssertEquals(2, r.Leaves().Count);
        r.Dispose();
        fsDir.Dispose();
    }
}