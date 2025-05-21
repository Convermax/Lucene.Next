using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Tests.Index;
public class BaseTestCheckIndex : LuceneTestCase
{
    public virtual void TestDeletedDocs(Org.Apache.Lucene.Store.Directory dir)
    {
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
        for (int i = 0; i < 19; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
        checker.SetInfoStream(new System.IO.Stream(bos, false, UTF_8));
        checker.SetLevel(CheckIndex.Level.MIN_LEVEL_FOR_INTEGRITY_CHECKS);
        if (VERBOSE)
            checker.SetInfoStream(System.@out);
        CheckIndex.Status indexStatus = checker.CheckIndex();
        if (indexStatus.clean == false)
        {
            System.@out.Println("CheckIndex failed");
            System.@out.Println(bos.ToString(UTF_8));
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
        IList<string> onlySegments = new List();
        onlySegments.Add("_0");
        AssertTrue(checker.CheckIndex(onlySegments).clean);
        checker.Dispose();
    }

    public virtual void TestChecksumsOnly(Org.Apache.Lucene.Store.Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        for (int i = 0; i < 100; i++)
        {
            iw.AddDocument(lf.NextDoc());
        }

        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.Commit();
        iw.Dispose();
        lf.Dispose();
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        checker.SetInfoStream(new System.IO.Stream(bos, false, UTF_8));
        if (VERBOSE)
            checker.SetInfoStream(System.@out);
        CheckIndex.Status indexStatus = checker.CheckIndex();
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    public virtual void TestChecksumsOnlyVerbose(Org.Apache.Lucene.Store.Directory dir)
    {
        LineFileDocs lf = new LineFileDocs(Random());
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        for (int i = 0; i < 100; i++)
        {
            iw.AddDocument(lf.NextDoc());
        }

        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.Commit();
        iw.Dispose();
        lf.Dispose();
        System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
        CheckIndex checker = new CheckIndex(dir);
        checker.SetInfoStream(new System.IO.Stream(bos, true, UTF_8));
        if (VERBOSE)
            checker.SetInfoStream(System.@out);
        CheckIndex.Status indexStatus = checker.CheckIndex();
        AssertTrue(indexStatus.clean);
        checker.Dispose();
        analyzer.Dispose();
    }

    public virtual void TestObtainsLock(Org.Apache.Lucene.Store.Directory dir)
    {
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null));
        iw.AddDocument(new Org.Apache.Lucene.Document.Document());
        iw.Commit();
        // keep IW open... should not be able to obtain write lock
        ExpectThrows(typeof(LockObtainFailedException), (() => new CheckIndex(dir)));
        iw.Dispose();
    }
}