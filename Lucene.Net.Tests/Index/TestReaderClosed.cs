using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Index;
public class TestReaderClosed : LuceneTestCase
{
    private Org.Apache.Lucene.Index.DirectoryReader reader;
    private Org.Apache.Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = NewStringField("field", "", Field.Store.NO);
        doc.Add(field);
        // we generate aweful prefixes: good for testing.
        // but for preflex codec, the test can be very slow, so use less iterations.
        int num = AtLeast(10);
        for (int i = 0; i < num; i++)
        {
            field.SetStringValue(TestUtil.RandomUnicodeString(Random(), 10));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
    }

    public virtual void Test()
    {
        AssertTrue(reader.GetRefCount() > 0);
        IndexSearcher searcher = NewSearcher(reader);
        TermRangeQuery query = TermRangeQuery.NewStringRange("field", "a", "z", true, true);
        searcher.Search(query, 5);
        reader.Dispose();
        try
        {
            searcher.Search(query, 5);
        }
        catch (ObjectDisposedException ace)
        {
        }
        catch (RejectedExecutionException ree)
        {
        }
    }

    // LUCENE-3800
    public virtual void TestReaderChaining()
    {
        AssertTrue(reader.GetRefCount() > 0);
        LeafReader wrappedReader = new ParallelLeafReader(GetOnlyLeafReader(reader));
        // We wrap with a OwnCacheKeyMultiReader so that closing the underlying reader
        // does not terminate the threadpool (if that index searcher uses one)
        IndexSearcher searcher = NewSearcher(new OwnCacheKeyMultiReader(wrappedReader));
        TermRangeQuery query = TermRangeQuery.NewStringRange("field", "a", "z", true, true);
        searcher.Search(query, 5);
        // close original child reader
        reader.Dispose();
        try
        {
            searcher.Search(query, 5);
        }
        catch (Exception e)
        {
            ObjectDisposedException ace = null;
            for (Exception t = e; t != null; t = t.GetCause())
            {
                if (t is ObjectDisposedException)
                {
                    ace = (ObjectDisposedException)(t);
                }
            }

            if (ace == null)
            {
                throw new InvalidOperationException("Query failed, but not due to an AlreadyClosedException", e);
            }

            AssertEquals("this IndexReader cannot be used anymore as one of its child readers was closed", ace.GetMessage());
        }
        finally
        {
            // close executor: in case of wrap-wrap-wrapping
            searcher.GetIndexReader().Dispose();
        }
    }

    public override void TearDown()
    {
        dir.Dispose();
        base.TearDown();
    }
}