using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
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

namespace Lucene.Index;
public class TestReaderClosed : LuceneTestCase
{
    private Lucene.Index.DirectoryReader reader;
    private Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.KEYWORD, false)).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 50, 1000)));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field field = NewStringField("field", "", Field.Store.NO);
        doc.Add(field);
        // we generate awful prefixes: good for testing.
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
        catch (ObjectDisposedException _)
        {
        }
        catch (RejectedExecutionException _)
        {
        }
    }

    public override void TearDown()
    {
        dir.Dispose();
        base.TearDown();
    }
}