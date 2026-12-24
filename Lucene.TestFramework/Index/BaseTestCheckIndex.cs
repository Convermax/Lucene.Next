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
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        for (int i = 0; i < 19; i++)
        {
            Document doc = new Document();
            FieldType customType = new FieldType(TextField.TYPE_STORED);
            customType.SetStoreTermVectors(true);
            customType.SetStoreTermVectorPositions(true);
            customType.SetStoreTermVectorOffsets(true);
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
        checker.SetLevel(CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS);
        if (VERBOSE)
            checker.SetInfoStream(JavaSystem.@out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        if (indexStatus.clean == false)
        {
            JavaSystem.@out.Println("CheckIndex failed");
            JavaSystem.@out.Println(bos.ToString(Encoding.UTF8));
            Fail();
        }

        CheckIndex.Status.SegmentInfoStatus seg = indexStatus.segmentInfos[0];
        AssertTrue(seg.openReaderPassed);
        AssertNotNull(seg.diagnostics);
        AssertNotNull(seg.fieldNormStatus);
        AssertNull(seg.fieldNormStatus.error);
        AssertEquals(1, seg.fieldNormStatus.totFields);
        AssertNotNull(seg.termIndexStatus);
        AssertNull(seg.termIndexStatus.error);
        AssertEquals(18, seg.termIndexStatus.termCount);
        AssertEquals(18, seg.termIndexStatus.totFreq);
        AssertEquals(18, seg.termIndexStatus.totPos);
        AssertNotNull(seg.storedFieldStatus);
        AssertNull(seg.storedFieldStatus.error);
        AssertEquals(18, seg.storedFieldStatus.docCount);
        AssertEquals(18, seg.storedFieldStatus.totFields);
        AssertNotNull(seg.termVectorStatus);
        AssertNull(seg.termVectorStatus.error);
        AssertEquals(18, seg.termVectorStatus.docCount);
        AssertEquals(18, seg.termVectorStatus.totVectors);
        AssertNotNull(seg.diagnostics["java.runtime.version"]);
        AssertTrue(seg.diagnostics.Count > 0);
        IList<string> onlySegments = new List<string>();
        onlySegments.Add("_0");
        AssertTrue(checker.DoCheckIndex(onlySegments).clean);
        checker.Dispose();
    }

    protected virtual void TestChecksumsOnly(Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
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
        if (VERBOSE)
            checker.SetInfoStream(JavaSystem.@out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    protected virtual void TestChecksumsOnlyVerbose(Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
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
        if (VERBOSE)
            checker.SetInfoStream(JavaSystem.@out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    protected virtual void TestObtainsLock(Directory dir)
    {
        IndexWriter iw = new IndexWriter(dir, NewIndexWriterConfig());
        iw.AddDocument(new Document());
        iw.Commit();
        // keep IW open... should not be able to obtain write lock
        ExpectThrows<LockObtainFailedException>(typeof(LockObtainFailedException), (() => new CheckIndex(dir)));
        iw.Dispose();
    }
}
