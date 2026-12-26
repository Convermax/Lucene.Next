using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Tests.Index;

public class BaseTestCheckIndex : LuceneTestCase
{
    protected virtual void TestDeletedDocs(Directory dir)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 2;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 19; i++)
        {
            Document doc = new Document();
            FieldType customType = new FieldType(TextField.TypeStored);
            customType.StoreTermVectors = true;
            customType.StoreTermVectorPositions = true;
            customType.StoreTermVectorOffsets = true;
            doc.Add(NewField("field", "aaa" + i, customType));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        writer.Commit();
        writer.DeleteDocuments(new Term("field", "aaa5"));
        writer.Dispose();
        MemoryStream bos = new MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        var stream = new StreamWriter(bos, Encoding.UTF8);
        stream.AutoFlush = false;
        checker.SetInfoStream(stream);
        checker.Level = CheckIndexLevel.MinLevelForIntegrityChecks;
        if (Verbose)
            checker.SetInfoStream(JavaSystem.Out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        if (indexStatus.Clean == false)
        {
            JavaSystem.Out.Println("CheckIndex failed");
            JavaSystem.Out.Println(bos.ToString(Encoding.UTF8));
            Fail();
        }

        CheckIndex.Status.SegmentInfoStatus seg = indexStatus.SegmentInfos[0];
        AssertTrue(seg.OpenReaderPassed);
        AssertNotNull(seg.Diagnostics);
        AssertNotNull(seg.FieldNormStatus);
        AssertNull(seg.FieldNormStatus.Error);
        AssertEquals(1, seg.FieldNormStatus.TotFields);
        AssertNotNull(seg.TermIndexStatus);
        AssertNull(seg.TermIndexStatus.Error);
        AssertEquals(18, seg.TermIndexStatus.TermCount);
        AssertEquals(18, seg.TermIndexStatus.TotFreq);
        AssertEquals(18, seg.TermIndexStatus.TotPos);
        AssertNotNull(seg.StoredFieldStatus);
        AssertNull(seg.StoredFieldStatus.Error);
        AssertEquals(18, seg.StoredFieldStatus.DocCount);
        AssertEquals(18, seg.StoredFieldStatus.TotFields);
        AssertNotNull(seg.TermVectorStatus);
        AssertNull(seg.TermVectorStatus.Error);
        AssertEquals(18, seg.TermVectorStatus.DocCount);
        AssertEquals(18, seg.TermVectorStatus.TotVectors);
        AssertNotNull(seg.Diagnostics["java.runtime.version"]);
        AssertTrue(seg.Diagnostics.Count > 0);
        IList<string> onlySegments = new List<string>();
        onlySegments.Add("_0");
        AssertTrue(checker.DoCheckIndex(onlySegments).Clean);
        checker.Dispose();
    }

    protected virtual void TestChecksumsOnly(Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MaxTermLength));
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        for (int i = 0; i < 100; i++)
        {
            iw.AddDocument(lf.NextDoc());
        }

        iw.AddDocument(new Document());
        iw.Commit();
        iw.Dispose();
        lf.Dispose();
        MemoryStream bos = new MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        var stream = new StreamWriter(bos, Encoding.UTF8);
        stream.AutoFlush = false;
        checker.SetInfoStream(stream);
        if (Verbose)
            checker.SetInfoStream(JavaSystem.Out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        AssertTrue(indexStatus.Clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    protected virtual void TestChecksumsOnlyVerbose(Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MaxTermLength));
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        for (int i = 0; i < 100; i++)
        {
            iw.AddDocument(lf.NextDoc());
        }

        iw.AddDocument(new Document());
        iw.Commit();
        iw.Dispose();
        lf.Dispose();
        MemoryStream bos = new MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        var stream = new StreamWriter(bos, Encoding.UTF8);
        stream.AutoFlush = true;
        checker.SetInfoStream(stream);
        if (Verbose)
            checker.SetInfoStream(JavaSystem.Out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        AssertTrue(indexStatus.Clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    protected virtual void TestObtainsLock(Directory dir)
    {
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig());
        iw.AddDocument(new Document());
        iw.Commit();
        // keep IW open... should not be able to obtain write lock
        ExpectThrows<LockObtainFailedException>(typeof(LockObtainFailedException), () => new CheckIndex(dir));
        iw.Dispose();
    }
}
