using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Misc.Index;

public class TestIndexSplitter : LuceneTestCase
{
    public virtual void Test()
    {
        FileSystemInfo dir = CreateTempDir(LuceneTestCase.GetTestClass().GetSimpleName());
        FileSystemInfo destDir = CreateTempDir(LuceneTestCase.GetTestClass().GetSimpleName());
        Directory fsDir = NewFSDirectory(dir);
        // IndexSplitter.split makes its own commit directly with SIPC/SegmentInfos,
        // so the unreferenced files are expected.
        if (fsDir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(fsDir)).SetAssertNoUnrefencedFilesOnClose(false);
        }

        MergePolicy mergePolicy = new LogByteSizeMergePolicy();
        IndexWriter iw = new IndexWriter(fsDir, new IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE).SetMergePolicy(mergePolicy));
        iw.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(true);
        iw.GetConfig().GetCodec().CompoundFormat().SetMaxCFSSegmentSizeMB(double.PositiveInfinity);
        for (int x = 0; x < 100; x++)
        {
            Document doc = DocHelper.CreateDocument(x, "index", 5);
            iw.AddDocument(doc);
        }

        iw.Commit();
        for (int x = 100; x < 150; x++)
        {
            Document doc = DocHelper.CreateDocument(x, "index2", 5);
            iw.AddDocument(doc);
        }

        iw.Commit();
        for (int x = 150; x < 200; x++)
        {
            Document doc = DocHelper.CreateDocument(x, "index3", 5);
            iw.AddDocument(doc);
        }

        iw.Commit();
        DirectoryReader iwReader = DirectoryReader.Open(iw);
        AssertEquals(3, iwReader.Leaves().Count);
        iwReader.Dispose();
        iw.Dispose();
        // we should have 2 segments now
        IndexSplitter @is = new IndexSplitter(dir);
        string splitSegName = @is.infos.Info(1).info.name;
        @is.Split(destDir, new string[] { splitSegName });
        Directory fsDirDest = NewFSDirectory(destDir);
        DirectoryReader r = DirectoryReader.Open(fsDirDest);
        AssertEquals(50, r.MaxDoc());
        r.Dispose();
        fsDirDest.Dispose();
        // now test cmdline
        FileSystemInfo destDir2 = CreateTempDir(LuceneTestCase.GetTestClass().GetSimpleName());
        IndexSplitter.Main(new string[] { dir.ToAbsolutePath().ToString(), destDir2.ToAbsolutePath().ToString(), splitSegName });
        Directory fsDirDest2 = NewFSDirectory(destDir2);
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
