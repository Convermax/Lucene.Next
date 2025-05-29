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
public class TestSearch : LuceneTestCase
{
    /// <summary>
    /// This test performs a number of searches. It also compares output of searches using multi-file
    /// index segments with single-file index segments.
    /// 
    /// <p>TODO: someone should check that the results of the searches are still correct by adding
    /// assert statements. Right now, the test passes if the results are the same between multi-file
    /// and single-file formats, even if the results are wrong.
    /// </summary>
    public virtual void TestSearch()
    {
        System.IO.StringWriter sw = new System.IO.StringWriter();
        PrintWriter pw = new PrintWriter(sw, true);
        DoTestSearch(Random(), pw, false);
        pw.Dispose();
        sw.Dispose();
        string multiFileOutput = sw.ToString();
        sw = new System.IO.StringWriter();
        pw = new PrintWriter(sw, true);
        DoTestSearch(Random(), pw, true);
        pw.Dispose();
        sw.Dispose();
        string singleFileOutput = sw.ToString();
        AssertEquals(multiFileOutput, singleFileOutput);
    }

    private void DoTestSearch(Random random, PrintWriter @out, bool useCompoundFile)
    {
        Org.Apache.Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(random);
        Org.Apache.Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        MergePolicy mp = conf.GetMergePolicy();
        mp.SetNoCFSRatio(useCompoundFile ? 1.0 : 0.0);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(directory, conf);
        string[] docs = new[]
        {
            "a b c d e",
            "a b c d e a b c d e",
            "a b c d e f g h i j",
            "a c e",
            "e c a",
            "a c e a c e",
            "a c e a b c"
        };
        for (int j = 0; j < docs.Length; j++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(NewTextField("contents", docs[j], Field.Store.YES));
            d.Add(new NumericDocValuesField("id", j));
            writer.AddDocument(d);
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(directory);
        IndexSearcher searcher = NewSearcher(reader);
        ScoreDoc[] hits = null;
        Sort sort = new Sort(SortField.FIELD_SCORE, new SortField("id", SortField.Type.INT));
        foreach (Query query in BuildQueries())
        {
            @out.Println("Query: " + query.ToString("contents"));
            if (VERBOSE)
            {
                System.@out.Println("TEST: query=" + query);
            }

            hits = searcher.Search(query, 1000, sort).scoreDocs;
            @out.Println(hits.Length + " total results");
            StoredFields storedFields = searcher.StoredFields();
            for (int i = 0; i < hits.Length && i < 10; i++)
            {
                Org.Apache.Lucene.Document.Document d = storedFields.Document(hits[i].doc);
                @out.Println(i + " " + hits[i].score + " " + d["contents"]);
            }
        }

        reader.Dispose();
        directory.Dispose();
    }

    private IList<Query> BuildQueries()
    {
        IList<Query> queries = new List();
        BooleanQuery.Builder booleanAB = new BooleanQuery.Builder();
        booleanAB.Add(new TermQuery(new Term("contents", "a")), BooleanClause.Occur.SHOULD);
        booleanAB.Add(new TermQuery(new Term("contents", "b")), BooleanClause.Occur.SHOULD);
        queries.Add(booleanAB.Build());
        PhraseQuery phraseAB = new PhraseQuery("contents", "a", "b");
        queries.Add(phraseAB);
        PhraseQuery phraseABC = new PhraseQuery("contents", "a", "b", "c");
        queries.Add(phraseABC);
        BooleanQuery.Builder booleanAC = new BooleanQuery.Builder();
        booleanAC.Add(new TermQuery(new Term("contents", "a")), BooleanClause.Occur.SHOULD);
        booleanAC.Add(new TermQuery(new Term("contents", "c")), BooleanClause.Occur.SHOULD);
        queries.Add(booleanAC.Build());
        PhraseQuery phraseAC = new PhraseQuery("contents", "a", "c");
        queries.Add(phraseAC);
        PhraseQuery phraseACE = new PhraseQuery("contents", "a", "c", "e");
        queries.Add(phraseACE);
        return queries;
    }
}