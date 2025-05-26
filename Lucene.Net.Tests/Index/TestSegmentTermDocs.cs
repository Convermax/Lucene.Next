using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Index;
public class TestSegmentTermDocs : LuceneTestCase
{
    private Org.Apache.Lucene.Document.Document testDoc = new Org.Apache.Lucene.Document.Document();
    private Org.Apache.Lucene.Store.Directory dir;
    private SegmentCommitInfo info;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        DocHelper.SetupDoc(testDoc);
        info = DocHelper.WriteDoc(Random(), dir, testDoc);
    }

    public override void TearDown()
    {
        dir.Dispose();
        base.TearDown();
    }

    public virtual void Test()
    {
        AssertTrue(dir != null);
    }

    public virtual void TestTermDocs()
    {
        // After adding the document, we should be able to read it back in
        SegmentReader reader = new SegmentReader(info, Version.LATEST.major, NewIOContext(Random()));
        AssertTrue(reader != null);
        Org.Apache.Lucene.Index.TermsEnum terms = reader.Terms(DocHelper.TEXT_FIELD_2_KEY).GetEnumerator();
        terms.SeekCeil(new BytesRef("field"));
        PostingsEnum termDocs = TestUtil.Docs(Random(), terms, null, PostingsEnum.FREQS);
        if (termDocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            int docId = termDocs.DocID();
            AssertTrue(docId == 0);
            int freq = termDocs.Freq();
            AssertTrue(freq == 3);
        }

        reader.Dispose();
    }

    public virtual void TestBadSeek()
    {
        {
            // After adding the document, we should be able to read it back in
            SegmentReader reader = new SegmentReader(info, Version.LATEST.major, NewIOContext(Random()));
            AssertTrue(reader != null);
            PostingsEnum termDocs = TestUtil.Docs(Random(), reader, "textField2", new BytesRef("bad"), null, 0);
            AssertNull(termDocs);
            reader.Dispose();
        }

        {
            // After adding the document, we should be able to read it back in
            SegmentReader reader = new SegmentReader(info, Version.LATEST.major, NewIOContext(Random()));
            AssertTrue(reader != null);
            PostingsEnum termDocs = TestUtil.Docs(Random(), reader, "junk", new BytesRef("bad"), null, 0);
            AssertNull(termDocs);
            reader.Dispose();
        }
    }

    public virtual void TestSkipTo()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        Term ta = new Term("content", "aaa");
        for (int i = 0; i < 10; i++)
            AddDoc(writer, "aaa aaa aaa aaa");
        Term tb = new Term("content", "bbb");
        for (int i = 0; i < 16; i++)
            AddDoc(writer, "bbb bbb bbb bbb");
        Term tc = new Term("content", "ccc");
        for (int i = 0; i < 50; i++)
            AddDoc(writer, "ccc ccc ccc ccc");
        // assure that we deal with a single segment
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        PostingsEnum tdocs = TestUtil.Docs(Random(), reader, ta.Field(), new BytesRef(ta.Text()), null, PostingsEnum.FREQS);
        // without optimization (assumption skipInterval == 16)
        // with next
        AssertTrue(tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(0, tdocs.DocID());
        AssertEquals(4, tdocs.Freq());
        AssertTrue(tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, tdocs.DocID());
        AssertEquals(4, tdocs.Freq());
        AssertTrue(tdocs.Advance(2) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(2, tdocs.DocID());
        AssertTrue(tdocs.Advance(4) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(4, tdocs.DocID());
        AssertTrue(tdocs.Advance(9) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(9, tdocs.DocID());
        AssertFalse(tdocs.Advance(10) != DocIdSetIterator.NO_MORE_DOCS);
        // without next
        tdocs = TestUtil.Docs(Random(), reader, ta.Field(), new BytesRef(ta.Text()), null, 0);
        AssertTrue(tdocs.Advance(0) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(0, tdocs.DocID());
        AssertTrue(tdocs.Advance(4) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(4, tdocs.DocID());
        AssertTrue(tdocs.Advance(9) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(9, tdocs.DocID());
        AssertFalse(tdocs.Advance(10) != DocIdSetIterator.NO_MORE_DOCS);
        // exactly skipInterval documents and therefore with optimization
        // with next
        tdocs = TestUtil.Docs(Random(), reader, tb.Field(), new BytesRef(tb.Text()), null, PostingsEnum.FREQS);
        AssertTrue(tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(10, tdocs.DocID());
        AssertEquals(4, tdocs.Freq());
        AssertTrue(tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(11, tdocs.DocID());
        AssertEquals(4, tdocs.Freq());
        AssertTrue(tdocs.Advance(12) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(12, tdocs.DocID());
        AssertTrue(tdocs.Advance(15) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(15, tdocs.DocID());
        AssertTrue(tdocs.Advance(24) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(24, tdocs.DocID());
        AssertTrue(tdocs.Advance(25) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(25, tdocs.DocID());
        AssertFalse(tdocs.Advance(26) != DocIdSetIterator.NO_MORE_DOCS);
        // without next
        tdocs = TestUtil.Docs(Random(), reader, tb.Field(), new BytesRef(tb.Text()), null, PostingsEnum.FREQS);
        AssertTrue(tdocs.Advance(5) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(10, tdocs.DocID());
        AssertTrue(tdocs.Advance(15) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(15, tdocs.DocID());
        AssertTrue(tdocs.Advance(24) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(24, tdocs.DocID());
        AssertTrue(tdocs.Advance(25) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(25, tdocs.DocID());
        AssertFalse(tdocs.Advance(26) != DocIdSetIterator.NO_MORE_DOCS);
        // much more than skipInterval documents and therefore with optimization
        // with next
        tdocs = TestUtil.Docs(Random(), reader, tc.Field(), new BytesRef(tc.Text()), null, PostingsEnum.FREQS);
        AssertTrue(tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(26, tdocs.DocID());
        AssertEquals(4, tdocs.Freq());
        AssertTrue(tdocs.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(27, tdocs.DocID());
        AssertEquals(4, tdocs.Freq());
        AssertTrue(tdocs.Advance(28) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(28, tdocs.DocID());
        AssertTrue(tdocs.Advance(40) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(40, tdocs.DocID());
        AssertTrue(tdocs.Advance(57) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(57, tdocs.DocID());
        AssertTrue(tdocs.Advance(74) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(74, tdocs.DocID());
        AssertTrue(tdocs.Advance(75) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(75, tdocs.DocID());
        AssertFalse(tdocs.Advance(76) != DocIdSetIterator.NO_MORE_DOCS);
        // without next
        tdocs = TestUtil.Docs(Random(), reader, tc.Field(), new BytesRef(tc.Text()), null, 0);
        AssertTrue(tdocs.Advance(5) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(26, tdocs.DocID());
        AssertTrue(tdocs.Advance(40) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(40, tdocs.DocID());
        AssertTrue(tdocs.Advance(57) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(57, tdocs.DocID());
        AssertTrue(tdocs.Advance(74) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(74, tdocs.DocID());
        AssertTrue(tdocs.Advance(75) != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(75, tdocs.DocID());
        AssertFalse(tdocs.Advance(76) != DocIdSetIterator.NO_MORE_DOCS);
        reader.Dispose();
        dir.Dispose();
    }

    private void AddDoc(Org.Apache.Lucene.Index.IndexWriter writer, string value)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", value, Field.Store.NO));
        writer.AddDocument(doc);
    }
}