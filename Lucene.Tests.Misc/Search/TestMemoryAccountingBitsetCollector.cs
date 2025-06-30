using Lucene.Document;
using Lucene.Index;
using Lucene.Misc;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Misc.Search;
public class TestMemoryAccountingBitsetCollector : LuceneTestCase
{
    internal Lucene.Store.Directory dir;
    internal IndexReader reader;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 1000; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("field", Convert.ToString(i), Field.Store.NO));
            doc.Add(NewStringField("field2", Convert.ToString(i % 2 == 0), Field.Store.NO));
            doc.Add(new SortedDocValuesField("field2", new BytesRef(Convert.ToString(i % 2 == 0))));
            iw.AddDocument(doc);
        }

        reader = iw.GetReader();
        iw.Dispose();
    }

    public override void TearDown()
    {
        base.TearDown();
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMemoryAccountingBitsetCollectorMemoryLimit()
    {
        long perCollectorMemoryLimit = 150;
        CollectorMemoryTracker tracker = new CollectorMemoryTracker("testMemoryTracker", perCollectorMemoryLimit);
        MemoryAccountingBitsetCollector bitSetCollector = new MemoryAccountingBitsetCollector(tracker);
        IndexSearcher searcher = new IndexSearcher(reader);
        ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            searcher.Search(new MatchAllDocsQuery(), bitSetCollector);
        }));
    }
}