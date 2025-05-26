using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Util.Automaton;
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
public class TestMultiTermConstantScore : TestBaseRangeFilter
{
    /// <summary>
    /// threshold for comparing floats
    /// </summary>
    public static readonly float SCORE_COMP_THRESH = 1E-06F;
    public static readonly HashSet<MultiTermQuery.RewriteMethod> CONSTANT_SCORE_REWRITES = Set.Of(MultiTermQuery.CONSTANT_SCORE_REWRITE, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE);
    internal static Org.Apache.Lucene.Store.Directory small;
    internal static IndexReader reader;
    public static void AssertEquals(string m, int e, int a)
    {
        DummyAssert.AssertEquals(m, e, a);
    }

    public static void BeforeClass()
    {
        string[] data = new string[]
        {
            "A 1 2 3 4 5 6",
            "Z       4 5 6",
            null,
            "B   2   4 5 6",
            "Y     3   5 6",
            null,
            "C     3     6",
            "X       4 5 6"
        };
        small = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), small, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.WHITESPACE, false)).SetMergePolicy(NewLogMergePolicy()));
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetTokenized(false);
        for (int i = 0; i < data.Length; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewField("id", String.ValueOf(i), customType)); // Field.Keyword("id",String.valueOf(i)));
            // Field.Keyword("all","all"));
            doc.Add(NewField("all", "all", customType));
            if (null != data[i])
            {
                // Field.Text("data",data[i]));
                doc.Add(NewTextField("data", data[i], Field.Store.YES));
            }

            writer.AddDocument(doc);
        }

        reader = writer.GetReader();
        writer.Dispose();
    }

    public static void AfterClass()
    {
        reader.Dispose();
        small.Dispose();
        reader = null;
        small = null;
    }

    /// <summary>
    /// macro for readability
    /// </summary>
    public static Query Csrq(string f, string l, string h, bool il, bool ih, MultiTermQuery.RewriteMethod method)
    {
        TermRangeQuery query = TermRangeQuery.NewStringRange(f, l, h, il, ih, method);
        if (VERBOSE)
        {
            System.@out.Println("TEST: query=" + query + " method=" + method);
        }

        return query;
    }

    /// <summary>
    /// macro for readability
    /// </summary>
    public static Query Cspq(Term prefix, MultiTermQuery.RewriteMethod method)
    {
        return new PrefixQuery(prefix, method);
    }

    /// <summary>
    /// macro for readability
    /// </summary>
    public static Query Cswcq(Term wild, MultiTermQuery.RewriteMethod method)
    {
        return new WildcardQuery(wild, Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, method);
    }

    public virtual void TestBasics()
    {
        foreach (MultiTermQuery.RewriteMethod rw in CONSTANT_SCORE_REWRITES)
        {
            QueryUtils.Check(Csrq("data", "1", "6", T, T, rw));
            QueryUtils.Check(Csrq("data", "A", "Z", T, T, rw));
            QueryUtils.CheckUnequal(Csrq("data", "1", "6", T, T, rw), Csrq("data", "A", "Z", T, T, rw));
            QueryUtils.Check(Cspq(new Term("data", "p*u?"), rw));
            QueryUtils.CheckUnequal(Cspq(new Term("data", "pre*"), rw), Cspq(new Term("data", "pres*"), rw));
            QueryUtils.Check(Cswcq(new Term("data", "p"), rw));
            QueryUtils.CheckUnequal(Cswcq(new Term("data", "pre*n?t"), rw), Cswcq(new Term("data", "pr*t?j"), rw));
        }
    }

    public virtual void TestEqualScores()
    {
        IndexSearcher search = NewSearcher(reader);
        ScoreDoc[] result;
        result = search.Search(Csrq("data", "1", "6", T, T, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE), 1000).scoreDocs;
        int numHits = result.Length;
        AssertEquals("wrong number of results", 6, numHits);
        float score = result[0].score;
        for (int i = 1; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].score, SCORE_COMP_THRESH);
        }

        result = search.Search(Csrq("data", "1", "6", T, T, MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE), 1000).scoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 6, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].score, SCORE_COMP_THRESH);
        }

        result = search.Search(Csrq("data", "1", "6", T, T, MultiTermQuery.CONSTANT_SCORE_REWRITE), 1000).scoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 6, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].score, SCORE_COMP_THRESH);
        }
    }

    public virtual // return a CSQ!
 void TestEqualScoresWhenNoHits()
    {
        IndexSearcher search = NewSearcher(reader);
        ScoreDoc[] result;
        TermQuery dummyTerm = new TermQuery(new Term("data", "1"));
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        // hits one doc
        bq.Add(dummyTerm, BooleanClause.Occur.SHOULD);
        bq.Add(Csrq("data", "#", "#", T, T, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE), BooleanClause.Occur.SHOULD); // hits no docs
        result = search.Search(bq.Build(), 1000).scoreDocs;
        int numHits = result.Length;
        AssertEquals("wrong number of results", 1, numHits);
        float score = result[0].score;
        for (int i = 1; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].score, SCORE_COMP_THRESH);
        }

        bq = new BooleanQuery.Builder();
        // hits one doc
        bq.Add(dummyTerm, BooleanClause.Occur.SHOULD);
        bq.Add(Csrq("data", "#", "#", T, T, MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE), BooleanClause.Occur.SHOULD); // hits no docs
        result = search.Search(bq.Build(), 1000).scoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 1, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].score, SCORE_COMP_THRESH);
        }

        bq = new BooleanQuery.Builder();
        // hits one doc
        bq.Add(dummyTerm, BooleanClause.Occur.SHOULD);
        bq.Add(Csrq("data", "#", "#", T, T, MultiTermQuery.CONSTANT_SCORE_REWRITE), BooleanClause.Occur.SHOULD); // hits no docs
        result = search.Search(bq.Build(), 1000).scoreDocs;
        numHits = result.Length;
        AssertEquals("wrong number of results", 1, numHits);
        for (int i = 0; i < numHits; i++)
        {
            AssertEquals("score for " + i + " was not the same", score, result[i].score, SCORE_COMP_THRESH);
        }
    }

    public virtual void TestBooleanOrderUnAffected()
    {
        IndexSearcher search = NewSearcher(reader);
        foreach (MultiTermQuery.RewriteMethod rw in CONSTANT_SCORE_REWRITES)
        {
            Query rq = TermRangeQuery.NewStringRange("data", "1", "4", T, T, rw);
            ScoreDoc[] expected = search.Search(rq, 1000).scoreDocs;
            int numHits = expected.Length;
            BooleanQuery.Builder q = new BooleanQuery.Builder();
            // T, F);
            q.Add(rq, BooleanClause.Occur.MUST);
            // T, F);
            q.Add(Csrq("data", "1", "6", T, T, rw), BooleanClause.Occur.MUST);
            ScoreDoc[] actual = search.Search(q.Build(), 1000).scoreDocs;
            AssertEquals("wrong number of hits", numHits, actual.Length);
            for (int i = 0; i < numHits; i++)
            {
                AssertEquals("mismatch in docid for hit#" + i, expected[i].doc, actual[i].doc);
            }
        }
    }

    public virtual void TestRangeQueryId()
    {
        IndexReader reader = signedIndexReader;
        IndexSearcher search = NewSearcher(reader);
        if (VERBOSE)
        {
            System.@out.Println("TEST: reader=" + reader);
        }

        int medId = ((maxId - minId) / 2);
        string minIP = Pad(minId);
        string maxIP = Pad(maxId);
        string medIP = Pad(medId);
        int numDocs = reader.NumDocs();
        AssertEquals("num of docs", numDocs, 1 + maxId - minId);
        ScoreDoc[] result;
        foreach (MultiTermQuery.RewriteMethod rw in CONSTANT_SCORE_REWRITES)
        {
            result = search.Search(Csrq("id", minIP, maxIP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("find all", numDocs, result.Length);
            result = search.Search(Csrq("id", minIP, maxIP, T, F, rw), numDocs).scoreDocs;
            AssertEquals("all but last", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", minIP, maxIP, F, T, rw), numDocs).scoreDocs;
            AssertEquals("all but first", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", minIP, maxIP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("all but ends", numDocs - 2, result.Length);
            result = search.Search(Csrq("id", medIP, maxIP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("med and up", 1 + maxId - medId, result.Length);
            result = search.Search(Csrq("id", minIP, medIP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("up to med", 1 + medId - minId, result.Length);
            result = search.Search(Csrq("id", minIP, null, T, F, rw), numDocs).scoreDocs;
            AssertEquals("min and up", numDocs, result.Length);
            result = search.Search(Csrq("id", null, maxIP, F, T, rw), numDocs).scoreDocs;
            AssertEquals("max and down", numDocs, result.Length);
            result = search.Search(Csrq("id", minIP, null, F, F, rw), numDocs).scoreDocs;
            AssertEquals("not min, but up", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", null, maxIP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("not max, but down", numDocs - 1, result.Length);
            result = search.Search(Csrq("id", medIP, maxIP, T, F, rw), numDocs).scoreDocs;
            AssertEquals("med and up, not max", maxId - medId, result.Length);
            result = search.Search(Csrq("id", minIP, medIP, F, T, rw), numDocs).scoreDocs;
            AssertEquals("not min, up to med", medId - minId, result.Length);
            result = search.Search(Csrq("id", minIP, minIP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("min,min,F,F", 0, result.Length);
            result = search.Search(Csrq("id", medIP, medIP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("med,med,F,F", 0, result.Length);
            result = search.Search(Csrq("id", maxIP, maxIP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("max,max,F,F", 0, result.Length);
            result = search.Search(Csrq("id", minIP, minIP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("min,min,T,T", 1, result.Length);
            result = search.Search(Csrq("id", null, minIP, F, T, rw), numDocs).scoreDocs;
            AssertEquals("nul,min,F,T", 1, result.Length);
            result = search.Search(Csrq("id", maxIP, maxIP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("max,max,T,T", 1, result.Length);
            result = search.Search(Csrq("id", maxIP, null, T, F, rw), numDocs).scoreDocs;
            AssertEquals("max,nul,T,T", 1, result.Length);
            result = search.Search(Csrq("id", medIP, medIP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("med,med,T,T", 1, result.Length);
        }
    }

    public virtual void TestRangeQueryRand()
    {
        IndexReader reader = signedIndexReader;
        IndexSearcher search = NewSearcher(reader);
        string minRP = Pad(signedIndexDir.minR);
        string maxRP = Pad(signedIndexDir.maxR);
        int numDocs = reader.NumDocs();
        AssertEquals("num of docs", numDocs, 1 + maxId - minId);
        ScoreDoc[] result;
        foreach (MultiTermQuery.RewriteMethod rw in CONSTANT_SCORE_REWRITES)
        {
            result = search.Search(Csrq("rand", minRP, maxRP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("find all", numDocs, result.Length);
            result = search.Search(Csrq("rand", minRP, maxRP, T, F, rw), numDocs).scoreDocs;
            AssertEquals("all but biggest", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", minRP, maxRP, F, T, rw), numDocs).scoreDocs;
            AssertEquals("all but smallest", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", minRP, maxRP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("all but extremes", numDocs - 2, result.Length);
            result = search.Search(Csrq("rand", minRP, null, T, F, rw), numDocs).scoreDocs;
            AssertEquals("smallest and up", numDocs, result.Length);
            result = search.Search(Csrq("rand", null, maxRP, F, T, rw), numDocs).scoreDocs;
            AssertEquals("biggest and down", numDocs, result.Length);
            result = search.Search(Csrq("rand", minRP, null, F, F, rw), numDocs).scoreDocs;
            AssertEquals("not smallest, but up", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", null, maxRP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("not biggest, but down", numDocs - 1, result.Length);
            result = search.Search(Csrq("rand", minRP, minRP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("min,min,F,F", 0, result.Length);
            result = search.Search(Csrq("rand", maxRP, maxRP, F, F, rw), numDocs).scoreDocs;
            AssertEquals("max,max,F,F", 0, result.Length);
            result = search.Search(Csrq("rand", minRP, minRP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("min,min,T,T", 1, result.Length);
            result = search.Search(Csrq("rand", null, minRP, F, T, rw), numDocs).scoreDocs;
            AssertEquals("nul,min,F,T", 1, result.Length);
            result = search.Search(Csrq("rand", maxRP, maxRP, T, T, rw), numDocs).scoreDocs;
            AssertEquals("max,max,T,T", 1, result.Length);
            result = search.Search(Csrq("rand", maxRP, null, T, F, rw), numDocs).scoreDocs;
            AssertEquals("max,nul,T,T", 1, result.Length);
        }
    }
}