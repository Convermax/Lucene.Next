using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Codecs.Asserting;
using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene;
public class TestExternalCodecs : LuceneTestCase
{
    private sealed class CustomPerFieldCodec : AssertingCodec
    {
        private readonly PostingsFormat ramFormat = PostingsFormat.ForName("RAMOnly");
        private readonly PostingsFormat defaultFormat = TestUtil.GetDefaultPostingsFormat();
        public override PostingsFormat GetPostingsFormatForField(string field)
        {
            if (field.Equals("field2") || field.Equals("field1") || field.Equals("id"))
            {
                return defaultFormat;
            }
            else
            {
                return ramFormat;
            }
        }
    }

    // tests storing "id" and "field2" fields as pulsing codec,
    // whose term sort is backwards unicode code point, and
    // storing "field1" as a custom entirely-in-RAM codec
    public virtual void TestPerFieldCodec()
    {
        int NUM_DOCS = AtLeast(173);
        if (VERBOSE)
        {
            System.@out.Println("TEST: NUM_DOCS=" + NUM_DOCS);
        }

        BaseDirectoryWrapper dir = NewDirectory();
        // we use a custom codec provider
        dir.SetCheckIndexOnClose(false);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetCodec(new CustomPerFieldCodec()).SetMergePolicy(NewLogMergePolicy(3)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // uses default codec:
        doc.Add(NewTextField("field1", "this field uses the standard codec as the test", Field.Store.NO));
        // uses memory codec:
        Org.Apache.Lucene.Document.Field field2 = NewTextField("field2", "this field uses the memory codec as the test", Field.Store.NO);
        doc.Add(field2);
        Org.Apache.Lucene.Document.Field idField = NewStringField("id", "", Field.Store.NO);
        doc.Add(idField);
        for (int i = 0; i < NUM_DOCS; i++)
        {
            idField.SetStringValue("" + i);
            w.AddDocument(doc);
            if ((i + 1) % 10 == 0)
            {
                w.Commit();
            }
        }

        if (VERBOSE)
        {
            System.@out.Println("TEST: now delete id=77");
        }

        w.DeleteDocuments(new Term("id", "77"));
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(NUM_DOCS - 1, r.NumDocs());
        IndexSearcher s = NewSearcher(r);
        AssertEquals(NUM_DOCS - 1, s.Count(new TermQuery(new Term("field1", "standard"))));
        AssertEquals(NUM_DOCS - 1, s.Count(new TermQuery(new Term("field2", "memory"))));
        r.Dispose();
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now delete 2nd doc");
        }

        w.DeleteDocuments(new Term("id", "44"));
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now force merge");
        }

        w.ForceMerge(1);
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now open reader");
        }

        r = DirectoryReader.Open(w);
        AssertEquals(NUM_DOCS - 2, r.MaxDoc());
        AssertEquals(NUM_DOCS - 2, r.NumDocs());
        s = NewSearcher(r);
        AssertEquals(NUM_DOCS - 2, s.Count(new TermQuery(new Term("field1", "standard"))));
        AssertEquals(NUM_DOCS - 2, s.Count(new TermQuery(new Term("field2", "memory"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("id", "76"))));
        AssertEquals(0, s.Count(new TermQuery(new Term("id", "77"))));
        AssertEquals(0, s.Count(new TermQuery(new Term("id", "44"))));
        if (VERBOSE)
        {
            System.@out.Println("\nTEST: now close NRT reader");
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}