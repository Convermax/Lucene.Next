using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Search;
public class TestPrefixQuery : LuceneTestCase
{
    public virtual void TestPrefixQuery()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        string[] categories = new string[]
        {
            "/Computers",
            "/Computers/Mac",
            "/Computers/Windows"
        };
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        for (int i = 0; i < categories.Length; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("category", categories[i], Field.Store.YES));
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        PrefixQuery query = new PrefixQuery(new Term("category", "/Computers"));
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("All documents in /Computers category and below", 3, hits.Length);
        query = new PrefixQuery(new Term("category", "/Computers/Mac"));
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("One in /Computers/Mac", 1, hits.Length);
        query = new PrefixQuery(new Term("category", ""));
        hits = searcher.Search(query, 1000).scoreDocs;
        AssertEquals("everything", 3, hits.Length);
        writer.Dispose();
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestMatchAll()
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("field", "field", Field.Store.YES));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        PrefixQuery query = new PrefixQuery(new Term("field", ""));
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(1, searcher.Search(query, 1000).totalHits.Value());
        writer.Dispose();
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestRandomBinaryPrefix()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numTerms = AtLeast(1000);
        HashSet<BytesRef> terms = new HashSet();
        while (terms.Count < numTerms)
        {
            byte[] bytes = new byte[TestUtil.NextInt(Random(), 1, 10)];
            Random().NextBytes(bytes);
            terms.Add(new BytesRef(bytes));
        }

        IList<BytesRef> termsList = new List(terms);
        Collections.Shuffle(termsList, Random());
        foreach (BytesRef term in termsList)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("field", term, Field.Store.NO));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            byte[] bytes = new byte[Random().NextInt(3)];
            Random().NextBytes(bytes);
            BytesRef prefix = new BytesRef(bytes);
            PrefixQuery q = new PrefixQuery(new Term("field", prefix));
            int count = 0;
            foreach (BytesRef term in termsList)
            {
                if (StringHelper.StartsWith(term, prefix))
                {
                    count++;
                }
            }

            AssertEquals(count, s.Count(q));
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}