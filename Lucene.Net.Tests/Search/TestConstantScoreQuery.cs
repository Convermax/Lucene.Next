using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestConstantScoreQuery : LuceneTestCase
{
    public virtual void TestCSQ()
    {
        Query q1 = new ConstantScoreQuery(new TermQuery(new Term("a", "b")));
        Query q2 = new ConstantScoreQuery(new TermQuery(new Term("a", "c")));
        Query q3 = new ConstantScoreQuery(TermRangeQuery.NewStringRange("a", "b", "c", true, true));
        QueryUtils.Check(q1);
        QueryUtils.Check(q2);
        QueryUtils.CheckEqual(q1, q1);
        QueryUtils.CheckEqual(q2, q2);
        QueryUtils.CheckEqual(q3, q3);
        QueryUtils.CheckUnequal(q1, q2);
        QueryUtils.CheckUnequal(q2, q3);
        QueryUtils.CheckUnequal(q1, q3);
        QueryUtils.CheckUnequal(q1, new TermQuery(new Term("a", "b")));
    }

    // a query for which other queries don't have special rewrite rules
    private class QueryWrapper : Query
    {
        private readonly Query @in;
        internal QueryWrapper(Query @in)
        {
            this.@in = @in;
        }

        public override string ToString(string field)
        {
            return "MockQuery";
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return @in.CreateWeight(searcher, scoreMode, boost);
        }

        public override void Visit(QueryVisitor visitor)
        {
            @in.Visit(visitor);
        }

        public override bool Equals(object other)
        {
            return SameClassAs(other) && @in.Equals(((QueryWrapper)(other)).@in);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + @in.GetHashCode();
        }
    }

    public virtual void TestConstantScoreQueryAndFilter()
    {
        Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "a", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(NewStringField("field", "b", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        w.Dispose();
        Query filterB = new QueryWrapper(new TermQuery(new Term("field", "b")));
        Query query = new ConstantScoreQuery(filterB);
        IndexSearcher s = NewSearcher(r);
        Query filtered = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(filterB, Occur.FILTER).Build();
        // Query for field:b, Filter field:b
        AssertEquals(1, s.Count(filtered));
        Query filterA = new QueryWrapper(new TermQuery(new Term("field", "a")));
        query = new ConstantScoreQuery(filterA);
        filtered = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(filterB, Occur.FILTER).Build();
        // Query field:b, Filter field:a
        AssertEquals(0, s.Count(filtered));
        r.Dispose();
        d.Dispose();
    }

    public virtual void TestPropagatesApproximations()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // to still have approximations
        searcher.SetQueryCache(null);
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        Query q = searcher.Rewrite(new ConstantScoreQuery(pq));
        Weight weight = searcher.CreateWeight(q, ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(searcher.GetIndexReader().Leaves()[0]);
        AssertNotNull(scorer.TwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRewriteBubblesUpMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query = new ConstantScoreQuery(MatchNoDocsQuery.INSTANCE);
        AssertEquals(MatchNoDocsQuery.INSTANCE, searcher.Rewrite(query));
    }
}