using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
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
public class TestWildcardQuery : LuceneTestCase
{
    public virtual void TestEquals()
    {
        WildcardQuery wq1 = new WildcardQuery(new Term("field", "b*a"));
        WildcardQuery wq2 = new WildcardQuery(new Term("field", "b*a"));
        WildcardQuery wq3 = new WildcardQuery(new Term("field", "b*a"));
        // reflexive?
        AssertEquals(wq1, wq2);
        AssertEquals(wq2, wq1);
        // transitive?
        AssertEquals(wq2, wq3);
        AssertEquals(wq1, wq3);
        AssertFalse(wq1.Equals(null));
        FuzzyQuery fq = new FuzzyQuery(new Term("field", "b*a"));
        AssertFalse(wq1.Equals(fq));
        AssertFalse(fq.Equals(wq1));
    }

    /// <summary>
    /// Tests if a WildcardQuery that has no wildcard in the term is rewritten to a single TermQuery.
    /// The boost should be preserved, and the rewrite should return a ConstantScoreQuery if the
    /// WildcardQuery had a ConstantScore rewriteMethod.
    /// </summary>
    public virtual void TestTermWithoutWildcard()
    {
        Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new string[] { "nowildcard", "nowildcardx" });
        IndexReader reader = DirectoryReader.Open(indexStore);
        IndexSearcher searcher = NewSearcher(reader);
        MultiTermQuery wq = new WildcardQuery(new Term("field", "nowildcard"));
        AssertMatches(searcher, wq, 1);
        Query q = searcher.Rewrite(new WildcardQuery(new Term("field", "nowildcard"), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.SCORING_BOOLEAN_REWRITE));
        AssertTrue(q is TermQuery);
        q = searcher.Rewrite(new WildcardQuery(new Term("field", "nowildcard"), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.CONSTANT_SCORE_REWRITE));
        AssertTrue(q is MultiTermQueryConstantScoreWrapper);
        q = searcher.Rewrite(new WildcardQuery(new Term("field", "nowildcard"), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE));
        AssertTrue(q is MultiTermQueryConstantScoreBlendedWrapper);
        q = searcher.Rewrite(new WildcardQuery(new Term("field", "nowildcard"), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.CONSTANT_SCORE_BOOLEAN_REWRITE));
        AssertTrue(q is ConstantScoreQuery);
        reader.Dispose();
        indexStore.Dispose();
    }

    /// <summary>
    /// Tests if a WildcardQuery with an empty term is rewritten to an empty BooleanQuery
    /// </summary>
    public virtual void TestEmptyTerm()
    {
        Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new string[] { "nowildcard", "nowildcardx" });
        IndexReader reader = DirectoryReader.Open(indexStore);
        IndexSearcher searcher = NewSearcher(reader);
        MultiTermQuery wq = new WildcardQuery(new Term("field", ""), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        AssertMatches(searcher, wq, 0);
        Query q = searcher.Rewrite(wq);
        AssertTrue(q is MatchNoDocsQuery);
        reader.Dispose();
        indexStore.Dispose();
    }

    /// <summary>
    /// Tests if a WildcardQuery that has only a trailing * in the term is rewritten to a single
    /// PrefixQuery. The boost and rewriteMethod should be preserved.
    /// </summary>
    public virtual void TestPrefixTerm()
    {
        Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new string[] { "prefix", "prefixx" });
        IndexReader reader = DirectoryReader.Open(indexStore);
        IndexSearcher searcher = NewSearcher(reader);
        MultiTermQuery wq = new WildcardQuery(new Term("field", "prefix*"));
        AssertMatches(searcher, wq, 2);
        wq = new WildcardQuery(new Term("field", "*"));
        AssertMatches(searcher, wq, 2);
        Terms terms = MultiTerms.GetTerms(searcher.GetIndexReader(), "field");
        AssertFalse(wq.GetTermsEnum(terms).GetType().GetSimpleName().Contains("AutomatonTermsEnum"));
        reader.Dispose();
        indexStore.Dispose();
    }

    /// <summary>
    /// Tests Wildcard queries with an asterisk.
    /// </summary>
    public virtual void TestAsterisk()
    {
        Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("body", new string[] { "metal", "metals" });
        IndexReader reader = DirectoryReader.Open(indexStore);
        IndexSearcher searcher = NewSearcher(reader);
        Query query1 = new TermQuery(new Term("body", "metal"));
        Query query2 = new WildcardQuery(new Term("body", "metal*"));
        Query query3 = new WildcardQuery(new Term("body", "m*tal"));
        Query query4 = new WildcardQuery(new Term("body", "m*tal*"));
        Query query5 = new WildcardQuery(new Term("body", "m*tals"));
        BooleanQuery.Builder query6 = new BooleanQuery.Builder();
        query6.Add(query5, BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder query7 = new BooleanQuery.Builder();
        query7.Add(query3, BooleanClause.Occur.SHOULD);
        query7.Add(query5, BooleanClause.Occur.SHOULD);
        // Queries do not automatically lower-case search terms:
        Query query8 = new WildcardQuery(new Term("body", "M*tal*"));
        AssertMatches(searcher, query1, 1);
        AssertMatches(searcher, query2, 2);
        AssertMatches(searcher, query3, 1);
        AssertMatches(searcher, query4, 2);
        AssertMatches(searcher, query5, 1);
        AssertMatches(searcher, query6.Build(), 1);
        AssertMatches(searcher, query7.Build(), 2);
        AssertMatches(searcher, query8, 0);
        AssertMatches(searcher, new WildcardQuery(new Term("body", "*tall")), 0);
        AssertMatches(searcher, new WildcardQuery(new Term("body", "*tal")), 1);
        AssertMatches(searcher, new WildcardQuery(new Term("body", "*tal*")), 2);
        reader.Dispose();
        indexStore.Dispose();
    }

    /// <summary>
    /// Tests Wildcard queries with a question mark.
    /// </summary>
    /// <exception cref = "IOException">if an error occurs</exception>
    public virtual void TestQuestionmark()
    {
        Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("body", new string[] { "metal", "metals", "mXtals", "mXtXls" });
        IndexReader reader = DirectoryReader.Open(indexStore);
        IndexSearcher searcher = NewSearcher(reader);
        Query query1 = new WildcardQuery(new Term("body", "m?tal"));
        Query query2 = new WildcardQuery(new Term("body", "metal?"));
        Query query3 = new WildcardQuery(new Term("body", "metals?"));
        Query query4 = new WildcardQuery(new Term("body", "m?t?ls"));
        Query query5 = new WildcardQuery(new Term("body", "M?t?ls"));
        Query query6 = new WildcardQuery(new Term("body", "meta??"));
        AssertMatches(searcher, query1, 1);
        AssertMatches(searcher, query2, 1);
        AssertMatches(searcher, query3, 0);
        AssertMatches(searcher, query4, 3);
        AssertMatches(searcher, query5, 0);
        // Query: 'meta??' matches 'metals' not 'metal'
        AssertMatches(searcher, query6, 1);
        reader.Dispose();
        indexStore.Dispose();
    }

    /// <summary>
    /// Tests if wildcard escaping works
    /// </summary>
    public virtual void TestEscapes()
    {
        Org.Apache.Lucene.Store.Directory indexStore = GetIndexStore("field", new string[] { "foo*bar", "foo??bar", "fooCDbar", "fooSOMETHINGbar", "foo\\" });
        IndexReader reader = DirectoryReader.Open(indexStore);
        IndexSearcher searcher = NewSearcher(reader);
        // without escape: matches foo??bar, fooCDbar, foo*bar, and fooSOMETHINGbar
        WildcardQuery unescaped = new WildcardQuery(new Term("field", "foo*bar"));
        AssertMatches(searcher, unescaped, 4);
        // with escape: only matches foo*bar
        WildcardQuery escaped = new WildcardQuery(new Term("field", "foo\\*bar"));
        AssertMatches(searcher, escaped, 1);
        // without escape: matches foo??bar and fooCDbar
        unescaped = new WildcardQuery(new Term("field", "foo??bar"));
        AssertMatches(searcher, unescaped, 2);
        // with escape: matches foo??bar only
        escaped = new WildcardQuery(new Term("field", "foo\\?\\?bar"));
        AssertMatches(searcher, escaped, 1);
        // check escaping at end: lenient parse yields "foo\"
        WildcardQuery atEnd = new WildcardQuery(new Term("field", "foo\\"));
        AssertMatches(searcher, atEnd, 1);
        reader.Dispose();
        indexStore.Dispose();
    }

    private Org.Apache.Lucene.Store.Directory GetIndexStore(string field, string[] contents)
    {
        Org.Apache.Lucene.Store.Directory indexStore = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore);
        for (int i = 0; i < contents.Length; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField(field, contents[i], Field.Store.YES));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        return indexStore;
    }

    private void AssertMatches(IndexSearcher searcher, Query q, int expectedMatches)
    {
        ScoreDoc[] result = searcher.Search(q, 1000).scoreDocs;
        AssertEquals(expectedMatches, result.Length);
    }

    /// <summary>
    /// Test that wild card queries are parsed to the correct type and are searched correctly. This
    /// test looks at both parsing and execution of wildcard queries. Although placed here, it also
    /// tests prefix queries, verifying that prefix queries are not parsed into wild card queries, and
    /// vice-versa.
    /// </summary>
    public virtual void TestParsingAndSearching()
    {
        string field = "content";
        string[] docs = new[]
        {
            "\\ abcdefg1",
            "\\79 hijklmn1",
            "\\\\ opqrstu1"
        };
        // queries that should find all docs
        Query[] matchAll = new[]
        {
            new WildcardQuery(new Term(field, "*")),
            new WildcardQuery(new Term(field, "*1")),
            new WildcardQuery(new Term(field, "**1")),
            new WildcardQuery(new Term(field, "*?")),
            new WildcardQuery(new Term(field, "*?1")),
            new WildcardQuery(new Term(field, "?*1")),
            new WildcardQuery(new Term(field, "**")),
            new WildcardQuery(new Term(field, "***")),
            new WildcardQuery(new Term(field, "\\\\*"))
        };
        // queries that should find no docs
        Query[] matchNone = new[]
        {
            new WildcardQuery(new Term(field, "a*h")),
            new WildcardQuery(new Term(field, "a?h")),
            new WildcardQuery(new Term(field, "*a*h")),
            new WildcardQuery(new Term(field, "?a")),
            new WildcardQuery(new Term(field, "a?"))
        };
        PrefixQuery[][] matchOneDocPrefix = new[]
        {
            new[]
            {
                new PrefixQuery(new Term(field, "a")),
                new PrefixQuery(new Term(field, "ab")),
                new PrefixQuery(new Term(field, "abc"))
            },
            new[]
            {
                new PrefixQuery(new Term(field, "h")),
                new PrefixQuery(new Term(field, "hi")),
                new PrefixQuery(new Term(field, "hij")),
                new PrefixQuery(new Term(field, "\\7"))
            },
            new[]
            {
                new PrefixQuery(new Term(field, "o")),
                new PrefixQuery(new Term(field, "op")),
                new PrefixQuery(new Term(field, "opq")),
                new PrefixQuery(new Term(field, "\\\\"))
            }
        };
        WildcardQuery[][] matchOneDocWild = new[]
        {
            new[]
            {
                new WildcardQuery(new Term(field, "*a*")),
                new WildcardQuery(new Term(field, "*ab*")),
                new WildcardQuery(new Term(field, "*abc**")),
                new WildcardQuery(new Term(field, "ab*e*")),
                new WildcardQuery(new Term(field, "*g?")),
                new WildcardQuery(new Term(field, "*f?1"))
            },
            new[]
            {
                new WildcardQuery(new Term(field, "*h*")),
                new WildcardQuery(new Term(field, "*hi*")),
                new WildcardQuery(new Term(field, "*hij**")),
                new WildcardQuery(new Term(field, "hi*k*")),
                new WildcardQuery(new Term(field, "*n?")),
                new WildcardQuery(new Term(field, "*m?1")),
                new WildcardQuery(new Term(field, "hij**"))
            },
            new[]
            {
                new WildcardQuery(new Term(field, "*o*")),
                new WildcardQuery(new Term(field, "*op*")),
                new WildcardQuery(new Term(field, "*opq**")),
                new WildcardQuery(new Term(field, "op*q*")),
                new WildcardQuery(new Term(field, "*u?")),
                new WildcardQuery(new Term(field, "*t?1")),
                new WildcardQuery(new Term(field, "opq**"))
            }
        };
        // prepare the index
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(NewLogMergePolicy()));
        for (int i = 0; i < docs.Length; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewTextField(field, docs[i], Field.Store.NO));
            iw.AddDocument(doc);
        }

        iw.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        // test queries that must find all
        foreach (Query q in matchAll)
        {
            if (VERBOSE)
                System.@out.Println("matchAll: q=" + q + " " + q.GetType().GetName());
            ScoreDoc[] hits = searcher.Search(q, 1000).scoreDocs;
            AssertEquals(docs.Length, hits.Length);
        }

        // test queries that must find none
        foreach (Query q in matchNone)
        {
            if (VERBOSE)
                System.@out.Println("matchNone: q=" + q + " " + q.GetType().GetName());
            ScoreDoc[] hits = searcher.Search(q, 1000).scoreDocs;
            AssertEquals(0, hits.Length);
        }

        // thest the prefi queries find only one doc
        for (int i = 0; i < matchOneDocPrefix.Length; i++)
        {
            for (int j = 0; j < matchOneDocPrefix[i].Length; j++)
            {
                Query q = matchOneDocPrefix[i][j];
                if (VERBOSE)
                    System.@out.Println("match 1 prefix: doc=" + docs[i] + " q=" + q + " " + q.GetType().GetName());
                ScoreDoc[] hits = searcher.Search(q, 1000).scoreDocs;
                AssertEquals(1, hits.Length);
                AssertEquals(i, hits[0].doc);
            }
        }

        // test the wildcard queries find only one doc
        for (int i = 0; i < matchOneDocWild.Length; i++)
        {
            for (int j = 0; j < matchOneDocWild[i].Length; j++)
            {
                Query q = matchOneDocWild[i][j];
                if (VERBOSE)
                    System.@out.Println("match 1 wild: doc=" + docs[i] + " q=" + q + " " + q.GetType().GetName());
                ScoreDoc[] hits = searcher.Search(q, 1000).scoreDocs;
                AssertEquals(1, hits.Length);
                AssertEquals(i, hits[0].doc);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Tests large Wildcard queries
    /// </summary>
    public virtual void TestLarge()
    {
        // big string from a user
        string big = "{group-bm-http-server-02083.node.dm.reg,group-bm-http-server-02082.node.dm.reg,group-bm-http-server-02081.node.dm.reg,group-bm-http-server-02080.node.dm.reg,group-bm-http-server-02079.node.dm.reg,group-bm-http-server-02078.node.dm.reg,group-bm-http-server-02077.node.dm.reg,group-bm-http-server-02076.node.dm.reg,group-bm-http-server-02073.node.dm.reg,group-bm-http-server-02070.node.dm.reg,group-bm-http-server-02067.node.dm.reg,group-bm-http-server-02064.node.dm.reg,group-bm-http-server-02029.node.dm.reg,group-bm-http-server-02028.node.dm.reg,group-bm-http-server-02027.node.dm.reg,group-bm-http-server-02026.node.dm.reg,group-bm-http-server-02025.node.dm.reg,group-bm-http-server-02023.node.dm.reg,group-bm-http-server-02022.node.dm.reg,group-bm-http-server-02021.node.dm.reg,group-bm-http-server-02020.node.dm.reg,group-bm-http-server-02019.node.dm.reg,group-bm-http-server-02018.node.dm.reg,group-bm-http-server-02016.node.dm.reg,group-bm-http-server-02015.node.dm.reg,group-bm-http-server-02014.node.dm.reg,group-bm-http-server-02009.node.dm.reg,group-bm-http-server-02007.node.dm.reg,group-bm-http-server-02004.node.dm.reg,group-bm-http-server-02003.node.dm.reg,group-bm-http-server-02002.node.dm.reg,group-bm-http-server-01311.node.dm.reg,group-bm-http-server-01309.node.dm.reg,group-bm-http-server-01307.node.dm.reg}";
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewStringField("body", big, Field.Store.YES));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        Query query = new WildcardQuery(new Term("body", big + "*"));
        AssertMatches(searcher, query, 1);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestCostEstimate()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 1000; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("body", "foo bar", Field.Store.NO));
            writer.AddDocument(doc);
            doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("body", "foo wuzzle", Field.Store.NO));
            writer.AddDocument(doc);
            doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(NewStringField("body", "bar " + i, Field.Store.NO));
            writer.AddDocument(doc);
        }

        writer.Flush();
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        LeafReaderContext lrc = reader.Leaves()[0];
        WildcardQuery query = new WildcardQuery(new Term("body", "foo*"));
        Query rewritten = searcher.Rewrite(query);
        Weight weight = rewritten.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1.0F);
        ScorerSupplier supplier = weight.ScorerSupplier(lrc);
        // Sum the terms doc freqs
        AssertEquals(2000, supplier.Cost());
        query = new WildcardQuery(new Term("body", "bar*"));
        rewritten = searcher.Rewrite(query);
        weight = rewritten.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, 1.0F);
        supplier = weight.ScorerSupplier(lrc);
        // Too many terms, assume worst-case all terms match
        AssertEquals(3000, supplier.Cost());
        reader.Dispose();
        dir.Dispose();
    }
}