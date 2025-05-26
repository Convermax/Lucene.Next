using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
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
public class TestSegmentTermEnum : LuceneTestCase
{
    internal Org.Apache.Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
    }

    public override void TearDown()
    {
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestTermEnum()
    {
        Org.Apache.Lucene.Index.IndexWriter writer = null;
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // ADD 100 documents with term : aaa
        // add 100 documents with terms: aaa bbb
        // Therefore, term 'aaa' has document frequency of 200 and term 'bbb' 100
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer, "aaa");
            AddDoc(writer, "aaa bbb");
        }

        writer.Dispose();
        // verify document frequency of terms in an multi segment index
        VerifyDocFreq();
        // merge segments
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        writer.ForceMerge(1);
        writer.Dispose();
        // verify document frequency of terms in a single segment index
        VerifyDocFreq();
    }

    public virtual void TestPrevTermAtEnd()
    {
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetCodec(TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat())));
        AddDoc(writer, "aaa bbb");
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(dir));
        Org.Apache.Lucene.Index.TermsEnum terms = reader.Terms("content").GetEnumerator();
        AssertNotNull(terms.Next());
        AssertEquals("aaa", terms.Term().Utf8ToString());
        AssertNotNull(terms.Next());
        long ordB;
        try
        {
            ordB = terms.Ord();
        }
        catch (NotSupportedException uoe)
        {
            // ok -- codec is not required to support ord
            reader.Dispose();
            return;
        }

        AssertEquals("bbb", terms.Term().Utf8ToString());
        AssertNull(terms.Next());
        terms.SeekExact(ordB);
        AssertEquals("bbb", terms.Term().Utf8ToString());
        reader.Dispose();
    }

    private void VerifyDocFreq()
    {
        IndexReader reader = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termEnum = MultiTerms.GetTerms(reader, "content").GetEnumerator();
        // create enumeration of all terms
        // go to the first term (aaa)
        termEnum.Next();
        // assert that term is 'aaa'
        AssertEquals("aaa", termEnum.Term().Utf8ToString());
        AssertEquals(200, termEnum.DocFreq());
        // go to the second term (bbb)
        termEnum.Next();
        // assert that term is 'bbb'
        AssertEquals("bbb", termEnum.Term().Utf8ToString());
        AssertEquals(100, termEnum.DocFreq());
        // create enumeration of terms after term 'aaa',
        // including 'aaa'
        termEnum.SeekCeil(new BytesRef("aaa"));
        // assert that term is 'aaa'
        AssertEquals("aaa", termEnum.Term().Utf8ToString());
        AssertEquals(200, termEnum.DocFreq());
        // go to term 'bbb'
        termEnum.Next();
        // assert that term is 'bbb'
        AssertEquals("bbb", termEnum.Term().Utf8ToString());
        AssertEquals(100, termEnum.DocFreq());
        reader.Dispose();
    }

    private void AddDoc(Org.Apache.Lucene.Index.IndexWriter writer, string value)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("content", value, Field.Store.NO));
        writer.AddDocument(doc);
    }
}