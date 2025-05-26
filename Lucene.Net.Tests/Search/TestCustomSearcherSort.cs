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
public class TestCustomSearcherSort : LuceneTestCase
{
    private Org.Apache.Lucene.Store.Directory index = null;
    private IndexReader reader;
    private Query query = null;
    // reduced from 20000 to 2000 to speed up test...
    private int INDEX_SIZE;
    /// <summary>
    /// Create index and query for test cases.
    /// </summary>
    public override void SetUp()
    {
        base.SetUp();
        INDEX_SIZE = AtLeast(2000);
        index = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), index);
        RandomGen random = new RandomGen(Random());
        for (int i = 0; i < INDEX_SIZE; ++i)
        {
            // don't decrease; if to low the
            // problem doesn't show up
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if ((i % 5) != 0)
            {
                // some documents must not have an entry in the first
                // sort field
                doc.Add(new SortedDocValuesField("publicationDate_", new BytesRef(random.GetLuceneDate())));
            }

            if ((i % 7) == 0)
            {
                // some documents to match the query (see below)
                doc.Add(NewTextField("content", "test", Field.Store.YES));
            }

            // every document has a defined 'mandant' field
            doc.Add(NewStringField("mandant", Convert.ToString(i % 3), Field.Store.YES));
            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        writer.Dispose();
        query = new TermQuery(new Term("content", "test"));
    }

    public override void TearDown()
    {
        reader.Dispose();
        index.Dispose();
        base.TearDown();
    }

    /// <summary>
    /// Run the test using two CustomSearcher instances.
    /// </summary>
    public virtual void TestFieldSortCustomSearcher()
    {
        // log("Run testFieldSortCustomSearcher");
        // define the sort criteria
        Sort custSort = new Sort(new SortField("publicationDate_", SortField.Type.STRING), SortField.FIELD_SCORE);
        IndexSearcher searcher = new CustomSearcher(reader, 2);
        // search and check hits
        MatchHits(searcher, custSort);
    }

    /// <summary>
    /// Run the test using one CustomSearcher wrapped by a MultiSearcher.
    /// </summary>
    public virtual void TestFieldSortSingleSearcher()
    {
        // log("Run testFieldSortSingleSearcher");
        // define the sort criteria
        Sort custSort = new Sort(new SortField("publicationDate_", SortField.Type.STRING), SortField.FIELD_SCORE);
        IndexSearcher searcher = new CustomSearcher(reader, 2);
        // search and check hits
        MatchHits(searcher, custSort);
    }

    // make sure the documents returned by the search match the expected list
    private void MatchHits(IndexSearcher searcher, Sort sort)
    {
        // make a query without sorting first
        ScoreDoc[] hitsByRank = searcher.Search(query, int.MaxValue).scoreDocs;
        // check for duplicates
        CheckHits(hitsByRank, "Sort by rank: ");
        Dictionary<int, int> resultMap = new TreeMap();
        // store hits in TreeMap - TreeMap does not allow duplicates; existing
        // entries are silently overwritten
        for (int hitid = 0; hitid < hitsByRank.Length; ++hitid)
        {
            resultMap.Put(Integer.ValueOf(hitsByRank[hitid].doc), Integer.ValueOf(hitid)); // Value: Hits-Objekt Index
        }

        // now make a query using the sort criteria
        ScoreDoc[] resultSort = searcher.Search(query, int.MaxValue, sort).scoreDocs;
        // check for duplicates
        CheckHits(resultSort, "Sort by custom criteria: ");
        // besides the sorting both sets of hits must be identical
        for (int hitid = 0; hitid < resultSort.Length; ++hitid)
        {
            // document ID
            int idHitDate = Integer.ValueOf(resultSort[hitid].doc);
            // from sorted
            // search
            if (!resultMap.ContainsKey(idHitDate))
            {
                Log("ID " + idHitDate + " not found. Possibliy a duplicate.");
            }

            // same ID must be in the
            AssertTrue(resultMap.ContainsKey(idHitDate));
            // Map from the rank-sorted
            // search
            // every hit must appear once in both result sets --> remove it from the
            // Map.
            // At the end the Map must be empty!
            resultMap.Remove(idHitDate);
        }

        if (resultMap.Count == 0)
        {
        }
        else
        {
            Log("Couldn't match " + resultMap.Count + " hits.");
        }

        AssertEquals(resultMap.Count, 0);
    }

    /// <summary>
    /// Check the hits for duplicates.
    /// </summary>
    private void CheckHits(ScoreDoc[] hits, string prefix)
    {
        if (hits != null)
        {
            Dictionary<int, int> idMap = new TreeMap();
            for (int docnum = 0; docnum < hits.Length; ++docnum)
            {
                int luceneId = null;
                luceneId = Integer.ValueOf(hits[docnum].doc);
                if (idMap.ContainsKey(luceneId))
                {
                    StringBuilder message = new StringBuilder(prefix);
                    message.Append("Duplicate key for hit index = ");
                    message.Append(docnum);
                    message.Append(", previous index = ");
                    message.Append((idMap[luceneId]).ToString());
                    message.Append(", Lucene ID = ");
                    message.Append(luceneId);
                    Log(message.ToString());
                }
                else
                {
                    idMap.Put(luceneId, Integer.ValueOf(docnum));
                }
            }
        }
    }

    // Simply write to console - choosen to be independant of log4j etc
    private void Log(string message)
    {
        if (VERBOSE)
            System.@out.Println(message);
    }

    public class CustomSearcher : IndexSearcher
    {
        private int switcher;
        public CustomSearcher(IndexReader r, int switcher) : base(r)
        {
            this.switcher = switcher;
        }

        public override TopFieldDocs Search(Query query, int nDocs, Sort sort)
        {
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(query, BooleanClause.Occur.MUST);
            bq.Add(new TermQuery(new Term("mandant", Convert.ToString(switcher))), BooleanClause.Occur.MUST);
            return base.Search(bq.Build(), nDocs, sort);
        }

        public override TopDocs Search(Query query, int nDocs)
        {
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(query, BooleanClause.Occur.MUST);
            bq.Add(new TermQuery(new Term("mandant", Convert.ToString(switcher))), BooleanClause.Occur.MUST);
            return base.Search(bq.Build(), nDocs);
        }
    }

    private class RandomGen
    {
        internal RandomGen(Random random)
        {
            this.random = random;
            @base.Set(1980, 1, 1);
        }

        private Random random;
        // we use the default Locale/TZ since LuceneTestCase randomizes it
        private Calendar @base = new GregorianCalendar(TimeZone.GetDefault(), Locale.GetDefault());
        // Just to generate some different Lucene Date strings
        private string GetLuceneDate()
        {
            return DateTools.TimeToString(@base.GetTimeInMillis() + random.NextInt() - int.MinValue, DateTools.Resolution.DAY);
        }
    }
}