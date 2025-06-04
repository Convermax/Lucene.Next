using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Tests.Index;
public class BaseTestCheckIndex : LuceneTestCase
{
    protected virtual void TestDeletedDocs(Lucene.Store.Directory dir)
    {
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        for (int i = 0; i < 19; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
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
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        var stream = new System.IO.StreamWriter(bos, Encoding.UTF8);
        stream.AutoFlush = false;
        checker.SetInfoStream(stream);
        checker.SetLevel(CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS);
        if (VERBOSE)
            checker.SetInfoStream(DummySystem.@out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        if (indexStatus.clean == false)
        {
            DummySystem.@out.Println("CheckIndex failed");
            DummySystem.@out.Println(bos.ToString(Encoding.UTF8));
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

    protected virtual void TestChecksumsOnly(Lucene.Store.Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        for (int i = 0; i < 100; i++)
        {
            iw.AddDocument(lf.NextDoc());
        }

        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        iw.Dispose();
        lf.Dispose();
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        var stream = new System.IO.StreamWriter(bos, Encoding.UTF8);
        stream.AutoFlush = false;
        checker.SetInfoStream(stream);
        if (VERBOSE)
            checker.SetInfoStream(DummySystem.@out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    protected virtual void TestChecksumsOnlyVerbose(Lucene.Store.Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        for (int i = 0; i < 100; i++)
        {
            iw.AddDocument(lf.NextDoc());
        }

        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        iw.Dispose();
        lf.Dispose();
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        var stream = new System.IO.StreamWriter(bos, Encoding.UTF8);
        stream.AutoFlush = true;
        checker.SetInfoStream(stream);
        if (VERBOSE)
            checker.SetInfoStream(DummySystem.@out);
        CheckIndex.Status indexStatus = checker.DoCheckIndex();
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    protected virtual void TestObtainsLock(Lucene.Store.Directory dir)
    {
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        iw.AddDocument(new Lucene.Document.Document());
        iw.Commit();
        // keep IW open... should not be able to obtain write lock
        ExpectThrows<LockObtainFailedException>(typeof(LockObtainFailedException), (() => new CheckIndex(dir)));
        iw.Dispose();
    }
}