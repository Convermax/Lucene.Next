using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestParallelTermEnum : LuceneTestCase
{
    private LeafReader ir1;
    private LeafReader ir2;
    private Org.Apache.Lucene.Store.Directory rd1;
    private Org.Apache.Lucene.Store.Directory rd2;
    public override void SetUp()
    {
        base.SetUp();
        Org.Apache.Lucene.Document.Document doc;
        rd1 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw1 = new Org.Apache.Lucene.Index.IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field1", "the quick brown fox jumps", Field.Store.YES));
        doc.Add(NewTextField("field2", "the quick brown fox jumps", Field.Store.YES));
        iw1.AddDocument(doc);
        iw1.Dispose();
        rd2 = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw2 = new Org.Apache.Lucene.Index.IndexWriter(rd2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("field1", "the fox jumps over the lazy dog", Field.Store.YES));
        doc.Add(NewTextField("field3", "the fox jumps over the lazy dog", Field.Store.YES));
        iw2.AddDocument(doc);
        iw2.Dispose();
        this.ir1 = GetOnlyLeafReader(DirectoryReader.Open(rd1));
        this.ir2 = GetOnlyLeafReader(DirectoryReader.Open(rd2));
    }

    public override void TearDown()
    {
        ir1.Dispose();
        ir2.Dispose();
        rd1.Dispose();
        rd2.Dispose();
        base.TearDown();
    }

    private void CheckTerms(Terms terms, params string[] termsList)
    {
        AssertNotNull(terms);
        Org.Apache.Lucene.Index.TermsEnum te = terms.GetEnumerator();
        foreach (string t in termsList)
        {
            BytesRef b = te.Next();
            AssertNotNull(b);
            AssertEquals(t, b.Utf8ToString());
            PostingsEnum td = TestUtil.Docs(Random(), te, null, PostingsEnum.NONE);
            AssertTrue(td.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            AssertEquals(0, td.DocID());
            AssertEquals(td.NextDoc(), DocIdSetIterator.NO_MORE_DOCS);
        }

        AssertNull(te.Next());
    }

    public virtual void Test1()
    {
        ParallelLeafReader pr = new ParallelLeafReader(ir1, ir2);
        AssertEquals(3, pr.GetFieldInfos().Count);
        CheckTerms(pr.Terms("field1"), "brown", "fox", "jumps", "quick", "the");
        CheckTerms(pr.Terms("field2"), "brown", "fox", "jumps", "quick", "the");
        CheckTerms(pr.Terms("field3"), "dog", "fox", "jumps", "lazy", "over", "the");
    }
}