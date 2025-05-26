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
public class TestSearchAfter : LuceneTestCase
{
    private Org.Apache.Lucene.Store.Directory dir;
    private IndexReader reader;
    private IndexSearcher searcher;
    private int iter;
    private IList<SortField> allSortFields;
    public override void SetUp()
    {
        base.SetUp();
        allSortFields = new List(Arrays.AsList(new SortField[] { new SortField("int", SortField.Type.INT, false), new SortField("long", SortField.Type.LONG, false), new SortField("float", SortField.Type.FLOAT, false), new SortField("double", SortField.Type.DOUBLE, false), new SortField("bytes", SortField.Type.STRING, false), new SortField("bytesval", SortField.Type.STRING_VAL, false), new SortField("int", SortField.Type.INT, true), new SortField("long", SortField.Type.LONG, true), new SortField("float", SortField.Type.FLOAT, true), new SortField("double", SortField.Type.DOUBLE, true), new SortField("bytes", SortField.Type.STRING, true), new SortField("bytesval", SortField.Type.STRING_VAL, true), SortField.FIELD_SCORE, SortField.FIELD_DOC }));
        // Also test missing first / last for the "string" sorts:
        foreach (string field in new string[]
        {
            "bytes",
            "sortedbytesdocvalues"
        }

        )
        {
            for (int rev = 0; rev < 2; rev++)
            {
                bool reversed = rev == 0;
                SortField sf = new SortField(field, SortField.Type.STRING, reversed);
                sf.SetMissingValue(SortField.STRING_FIRST);
                allSortFields.Add(sf);
                sf = new SortField(field, SortField.Type.STRING, reversed);
                sf.SetMissingValue(SortField.STRING_LAST);
                allSortFields.Add(sf);
            }
        }

        // Also test missing first / last for the "string_val" sorts:
        foreach (string field in new string[]
        {
            "sortedbytesdocvaluesval",
            "straightbytesdocvalues"
        }

        )
        {
            for (int rev = 0; rev < 2; rev++)
            {
                bool reversed = rev == 0;
                SortField sf = new SortField(field, SortField.Type.STRING_VAL, reversed);
                sf.SetMissingValue(SortField.STRING_FIRST);
                allSortFields.Add(sf);
                sf = new SortField(field, SortField.Type.STRING_VAL, reversed);
                sf.SetMissingValue(SortField.STRING_LAST);
                allSortFields.Add(sf);
            }
        }

        int limit = allSortFields.Count;
        for (int i = 0; i < limit; i++)
        {
            SortField sf = allSortFields[i];
            if (sf.GetType() == SortField.Type.INT)
            {
                SortField sf2 = new SortField(sf.GetField(), SortField.Type.INT, sf.GetReverse());
                sf2.SetMissingValue(Random().NextInt());
                allSortFields.Add(sf2);
            }
            else if (sf.GetType() == SortField.Type.LONG)
            {
                SortField sf2 = new SortField(sf.GetField(), SortField.Type.LONG, sf.GetReverse());
                sf2.SetMissingValue(Random().NextLong());
                allSortFields.Add(sf2);
            }
            else if (sf.GetType() == SortField.Type.FLOAT)
            {
                SortField sf2 = new SortField(sf.GetField(), SortField.Type.FLOAT, sf.GetReverse());
                sf2.SetMissingValue(Random().NextFloat());
                allSortFields.Add(sf2);
            }
            else if (sf.GetType() == SortField.Type.DOUBLE)
            {
                SortField sf2 = new SortField(sf.GetField(), SortField.Type.DOUBLE, sf.GetReverse());
                sf2.SetMissingValue(Random().NextDouble());
                allSortFields.Add(sf2);
            }
        }

        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(200);
        Random r = Random();
        for (int i = 0; i < numDocs; i++)
        {
            IList<Org.Apache.Lucene.Document.Field> fields = new List();
            fields.Add(NewTextField("english", English.IntToEnglish(i), Field.Store.NO));
            fields.Add(NewTextField("oddeven", (i % 2 == 0) ? "even" : "odd", Field.Store.NO));
            fields.Add(new NumericDocValuesField("byte", (byte)(r.NextInt())));
            fields.Add(new NumericDocValuesField("short", (short)(r.NextInt())));
            fields.Add(new NumericDocValuesField("int", r.NextInt()));
            fields.Add(new NumericDocValuesField("long", r.NextLong()));
            fields.Add(new FloatDocValuesField("float", r.NextFloat()));
            fields.Add(new DoubleDocValuesField("double", r.NextDouble()));
            fields.Add(new SortedDocValuesField("bytes", new BytesRef(TestUtil.RandomRealisticUnicodeString(Random()))));
            fields.Add(new BinaryDocValuesField("bytesval", new BytesRef(TestUtil.RandomRealisticUnicodeString(Random()))));
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            document.Add(new StoredField("id", "" + i));
            if (VERBOSE)
            {
                System.@out.Println("  add doc id=" + i);
            }

            foreach (Org.Apache.Lucene.Document.Field field in fields)
            {
                // So we are sometimes missing that field:
                if (Random().NextInt(5) != 4)
                {
                    document.Add(field);
                    if (VERBOSE)
                    {
                        System.@out.Println("    " + field);
                    }
                }
            }

            iw.AddDocument(document);
            if (Random().NextInt(50) == 17)
            {
                iw.Commit();
            }
        }

        reader = iw.GetReader();
        iw.Dispose();
        searcher = NewSearcher(reader);
        if (VERBOSE)
        {
            System.@out.Println("  searcher=" + searcher);
        }
    }

