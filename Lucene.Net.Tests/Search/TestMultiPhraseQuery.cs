using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
public class TestMultiPhraseQuery : LuceneTestCase
{
    public virtual void TestPhrasePrefix()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Add("blueberry pie", writer);
        Add("blueberry strudel", writer);
        Add("blueberry pizza", writer);
        Add("blueberry chewing gum", writer);
        Add("bluebird pizza", writer);
        Add("bluebird foobar pizza", writer);
        Add("piccadilly circus", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // search for "blueberry pi*":
        MultiPhraseQuery.Builder query1builder = new MultiPhraseQuery.Builder();
        // search for "strawberry pi*":
        MultiPhraseQuery.Builder query2builder = new MultiPhraseQuery.Builder();
        query1builder.Add(new Term("body", "blueberry"));
        query2builder.Add(new Term("body", "strawberry"));
        LinkedList<Term> termsWithPrefix = new LinkedList();
        // this TermEnum gives "piccadilly", "pie" and "pizza".
        string prefix = "pi";
        Org.Apache.Lucene.Index.TermsEnum te = MultiTerms.GetTerms(reader, "body").GetEnumerator();
        te.SeekCeil(new BytesRef(prefix));
        do
        {
            string s = te.Term().Utf8ToString();
            if (s.StartsWith(prefix))
            {
                termsWithPrefix.Add(new Term("body", s));
            }
            else
            {
                break;
            }
        }
        while (te.Next() != null);
        query1builder.Add(termsWithPrefix.ToArray(new Term[0]));
        MultiPhraseQuery query1 = query1builder.Build();
        AssertEquals("body:\"blueberry (piccadilly pie pizza)\"", query1.ToString());
        query2builder.Add(termsWithPrefix.ToArray(new Term[0]));
        MultiPhraseQuery query2 = query2builder.Build();
        AssertEquals("body:\"strawberry (piccadilly pie pizza)\"", query2.ToString());
        ScoreDoc[] result;
        result = searcher.Search(query1, 1000).scoreDocs;
        AssertEquals(2, result.Length);
        result = searcher.Search(query2, 1000).scoreDocs;
        AssertEquals(0, result.Length);
        // search for "blue* pizza":
        MultiPhraseQuery.Builder query3builder = new MultiPhraseQuery.Builder();
        termsWithPrefix.Clear();
        prefix = "blue";
        te.SeekCeil(new BytesRef(prefix));
        do
        {
            if (te.Term().Utf8ToString().StartsWith(prefix))
            {
                termsWithPrefix.Add(new Term("body", te.Term().Utf8ToString()));
            }
        }
        while (te.Next() != null);
        query3builder.Add(termsWithPrefix.ToArray(new Term[0]));
        query3builder.Add(new Term("body", "pizza"));
        MultiPhraseQuery query3 = query3builder.Build();
        result = searcher.Search(query3, 1000).scoreDocs;
        // blueberry pizza, bluebird pizza
        AssertEquals(2, result.Length);
        AssertEquals("body:\"(blueberry bluebird) pizza\"", query3.ToString());
        // test slop:
        query3builder.SetSlop(1);
        query3 = query3builder.Build();
        result = searcher.Search(query3, 1000).scoreDocs;
        // just make sure no exc:
        searcher.Explain(query3, 0);
        // blueberry pizza, bluebird pizza, bluebird
        AssertEquals(3, result.Length);
        MultiPhraseQuery.Builder query4builder = new MultiPhraseQuery.Builder();
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            query4builder.Add(new Term("field1", "foo"));
            query4builder.Add(new Term("field2", "foobar"));
        }));
        writer.Dispose();
        reader.Dispose();
        indexStore.Dispose();
    }

    // LUCENE-2580
    public virtual void TestTall()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Add("blueberry chocolate pie", writer);
        Add("blueberry chocolate tart", writer);
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(new Term("body", "blueberry"));
        qb.Add(new Term("body", "chocolate"));
        qb.Add(new Term[] { new Term("body", "pie"), new Term("body", "tart") });
        AssertEquals(2, searcher.Count(qb.Build()));
        r.Dispose();
        indexStore.Dispose();
    }

    public virtual void TestMultiSloppyWithRepeats()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Add("a b c d e f g h i k", writer);
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        // this will fail, when the scorer would propagate [a] rather than [a,b],
        qb.Add(new Term[] { new Term("body", "a"), new Term("body", "b") });
        qb.Add(new Term[] { new Term("body", "a") });
        qb.SetSlop(6);
        // should match on "a b"
        AssertEquals(1, searcher.Count(qb.Build()));
        r.Dispose();
        indexStore.Dispose();
    }

    public virtual void TestMultiExactWithRepeats()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Add("a b c d e f g h i k", writer);
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(new Term[] { new Term("body", "a"), new Term("body", "d") }, 0);
        qb.Add(new Term[] { new Term("body", "a"), new Term("body", "f") }, 2);
        // should match on "a b"
        AssertEquals(1, searcher.Count(qb.Build()));
        r.Dispose();
        indexStore.Dispose();
    }

    private void Add(string s, RandomIndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("body", s, Field.Store.YES));
        writer.AddDocument(doc);
    }

    public virtual void TestBooleanQueryContainingSingleTermPrefixQuery()
    {
        // this tests against bug 33161 (now fixed)
        // In order to cause the bug, the outer query must have more than one term
        // and all terms required.
        // The contained PhraseMultiQuery must contain exactly one term array.
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Add("blueberry pie", writer);
        Add("blueberry chewing gum", writer);
        Add("blue raspberry pie", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // This query will be equivalent to +body:pie +body:"blue*"
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term("body", "pie")), BooleanClause.Occur.MUST);
        MultiPhraseQuery.Builder troubleBuilder = new MultiPhraseQuery.Builder();
        troubleBuilder.Add(new Term[] { new Term("body", "blueberry"), new Term("body", "blue") });
        q.Add(troubleBuilder.Build(), BooleanClause.Occur.MUST);
        // exception will be thrown here without fix
        ScoreDoc[] hits = searcher.Search(q.Build(), 1000).scoreDocs;
        AssertEquals("Wrong number of hits", 2, hits.Length);
        // just make sure no exc:
        searcher.Explain(q.Build(), 0);
        writer.Dispose();
        reader.Dispose();
        indexStore.Dispose();
    }

    public virtual void TestPhrasePrefixWithBooleanQuery()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Add("This is a test", "object", writer);
        Add("a note", "note", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // This query will be equivalent to +type:note +body:"a t*"
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term("type", "note")), BooleanClause.Occur.MUST);
        MultiPhraseQuery.Builder troubleBuilder = new MultiPhraseQuery.Builder();
        troubleBuilder.Add(new Term("body", "a"));
        troubleBuilder.Add(new Term[] { new Term("body", "test"), new Term("body", "this") });
        q.Add(troubleBuilder.Build(), BooleanClause.Occur.MUST);
        // exception will be thrown here without fix for #35626:
        ScoreDoc[] hits = searcher.Search(q.Build(), 1000).scoreDocs;
        AssertEquals("Wrong number of hits", 0, hits.Length);
        writer.Dispose();
        reader.Dispose();
        indexStore.Dispose();
    }

    public virtual void TestNoDocs()
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        Add("a note", "note", writer);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(new Term("body", "a"));
        qb.Add(new Term[] { new Term("body", "nope"), new Term("body", "nope") });
        MultiPhraseQuery q = qb.Build();
        AssertEquals("Wrong number of hits", 0, searcher.Count(q));
        // just make sure no exc:
        searcher.Explain(q, 0);
        writer.Dispose();
        reader.Dispose();
        indexStore.Dispose();
    }

    public virtual void TestHashCodeAndEquals()
    {
        MultiPhraseQuery.Builder query1builder = new MultiPhraseQuery.Builder();
        MultiPhraseQuery query1 = query1builder.Build();
        MultiPhraseQuery.Builder query2builder = new MultiPhraseQuery.Builder();
        MultiPhraseQuery query2 = query2builder.Build();
        AssertEquals(query1.GetHashCode(), query2.GetHashCode());
        AssertEquals(query1, query2);
        Term term1 = new Term("someField", "someText");
        query1builder.Add(term1);
        query1 = query1builder.Build();
        query2builder.Add(term1);
        query2 = query2builder.Build();
        AssertEquals(query1.GetHashCode(), query2.GetHashCode());
        AssertEquals(query1, query2);
        Term term2 = new Term("someField", "someMoreText");
        query1builder.Add(term2);
        query1 = query1builder.Build();
        AssertFalse(query1.GetHashCode() == query2.GetHashCode());
        AssertFalse(query1.Equals(query2));
        query2builder.Add(term2);
        query2 = query2builder.Build();
        AssertEquals(query1.GetHashCode(), query2.GetHashCode());
        AssertEquals(query1, query2);
    }

    private void Add(string s, string type, RandomIndexWriter writer)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("body", s, Field.Store.YES));
        doc.Add(NewStringField("type", type, Field.Store.NO));
        writer.AddDocument(doc);
    }

    // LUCENE-2526
    public virtual void TestEmptyToString()
    {
        new MultiPhraseQuery.Builder().Build().ToString();
    }

    public virtual void TestZeroPosIncr()
    {
        Org.Apache.Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Token[] tokens = new Token[3];
        tokens[0] = new Token();
        tokens[0].Append("a");
        tokens[0].SetPositionIncrement(1);
        tokens[1] = new Token();
        tokens[1].Append("b");
        tokens[1].SetPositionIncrement(0);
        tokens[2] = new Token();
        tokens[2].Append("c");
        tokens[2].SetPositionIncrement(0);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", new CannedTokenStream(tokens)));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", new CannedTokenStream(tokens)));
        writer.AddDocument(doc);
        IndexReader r = writer.GetReader();
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        MultiPhraseQuery.Builder mpqb = new MultiPhraseQuery.Builder();
        // mpq.setSlop(1);
        // NOTE: not great that if we do the else clause here we
        // get different scores!  MultiPhraseQuery counts that
        // phrase as occurring twice per doc (it should be 1, I
        // think?).  This is because MultipleTermPositions is able to
        // return the same position more than once (0, in this
        // case):
        if (true)
        {
            mpqb.Add(new Term[] { new Term("field", "b"), new Term("field", "c") }, 0);
            mpqb.Add(new Term[] { new Term("field", "a") }, 0);
        }
        else
        {
            mpqb.Add(new Term[] { new Term("field", "a") }, 0);
            mpqb.Add(new Term[] { new Term("field", "b"), new Term("field", "c") }, 0);
        }

        TopDocs hits = s.Search(mpqb.Build(), 2);
        AssertEquals(2, hits.totalHits.Value());
        AssertEquals(hits.scoreDocs[0].score, hits.scoreDocs[1].score, 1E-05);
        /*
         for(int hit=0;hit<hits.totalHits.value();hit++) {
         ScoreDoc sd = hits.scoreDocs[hit];
         System.out.println("  hit doc=" + sd.doc + " score=" + sd.score);
         }
         */
        r.Dispose();
        dir.Dispose();
    }

    private static Token MakeToken(string text, int posIncr)
    {
        Token t = new Token();
        t.Append(text);
        t.SetPositionIncrement(posIncr);
        return t;
    }

    private static readonly Token[] INCR_0_DOC_TOKENS = new Token[]
    {
        MakeToken("x", 1),
        MakeToken("a", 1),
        MakeToken("1", 0),
        MakeToken("m", 1),
        MakeToken("b", 1),
        MakeToken("1", 0),
        MakeToken("n", 1),
        MakeToken("c", 1),
        MakeToken("y", 1)
    };
    private static readonly Token[] INCR_0_QUERY_TOKENS_AND = new Token[]
    {
        MakeToken("a", 1),
        MakeToken("1", 0),
        MakeToken("b", 1),
        MakeToken("1", 0),
        MakeToken("c", 1)
    };
    private static readonly Token[][] INCR_0_QUERY_TOKENS_AND_OR_MATCH = new Token[][]
    {
        new[]
        {
            MakeToken("a", 1)
        },
        new[]
        {
            MakeToken("x", 1),
            MakeToken("1", 0)
        },
        new[]
        {
            MakeToken("b", 2)
        },
        new[]
        {
            MakeToken("x", 2),
            MakeToken("1", 0)
        },
        new[]
        {
            MakeToken("c", 3)
        }
    };
    private static readonly Token[][] INCR_0_QUERY_TOKENS_AND_OR_NO_MATCHN = new Token[][]
    {
        new[]
        {
            MakeToken("x", 1)
        },
        new[]
        {
            MakeToken("a", 1),
            MakeToken("1", 0)
        },
        new[]
        {
            MakeToken("x", 2)
        },
        new[]
        {
            MakeToken("b", 2),
            MakeToken("1", 0)
        },
        new[]
        {
            MakeToken("c", 3)
        }
    };
    /// <summary>
    /// using query parser, MPQ will be created, and will not be strict about having all query terms in
    /// each position - one of each position is sufficient (OR logic)
    /// </summary>
    public virtual void TestZeroPosIncrSloppyParsedAnd()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(new Term[] { new Term("field", "a"), new Term("field", "1") }, -1);
        qb.Add(new Term[] { new Term("field", "b"), new Term("field", "1") }, 0);
        qb.Add(new Term[] { new Term("field", "c") }, 1);
        DoTestZeroPosIncrSloppy(qb.Build(), 0);
        qb.SetSlop(1);
        DoTestZeroPosIncrSloppy(qb.Build(), 0);
        qb.SetSlop(2);
        DoTestZeroPosIncrSloppy(qb.Build(), 1);
    }

    private void DoTestZeroPosIncrSloppy(Query q, int nExpected)
    {
        // random dir
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig cfg = NewIndexWriterConfig(null);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, cfg);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("field", new CannedTokenStream(INCR_0_DOC_TOKENS)));
        writer.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher s = NewSearcher(r);
        if (VERBOSE)
        {
            System.@out.Println("QUERY=" + q);
        }

        TopDocs hits = s.Search(q, 1);
        AssertEquals("wrong number of results", nExpected, hits.totalHits.Value());
        if (VERBOSE)
        {
            for (int hit = 0; hit < hits.totalHits.Value(); hit++)
            {
                ScoreDoc sd = hits.scoreDocs[hit];
                System.@out.Println("  hit doc=" + sd.doc + " score=" + sd.score);
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// PQ AND Mode - Manually creating a phrase query
    /// </summary>
    public virtual void TestZeroPosIncrSloppyPqAnd()
    {
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        int pos = -1;
        foreach (Token tap in INCR_0_QUERY_TOKENS_AND)
        {
            pos += tap.GetPositionIncrement();
            builder.Add(new Term("field", tap.ToString()), pos);
        }

        builder.SetSlop(0);
        DoTestZeroPosIncrSloppy(builder.Build(), 0);
        builder.SetSlop(1);
        DoTestZeroPosIncrSloppy(builder.Build(), 0);
        builder.SetSlop(2);
        DoTestZeroPosIncrSloppy(builder.Build(), 1);
    }

    /// <summary>
    /// MPQ AND Mode - Manually creating a multiple phrase query
    /// </summary>
    public virtual void TestZeroPosIncrSloppyMpqAnd()
    {
        MultiPhraseQuery.Builder mpqb = new MultiPhraseQuery.Builder();
        int pos = -1;
        foreach (Token tap in INCR_0_QUERY_TOKENS_AND)
        {
            pos += tap.GetPositionIncrement();
            // AND logic
            mpqb.Add(new Term[] { new Term("field", tap.ToString()) }, pos);
        }

        DoTestZeroPosIncrSloppy(mpqb.Build(), 0);
        mpqb.SetSlop(1);
        DoTestZeroPosIncrSloppy(mpqb.Build(), 0);
        mpqb.SetSlop(2);
        DoTestZeroPosIncrSloppy(mpqb.Build(), 1);
    }

    /// <summary>
    /// MPQ Combined AND OR Mode - Manually creating a multiple phrase query
    /// </summary>
    public virtual void TestZeroPosIncrSloppyMpqAndOrMatch()
    {
        MultiPhraseQuery.Builder mpqb = new MultiPhraseQuery.Builder();
        foreach (Token[] tap in INCR_0_QUERY_TOKENS_AND_OR_MATCH)
        {
            Term[] terms = TapTerms(tap);
            int pos = tap[0].GetPositionIncrement() - 1;
            // AND logic in pos, OR across lines
            mpqb.Add(terms, pos);
        }

        DoTestZeroPosIncrSloppy(mpqb.Build(), 0);
        mpqb.SetSlop(1);
        DoTestZeroPosIncrSloppy(mpqb.Build(), 0);
        mpqb.SetSlop(2);
        DoTestZeroPosIncrSloppy(mpqb.Build(), 1);
    }

    /// <summary>
    /// MPQ Combined AND OR Mode - Manually creating a multiple phrase query - with no match
    /// </summary>
    public virtual void TestZeroPosIncrSloppyMpqAndOrNoMatch()
    {
        MultiPhraseQuery.Builder mpqb = new MultiPhraseQuery.Builder();
        foreach (Token[] tap in INCR_0_QUERY_TOKENS_AND_OR_NO_MATCHN)
        {
            Term[] terms = TapTerms(tap);
            int pos = tap[0].GetPositionIncrement() - 1;
            // AND logic in pos, OR across lines
            mpqb.Add(terms, pos);
        }

        DoTestZeroPosIncrSloppy(mpqb.Build(), 0);
        mpqb.SetSlop(2);
        DoTestZeroPosIncrSloppy(mpqb.Build(), 0);
    }

    private Term[] TapTerms(Token[] tap)
    {
        Term[] terms = new Term[tap.Length];
        for (int i = 0; i < terms.Length; i++)
        {
            terms[i] = new Term("field", tap[i].ToString());
        }

        return terms;
    }

    public virtual void TestNegativeSlop()
    {
        MultiPhraseQuery.Builder queryBuilder = new MultiPhraseQuery.Builder();
        queryBuilder.Add(new Term("field", "two"));
        queryBuilder.Add(new Term("field", "one"));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            queryBuilder.SetSlop(-2);
        }));
    }
}