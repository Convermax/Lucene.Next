using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestBlockMaxConjunction : LuceneTestCase
{
    private Query MaybeWrap(Query query)
    {
        if (Random().NextBoolean())
        {
            query = new BlockScoreQueryWrapper(query, TestUtil.NextInt(Random(), 2, 8));
            query = new AssertingQuery(Random(), query);
        }

        return query;
    }

    private Query MaybeWrapTwoPhase(Query query)
    {
        if (Random().NextBoolean())
        {
            query = new RandomApproximationQuery(query, Random());
            query = new AssertingQuery(Random(), query);
        }

        return query;
    }

    public virtual void TestRandom()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                doc.Add(new StringField("foo", Convert.ToString(start + j), Store.NO));
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        // Disable search concurrency for this test: it requires a single segment, and no intra-segment
        // concurrency for its assertions to always be valid
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        for (int iter = 0; iter < 100; ++iter)
        {
            int start = Random().NextInt(10);
            int numClauses = Random().NextInt(1 << Random().NextInt(5));
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrap(new TermQuery(new Term("foo", Convert.ToString(start + i)))), Occur.MUST);
            }

            Query query = builder.Build();
            CheckHits.CheckTopScores(Random(), query, searcher);
            int filterTerm = Random().NextInt(30);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.FILTER).Build();
            CheckHits.CheckTopScores(Random(), filteredQuery, searcher);
            builder = new BooleanQuery.Builder();
            for (int i = 0; i < numClauses; ++i)
            {
                builder.Add(MaybeWrapTwoPhase(new TermQuery(new Term("foo", Convert.ToString(start + i)))), Occur.MUST);
            }

            Query twoPhaseQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.FILTER).Build();
            CheckHits.CheckTopScores(Random(), twoPhaseQuery, searcher);
        }

        reader.Dispose();
        dir.Dispose();
    }
}