    public override void TearDown()
    {
        reader.Dispose();
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestQueries()
    {
        // because the first page has a null 'after', we get a normal collector.
        // so we need to run the test a few times to ensure we will collect multiple
        // pages.
        int n = AtLeast(20);
        for (int i = 0; i < n; i++)
        {
            AssertQuery(new MatchAllDocsQuery(), null);
            AssertQuery(new TermQuery(new Term("english", "one")), null);
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(new TermQuery(new Term("english", "one")), BooleanClause.Occur.SHOULD);
            bq.Add(new TermQuery(new Term("oddeven", "even")), BooleanClause.Occur.SHOULD);
            AssertQuery(bq.Build(), null);
        }
    }

    internal virtual void AssertQuery(Query query)
    {
        AssertQuery(query, null);
        AssertQuery(query, Sort.RELEVANCE);
        AssertQuery(query, Sort.INDEXORDER);
        foreach (SortField sortField in allSortFields)
        {
            AssertQuery(query, new Sort(new SortField[] { sortField }));
        }

        for (int i = 0; i < 20; i++)
        {
            AssertQuery(query, GetRandomSort());
        }
    }

    internal virtual Sort GetRandomSort()
    {
        SortField[] sortFields = new SortField[TestUtil.NextInt(Random(), 2, 7)];
        for (int i = 0; i < sortFields.Length; i++)
        {
            sortFields[i] = allSortFields[Random().NextInt(allSortFields.Count)];
        }

        return new Sort(sortFields);
    }

    internal virtual void AssertQuery(Query query, Sort sort)
    {
        int maxDoc = searcher.GetIndexReader().MaxDoc();
        TopDocs all;
        int pageSize = TestUtil.NextInt(Random(), 1, maxDoc * 2);
        if (VERBOSE)
        {
            System.@out.Println("\nassertQuery " + (iter++) + ": query=" + query + " sort=" + sort + " pageSize=" + pageSize);
        }

        bool doScores;
        CollectorManager<object, TopDocs> allManager;
        if (sort == null)
        {
            allManager = new TopScoreDocCollectorManager(maxDoc, null, int.MaxValue);
            doScores = false;
        }
        else if (sort == Sort.RELEVANCE)
        {
            allManager = new TopFieldCollectorManager(sort, maxDoc, null, int.MaxValue, true);
            doScores = true;
        }
        else
        {
            allManager = new TopFieldCollectorManager(sort, maxDoc, null, int.MaxValue, true);
            doScores = Random().NextBoolean();
        }

        all = searcher.Search(query, allManager);
        if (doScores)
        {
            TopFieldCollector.PopulateScores(all.scoreDocs, searcher, query);
        }

        if (VERBOSE)
        {
            System.@out.Println("  all.totalHits.value()=" + all.totalHits.Value());
            int upto = 0;
            StoredFields storedFields = searcher.StoredFields();
            foreach (ScoreDoc scoreDoc in all.scoreDocs)
            {
                System.@out.Println("    hit " + (upto++) + ": id=" + storedFields.Document(scoreDoc.doc)["id"] + " " + scoreDoc);
            }
        }

        int pageStart = 0;
        ScoreDoc lastBottom = null;
        while (pageStart < all.totalHits.Value())
        {
            TopDocs paged;
            CollectorManager<object, TopDocs> pagedManager;
            if (sort == null)
            {
                if (VERBOSE)
                {
                    System.@out.Println("  iter lastBottom=" + lastBottom);
                }

                pagedManager = new TopScoreDocCollectorManager(pageSize, lastBottom, int.MaxValue, true);
            }
            else
            {
                if (VERBOSE)
                {
                    System.@out.Println("  iter lastBottom=" + lastBottom);
                }

                pagedManager = new TopFieldCollectorManager(sort, pageSize, (FieldDoc)(lastBottom), int.MaxValue, true);
            }

            paged = searcher.Search(query, pagedManager);
            if (doScores)
            {
                TopFieldCollector.PopulateScores(paged.scoreDocs, searcher, query);
            }

            if (VERBOSE)
            {
                System.@out.Println("    " + paged.scoreDocs.Length + " hits on page");
            }

            if (paged.scoreDocs.Length == 0)
            {
                break;
            }

            AssertPage(pageStart, all, paged);
            pageStart += paged.scoreDocs.Length;
            lastBottom = paged.scoreDocs[paged.scoreDocs.Length - 1];
        }

        AssertEquals(all.scoreDocs.Length, pageStart);
    }

    internal virtual void AssertPage(int pageStart, TopDocs all, TopDocs paged)
    {
        AssertEquals(all.totalHits.Value(), paged.totalHits.Value());
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < paged.scoreDocs.Length; i++)
        {
            ScoreDoc sd1 = all.scoreDocs[pageStart + i];
            ScoreDoc sd2 = paged.scoreDocs[i];
            if (VERBOSE)
            {
                System.@out.Println("    hit " + (pageStart + i));
                System.@out.Println("      expected id=" + storedFields.Document(sd1.doc)["id"] + " " + sd1);
                System.@out.Println("        actual id=" + storedFields.Document(sd2.doc)["id"] + " " + sd2);
            }

            AssertEquals(sd1.doc, sd2.doc);
            AssertEquals(sd1.score, sd2.score, 0F);
            if (sd1 is FieldDoc)
            {
                AssertTrue(sd2 is FieldDoc);
                AssertArrayEquals(((FieldDoc)(sd1)).fields, ((FieldDoc)(sd2)).fields);
            }
        }
    }
}