using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestSearchForDuplicates : LuceneTestCase
{
    internal static readonly string PRIORITY_FIELD = "priority";
    internal static readonly string ID_FIELD = "id";
    internal static readonly string HIGH_PRIORITY = "high";
    internal static readonly string MED_PRIORITY = "medium";
    internal static readonly string LOW_PRIORITY = "low";
    /// <summary>
    /// This test compares search results when using and not using compound files.
    /// 
    /// <p>TODO: There is rudimentary search result validation as well, but it is simply based on
    /// asserting the output observed in the old test case, without really knowing if the output is
    /// correct. Someone needs to validate this output and make any changes to the checkHits method.
    /// </summary>
    public virtual void TestRun()
    {
        System.IO.StringWriter sw = new System.IO.StringWriter();
        PrintWriter pw = new PrintWriter(sw, true);
        int MAX_DOCS = AtLeast(225);
        DoTest(Random(), pw, false, MAX_DOCS);
        pw.Dispose();
        sw.Dispose();
        string multiFileOutput = sw.ToString();
        sw = new System.IO.StringWriter();
        pw = new PrintWriter(sw, true);
        DoTest(Random(), pw, true, MAX_DOCS);
        pw.Dispose();
        sw.Dispose();
        string singleFileOutput = sw.ToString();
        AssertEquals(multiFileOutput, singleFileOutput);
    }

    private void DoTest(Random random, PrintWriter @out, bool useCompoundFiles, int MAX_DOCS)
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(random);
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        MergePolicy mp = conf.GetMergePolicy();
        mp.SetNoCFSRatio(useCompoundFiles ? 1.0 : 0.0);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, conf);
        if (VERBOSE)
        {
            System.@out.Println("TEST: now build index MAX_DOCS=" + MAX_DOCS);
        }

        for (int j = 0; j < MAX_DOCS; j++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(NewTextField(PRIORITY_FIELD, HIGH_PRIORITY, Field.Store.YES));
            d.Add(new StoredField(ID_FIELD, j));
            d.Add(new NumericDocValuesField(ID_FIELD, j));
            writer.AddDocument(d);
        }

        writer.Dispose();
        // try a search without OR
        IndexReader reader = DirectoryReader.Open(directory);
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new TermQuery(new Term(PRIORITY_FIELD, HIGH_PRIORITY));
        @out.Println("Query: " + query.ToString(PRIORITY_FIELD));
        if (VERBOSE)
        {
            System.@out.Println("TEST: search query=" + query);
        }

        Sort sort = new Sort(SortField.FIELD_SCORE, new SortField(ID_FIELD, SortField.Type.INT));
        ScoreDoc[] hits = searcher.Search(query, MAX_DOCS, sort).scoreDocs;
        PrintHits(@out, hits, searcher);
        CheckHits(hits, MAX_DOCS, searcher);
        // try a new search with OR
        searcher = NewSearcher(reader);
        hits = null;
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(PRIORITY_FIELD, HIGH_PRIORITY)), BooleanClause.Occur.SHOULD);
        booleanQuery.Add(new TermQuery(new Term(PRIORITY_FIELD, MED_PRIORITY)), BooleanClause.Occur.SHOULD);
        @out.Println("Query: " + booleanQuery.Build().ToString(PRIORITY_FIELD));
        hits = searcher.Search(booleanQuery.Build(), MAX_DOCS, sort).scoreDocs;
        PrintHits(@out, hits, searcher);
        CheckHits(hits, MAX_DOCS, searcher);
        reader.Dispose();
        directory.Dispose();
    }

    private void PrintHits(PrintWriter @out, ScoreDoc[] hits, IndexSearcher searcher)
    {
        @out.Println(hits.Length + " total results\n");
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < hits.Length; i++)
        {
            if (i < 10 || (i > 94 && i < 105))
            {
                Org.Apache.Lucene.Document.Document d = storedFields.Document(hits[i].doc);
                @out.Println(i + " " + d[ID_FIELD]);
            }
        }
    }

    private void CheckHits(ScoreDoc[] hits, int expectedCount, IndexSearcher searcher)
    {
        AssertEquals("total results", expectedCount, hits.Length);
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < hits.Length; i++)
        {
            if (i < 10 || (i > 94 && i < 105))
            {
                Org.Apache.Lucene.Document.Document d = storedFields.Document(hits[i].doc);
                AssertEquals("check " + i, String.ValueOf(i), d[ID_FIELD]);
            }
        }
    }
}