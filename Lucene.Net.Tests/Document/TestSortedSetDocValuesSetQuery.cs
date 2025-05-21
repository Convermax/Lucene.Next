using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Document;
public class TestSortedSetDocValuesSetQuery : LuceneTestCase
{
    public virtual void TestMissingTerms()
    {
        string fieldName = "field1";
        Org.Apache.Lucene.Store.Directory rd = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), rd);
        for (int i = 0; i < 100; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            // terms are units of 10;
            int term = i * 10;
            doc.Add(NewStringField(fieldName, "" + term, Field.Store.YES));
            doc.Add(new SortedDocValuesField(fieldName, new BytesRef("" + term)));
            w.AddDocument(doc);
        }

        IndexReader reader = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        int numDocs = reader.NumDocs();
        ScoreDoc[] results;
        IList<BytesRef> terms = new List();
        terms.Add(new BytesRef("5"));
        results = searcher.Search(SortedDocValuesField.NewSlowSetQuery(fieldName, terms), numDocs).scoreDocs;
        AssertEquals("Must match nothing", 0, results.Length);
        terms = new List();
        terms.Add(new BytesRef("10"));
        results = searcher.Search(SortedDocValuesField.NewSlowSetQuery(fieldName, terms), numDocs).scoreDocs;
        AssertEquals("Must match 1", 1, results.Length);
        terms = new List();
        terms.Add(new BytesRef("10"));
        terms.Add(new BytesRef("20"));
        results = searcher.Search(SortedDocValuesField.NewSlowSetQuery(fieldName, terms), numDocs).scoreDocs;
        AssertEquals("Must match 2", 2, results.Length);
        reader.Dispose();
        rd.Dispose();
    }

    public virtual void TestEquals()
    {
        IList<BytesRef> bar = new List();
        bar.Add(new BytesRef("bar"));
        IList<BytesRef> barbar = new List();
        barbar.Add(new BytesRef("bar"));
        barbar.Add(new BytesRef("bar"));
        IList<BytesRef> barbaz = new List();
        barbaz.Add(new BytesRef("bar"));
        barbaz.Add(new BytesRef("baz"));
        IList<BytesRef> bazbar = new List();
        bazbar.Add(new BytesRef("baz"));
        bazbar.Add(new BytesRef("bar"));
        IList<BytesRef> baz = new List();
        baz.Add(new BytesRef("baz"));
        AssertEquals(SortedDocValuesField.NewSlowSetQuery("foo", bar), SortedDocValuesField.NewSlowSetQuery("foo", bar));
        AssertEquals(SortedDocValuesField.NewSlowSetQuery("foo", bar), SortedDocValuesField.NewSlowSetQuery("foo", barbar));
        AssertEquals(SortedDocValuesField.NewSlowSetQuery("foo", barbaz), SortedDocValuesField.NewSlowSetQuery("foo", bazbar));
        AssertNotEquals(SortedDocValuesField.NewSlowSetQuery("foo", bar), SortedDocValuesField.NewSlowSetQuery("foo2", bar));
        AssertNotEquals(SortedDocValuesField.NewSlowSetQuery("foo", bar), SortedDocValuesField.NewSlowSetQuery("foo", baz));
    }

    public virtual void TestDuelTermsQuery()
    {
        int iters = AtLeast(2);
        for (int iter = 0; iter < iters; ++iter)
        {
            IList<Term> allTerms = new List();
            int numTerms = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 10));
            for (int i = 0; i < numTerms; ++i)
            {
                string value = TestUtil.RandomAnalysisString(Random(), 10, true);
                allTerms.Add(new Term("f", value));
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                Term term = allTerms[Random().NextInt(allTerms.Count)];
                doc.Add(new StringField(term.Field(), term.Text(), Field.Store.NO));
                doc.Add(new SortedDocValuesField(term.Field(), new BytesRef(term.Text())));
                iw.AddDocument(doc);
            }

            if (numTerms > 1 && Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(allTerms[0]));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            if (reader.NumDocs() == 0)
            {
                // may occasionally happen if all documents got the same term
                IOUtils.Dispose(reader, dir);
                continue;
            }

            for (int i = 0; i < 100; ++i)
            {
                float boost = Random().NextFloat() * 10;
                int numQueryTerms = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 8));
                IList<Term> queryTerms = new List();
                for (int j = 0; j < numQueryTerms; ++j)
                {
                    queryTerms.Add(allTerms[Random().NextInt(allTerms.Count)]);
                }

                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                foreach (Term term in queryTerms)
                {
                    bq.Add(new TermQuery(term), Occur.SHOULD);
                }

                Query q1 = new BoostQuery(new ConstantScoreQuery(bq.Build()), boost);
                IList<BytesRef> bytesTerms = new List();
                foreach (Term term in queryTerms)
                {
                    bytesTerms.Add(term.Bytes());
                }

                Query q2 = new BoostQuery(SortedDocValuesField.NewSlowSetQuery("f", bytesTerms), boost);
                AssertSameMatches(searcher, q1, q2, true);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestApproximation()
    {
        int iters = AtLeast(2);
        for (int iter = 0; iter < iters; ++iter)
        {
            IList<Term> allTerms = new List();
            int numTerms = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 10));
            for (int i = 0; i < numTerms; ++i)
            {
                string value = TestUtil.RandomAnalysisString(Random(), 10, true);
                allTerms.Add(new Term("f", value));
            }

            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                Term term = allTerms[Random().NextInt(allTerms.Count)];
                doc.Add(new StringField(term.Field(), term.Text(), Field.Store.NO));
                doc.Add(new SortedDocValuesField(term.Field(), new BytesRef(term.Text())));
                iw.AddDocument(doc);
            }

            if (numTerms > 1 && Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(allTerms[0]));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            if (reader.NumDocs() == 0)
            {
                // may occasionally happen if all documents got the same term
                IOUtils.Dispose(reader, dir);
                continue;
            }

            for (int i = 0; i < 100; ++i)
            {
                float boost = Random().NextFloat() * 10;
                int numQueryTerms = TestUtil.NextInt(Random(), 1, 1 << TestUtil.NextInt(Random(), 1, 8));
                IList<Term> queryTerms = new List();
                for (int j = 0; j < numQueryTerms; ++j)
                {
                    queryTerms.Add(allTerms[Random().NextInt(allTerms.Count)]);
                }

                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                foreach (Term term in queryTerms)
                {
                    bq.Add(new TermQuery(term), Occur.SHOULD);
                }

                Query q1 = new BoostQuery(new ConstantScoreQuery(bq.Build()), boost);
                IList<BytesRef> bytesTerms = new List();
                foreach (Term term in queryTerms)
                {
                    bytesTerms.Add(term.Bytes());
                }

                Query q2 = new BoostQuery(SortedDocValuesField.NewSlowSetQuery("f", bytesTerms), boost);
                BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
                bq1.Add(q1, Occur.MUST);
                bq1.Add(new TermQuery(allTerms[0]), Occur.FILTER);
                BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
                bq2.Add(q2, Occur.MUST);
                bq2.Add(new TermQuery(allTerms[0]), Occur.FILTER);
                AssertSameMatches(searcher, bq1.Build(), bq2.Build(), true);
            }

            reader.Dispose();
            dir.Dispose();
        }
    }

    private void AssertSameMatches(IndexSearcher searcher, Query q1, Query q2, bool scores)
    {
        int maxDoc = searcher.GetIndexReader().MaxDoc();
        TopDocs td1 = searcher.Search(q1, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        TopDocs td2 = searcher.Search(q2, maxDoc, scores ? Sort.RELEVANCE : Sort.INDEXORDER);
        AssertEquals(td1.totalHits.Value(), td2.totalHits.Value());
        for (int i = 0; i < td1.scoreDocs.Length; ++i)
        {
            AssertEquals(td1.scoreDocs[i].doc, td2.scoreDocs[i].doc);
            if (scores)
            {
                AssertEquals(td1.scoreDocs[i].score, td2.scoreDocs[i].score, 1E-06);
            }
        }
    }
}