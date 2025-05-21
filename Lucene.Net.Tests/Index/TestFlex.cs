using Org.Apache.Lucene.Document;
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
public class TestFlex : LuceneTestCase
{
    // Test non-flex API emulated on flex index
    public virtual void TestNonFlex()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        int DOC_COUNT = 177;
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(7).SetMergePolicy(NewLogMergePolicy()));
        for (int iter = 0; iter < 2; iter++)
        {
            if (iter == 0)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(NewTextField("field1", "this is field1", Field.Store.NO));
                doc.Add(NewTextField("field2", "this is field2", Field.Store.NO));
                doc.Add(NewTextField("field3", "aaa", Field.Store.NO));
                doc.Add(NewTextField("field4", "bbb", Field.Store.NO));
                for (int i = 0; i < DOC_COUNT; i++)
                {
                    w.AddDocument(doc);
                }
            }
            else
            {
                w.ForceMerge(1);
            }

            IndexReader r = DirectoryReader.Open(w);
            Org.Apache.Lucene.Index.TermsEnum terms = MultiTerms.GetTerms(r, "field3").GetEnumerator();
            AssertEquals(TermsEnum.SeekStatus.END, terms.SeekCeil(new BytesRef("abc")));
            r.Dispose();
        }

        w.Dispose();
        d.Dispose();
    }

    public virtual void TestTermOrd()
    {
        Org.Apache.Lucene.Store.Directory d = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetCodec(TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("f", "a b c", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.TermsEnum terms = GetOnlyLeafReader(r).Terms("f").GetEnumerator();
        AssertTrue(terms.Next() != null);
        try
        {
            AssertEquals(0, terms.Ord());
        }
        catch (NotSupportedException uoe)
        {
        }

        r.Dispose();
        w.Dispose();
        d.Dispose();
    }
}