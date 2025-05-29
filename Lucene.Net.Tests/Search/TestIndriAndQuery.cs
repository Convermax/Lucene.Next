using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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
public class TestIndriAndQuery : LuceneTestCase
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float SCORE_COMP_THRESH = 0.0000F;
    public Similarity sim = new IndriDirichletSimilarity();
    public Org.Apache.Lucene.Store.Directory index;
    public IndexReader r;
    public IndexSearcher s;
    public override void SetUp()
    {
        base.SetUp();
        index = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), index, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, true, MockTokenFilter.ENGLISH_STOPSET)).SetSimilarity(sim).SetMergePolicy(NewLogMergePolicy()));
        // Query is "President Washington"
        {
            Org.Apache.Lucene.Document.Document d1 = new Org.Apache.Lucene.Document.Document();
            d1.Add(NewField("id", "d1", TextField.TYPE_STORED));
            d1.Add(NewTextField("body", "President Washington was the first leader of the US", Field.Store.YES));
            writer.AddDocument(d1);
        }

        {
            Org.Apache.Lucene.Document.Document d2 = new Org.Apache.Lucene.Document.Document();
            d2.Add(NewField("id", "d2", TextField.TYPE_STORED));
            d2.Add(NewTextField("body", "The president is head of the executive branch of government", Field.Store.YES));
            writer.AddDocument(d2);
        }

        {
            Org.Apache.Lucene.Document.Document d3 = new Org.Apache.Lucene.Document.Document();
            d3.Add(NewField("id", "d3", TextField.TYPE_STORED));
            d3.Add(NewTextField("body", "George Washington was a general in the Revolutionary War", Field.Store.YES));
            writer.AddDocument(d3);
        }

        {
            Org.Apache.Lucene.Document.Document d4 = new Org.Apache.Lucene.Document.Document();
            d4.Add(NewField("id", "d4", TextField.TYPE_STORED));
            d4.Add(NewTextField("body", "A company or college can have a president", Field.Store.YES));
            writer.AddDocument(d4);
        }

        writer.ForceMerge(1);
        r = GetOnlyLeafReader(writer.GetReader());
        writer.Dispose();
        s = new IndexSearcher(r);
        s.SetSimilarity(sim);
    }

    public override void TearDown()
    {
        r.Dispose();
        index.Dispose();
        base.TearDown();
    }

    public virtual void TestSimpleQuery1()
    {
        BooleanClause clause1 = new BooleanClause(Tq("body", "george"), Occur.SHOULD);
        BooleanClause clause2 = new BooleanClause(Tq("body", "washington"), Occur.SHOULD);
        IndriAndQuery q = new IndriAndQuery(Arrays.AsList(clause1, clause2));
        ScoreDoc[] h = s.Search(q, 1000).scoreDocs;
        try
        {
            AssertEquals("2 docs should match " + q.ToString(), 2, h.Length);
        }
        catch (Exception e)
        {
            PrintHits("testSimpleEqualScores1", h, s);
            throw e;
        }
    }

    public virtual void TestSimpleQuery2()
    {
        BooleanClause clause1 = new BooleanClause(Tq("body", "president"), Occur.SHOULD);
        BooleanClause clause2 = new BooleanClause(Tq("body", "washington"), Occur.SHOULD);
        IndriAndQuery q = new IndriAndQuery(Arrays.AsList(clause1, clause2));
        ScoreDoc[] h = s.Search(q, 1000).scoreDocs;
        try
        {
            AssertEquals("all docs should match " + q.ToString(), 4, h.Length);
        }
        catch (Exception e)
        {
            PrintHits("testSimpleEqualScores1", h, s);
            throw e;
        }
    }

    /// <summary>
    /// macro
    /// </summary>
    protected virtual Query Tq(string f, string t)
    {
        return new TermQuery(new Term(f, t));
    }

    /// <summary>
    /// macro
    /// </summary>
    protected virtual Query Tq(string f, string t, float b)
    {
        Query q = Tq(f, t);
        return new BoostQuery(q, b);
    }

    protected virtual void PrintHits(string test, ScoreDoc[] h, IndexSearcher searcher)
    {
        System.err.Println("------- " + test + " -------");
        StoredFields storedFields = searcher.StoredFields();
        for (int i = 0; i < h.Length; i++)
        {
            Org.Apache.Lucene.Document.Document d = storedFields.Document(h[i].doc);
            float score = h[i].score;
            System.err.Println("#" + i + ": " + score + " - " + d["body"]);
        }
    }
}