using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestMultiSliceMerge : LuceneTestCase
{
    internal Org.Apache.Lucene.Store.Directory dir1;
    internal Org.Apache.Lucene.Store.Directory dir2;
    internal IndexReader reader1;
    internal IndexReader reader2;
    public override void SetUp()
    {
        base.SetUp();
        dir1 = NewDirectory();
        dir2 = NewDirectory();
        Random random = Random();
        RandomIndexWriter iw1 = new RandomIndexWriter(Random(), dir1, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < 100; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("field", Convert.ToString(i), Field.Store.NO));
            doc.Add(NewStringField("field2", Convert.ToString(i % 2 == 0), Field.Store.NO));
            doc.Add(new SortedDocValuesField("field2", new BytesRef(Convert.ToString(i % 2 == 0))));
            iw1.AddDocument(doc);
            if (random.NextBoolean())
            {
                iw1.GetReader().Dispose();
            }
        }

        reader1 = iw1.GetReader();
        iw1.Dispose();
        RandomIndexWriter iw2 = new RandomIndexWriter(Random(), dir2, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < 100; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("field", Convert.ToString(i), Field.Store.NO));
            doc.Add(NewStringField("field2", Convert.ToString(i % 2 == 0), Field.Store.NO));
            doc.Add(new SortedDocValuesField("field2", new BytesRef(Convert.ToString(i % 2 == 0))));
            iw2.AddDocument(doc);
            if (random.NextBoolean())
            {
                iw2.Commit();
            }
        }

        reader2 = iw2.GetReader();
        iw2.Dispose();
    }

    public override void TearDown()
    {
        base.TearDown();
        reader1.Dispose();
        reader2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestMultipleSlicesOfSameIndexSearcher()
    {
        Executor executor1 = ((runnable) => runnable.Run());
        Executor executor2 = ((runnable) => runnable.Run());
        IndexSearcher[] searchers = new IndexSearcher[]
        {
            new IndexSearcher(reader1, executor1),
            new IndexSearcher(reader2, executor2)
        };
        Query query = new MatchAllDocsQuery();
        TopDocs topDocs1 = searchers[0].Search(query, int.MaxValue);
        TopDocs topDocs2 = searchers[1].Search(query, int.MaxValue);
        CheckHits.CheckEqual(query, topDocs1.scoreDocs, topDocs2.scoreDocs);
    }

    public virtual void TestMultipleSlicesOfMultipleIndexSearchers()
    {
        Executor executor1 = ((runnable) => runnable.Run());
        Executor executor2 = ((runnable) => runnable.Run());
        IndexSearcher[] searchers = new IndexSearcher[]
        {
            new IndexSearcher(reader1, executor1),
            new IndexSearcher(reader2, executor2)
        };
        Query query = new MatchAllDocsQuery();
        TopDocs topDocs1 = searchers[0].Search(query, int.MaxValue);
        TopDocs topDocs2 = searchers[1].Search(query, int.MaxValue);
        AssertEquals(topDocs1.scoreDocs.Length, topDocs2.scoreDocs.Length);
        for (int i = 0; i < topDocs1.scoreDocs.Length; i++)
        {
            topDocs1.scoreDocs[i].shardIndex = 0;
            topDocs2.scoreDocs[i].shardIndex = 1;
        }

        TopDocs[] shardHits = new[]
        {
            topDocs1,
            topDocs2
        };
        TopDocs mergedHits1 = TopDocs.Merge(0, topDocs1.scoreDocs.Length, shardHits);
        TopDocs mergedHits2 = TopDocs.Merge(0, topDocs1.scoreDocs.Length, shardHits);
        CheckHits.CheckEqual(query, mergedHits1.scoreDocs, mergedHits2.scoreDocs);
    }
}