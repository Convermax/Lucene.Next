using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Store;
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

namespace Lucene.Search;
public class TestSortRescorer : LuceneTestCase
{
    internal IndexSearcher searcher;
    internal Lucene.Index.DirectoryReader reader;
    internal Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetSimilarity(new ClassicSimilarity()));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "1", Field.Store.YES));
        doc.Add(NewTextField("body", "some contents and more contents", Field.Store.NO));
        doc.Add(new NumericDocValuesField("popularity", 5));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "2", Field.Store.YES));
        doc.Add(NewTextField("body", "another document with different contents", Field.Store.NO));
        doc.Add(new NumericDocValuesField("popularity", 20));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("id", "3", Field.Store.YES));
        doc.Add(NewTextField("body", "crappy contents", Field.Store.NO));
        doc.Add(new NumericDocValuesField("popularity", 2));
        iw.AddDocument(doc);
        reader = iw.GetReader();
        searcher = new IndexSearcher(reader);
        // TODO: fix this test to not be so flaky and use newSearcher
        searcher.SetSimilarity(new ClassicSimilarity());
        iw.Dispose();
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestBasic()
    {
        // create a sort field and sort by it (reverse order)
        Query query = new TermQuery(new Term("body", "contents"));
        IndexReader r = searcher.GetIndexReader();
        // Just first pass query
        TopDocs hits = searcher.Search(query, 10);
        AssertEquals(3, hits.totalHits.value);
        AssertEquals("3", r.StoredFields().Document(hits.scoreDocs[0].doc)["id"]);
        AssertEquals("1", r.StoredFields().Document(hits.scoreDocs[1].doc)["id"]);
        AssertEquals("2", r.StoredFields().Document(hits.scoreDocs[2].doc)["id"]);
        // Now, rescore:
        Sort sort = new Sort(new SortField("popularity", SortField.Type.INT, true));
        Rescorer rescorer = new SortRescorer(sort);
        hits = rescorer.Rescore(searcher, hits, 10);
        AssertEquals(3, hits.totalHits.value);
        AssertEquals("2", r.StoredFields().Document(hits.scoreDocs[0].doc)["id"]);
        AssertEquals("1", r.StoredFields().Document(hits.scoreDocs[1].doc)["id"]);
        AssertEquals("3", r.StoredFields().Document(hits.scoreDocs[2].doc)["id"]);
        string expl = rescorer.Explain(searcher, searcher.Explain(query, hits.scoreDocs[0].doc), hits.scoreDocs[0].doc).ToString();
        // Confirm the explanation breaks out the individual
        // sort fields:
        AssertTrue(expl, expl.Contains("= sort field <int: \"popularity\">! value=20"));
        // Confirm the explanation includes first pass details:
        AssertTrue(expl.Contains("= first pass score"));
        AssertTrue(expl.Contains("body:contents in"));
    }

    public virtual void TestDoubleValuesSourceSort()
    {
        // create a sort field and sort by it (reverse order)
        Query query = new TermQuery(new Term("body", "contents"));
        IndexReader r = searcher.GetIndexReader();
        // Just first pass query
        TopDocs hits = searcher.Search(query, 10);
        AssertEquals(3, hits.totalHits.value);
        AssertEquals("3", r.StoredFields().Document(hits.scoreDocs[0].doc)["id"]);
        AssertEquals("1", r.StoredFields().Document(hits.scoreDocs[1].doc)["id"]);
        AssertEquals("2", r.StoredFields().Document(hits.scoreDocs[2].doc)["id"]);
        DoubleValuesSource source = DoubleValuesSource.FromLongField("popularity");
        // Now, rescore:
        Sort sort = new Sort(source.GetSortField(true));
        Rescorer rescorer = new SortRescorer(sort);
        hits = rescorer.Rescore(searcher, hits, 10);
        AssertEquals(3, hits.totalHits.value);
        AssertEquals("2", r.StoredFields().Document(hits.scoreDocs[0].doc)["id"]);
        AssertEquals("1", r.StoredFields().Document(hits.scoreDocs[1].doc)["id"]);
        AssertEquals("3", r.StoredFields().Document(hits.scoreDocs[2].doc)["id"]);
        string expl = rescorer.Explain(searcher, searcher.Explain(query, hits.scoreDocs[0].doc), hits.scoreDocs[0].doc).ToString();
        // Confirm the explanation breaks out the individual
        // sort fields:
        AssertTrue(expl, expl.Contains("= sort field <double(popularity)>! value=20.0"));
        // Confirm the explanation includes first pass details:
        AssertTrue(expl.Contains("= first pass score"));
        AssertTrue(expl.Contains("body:contents in"));
    }

    public virtual void TestRandom()
    {
        Lucene.Store.Directory dir = NewDirectory();
        int numDocs = AtLeast(1000);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int[] idToNum = new int[numDocs];
        int maxValue = TestUtil.NextInt(Random(), 10, 1000000);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewStringField("id", "" + i, Field.Store.YES));
            int numTokens = TestUtil.NextInt(Random(), 1, 10);
            StringBuilder b = new StringBuilder();
            for (int j = 0; j < numTokens; j++)
            {
                b.Append("a ");
            }

            doc.Add(NewTextField("field", b.ToString(), Field.Store.NO));
            idToNum[i] = Random().NextInt(maxValue);
            doc.Add(new NumericDocValuesField("num", idToNum[i]));
            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher s = NewSearcher(r);
        int numHits = TestUtil.NextInt(Random(), 1, numDocs);
        bool reverse = Random().NextBoolean();
        TopDocs hits = s.Search(new TermQuery(new Term("field", "a")), numHits);
        Rescorer rescorer = new SortRescorer(new Sort(new SortField("num", SortField.Type.INT, reverse)));
        TopDocs hits2 = rescorer.Rescore(s, hits, numHits);
        int[] expected = new int[numHits];
        for (int i = 0; i < numHits; i++)
        {
            expected[i] = hits.scoreDocs[i].doc;
        }

        int reverseInt = reverse ? -1 : 1;
        DummyArrays.Sort(expected, new AnonymousIComparer());
        int[] rescored = Stream.Of(hits2.scoreDocs).Map(((d) => d.doc)).ToArray<Integer[]>();
        AssertArrayEquals(expected, rescored);
        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIComparer : IComparer<int>
    {
        private int reverseInt;
        private IndexReader r;
        private int[] idToNum;

        public AnonymousIComparer(int reverseInt, IndexReader r, int[] idToNum)
        {
            this.reverseInt = reverseInt;
            this.r = r;
            this.idToNum = idToNum;
        }

        public int Compare(int a, int b)
        {
            try
            {
                int av = idToNum[int.Parse(r.StoredFields().Document(a)["id"])];
                int bv = idToNum[int.Parse(r.StoredFields().Document(b)["id"])];
                if (av < bv)
                {
                    return -reverseInt;
                }
                else if (bv < av)
                {
                    return reverseInt;
                }
                else
                {
                    // Tie break by docID
                    return a - b;
                }
            }
            catch (System.IO.IOException ioe)
            {
                throw new Exception(nameof(IOException), ioe);
            }
        }
    }
}