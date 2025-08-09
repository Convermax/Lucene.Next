using Lucene.Index;
using Lucene.Search;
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

namespace Lucene.Queries.Spans;
public class TestSpanQueryVisitor : LuceneTestCase
{
    private static readonly Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("field1", "t1")), BooleanClause.Occur.MUST).Add(new BooleanQuery.Builder().Add(new TermQuery(new Term("field1", "tm2")), BooleanClause.Occur.SHOULD).Add(new BoostQuery(new TermQuery(new Term("field1", "tm3")), 2), BooleanClause.Occur.SHOULD).Build(), BooleanClause.Occur.MUST).Add(new BoostQuery(new PhraseQuery.Builder().Add(new Term("field1", "term4")).Add(new Term("field1", "term5")).Build(), 3), BooleanClause.Occur.MUST).Add(new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term("field1", "term6")), new SpanTermQuery(new Term("field1", "term7")) }, 2, true), BooleanClause.Occur.MUST).Add(new TermQuery(new Term("field1", "term8")), BooleanClause.Occur.MUST_NOT).Add(new PrefixQuery(new Term("field1", "term9")), BooleanClause.Occur.SHOULD).Add(new BoostQuery(new BooleanQuery.Builder().Add(new BoostQuery(new TermQuery(new Term("field2", "term10")), 3), BooleanClause.Occur.MUST).Build(), 2), BooleanClause.Occur.SHOULD).Build();
    public virtual void TestExtractTermsEquivalent()
    {
        HashSet<Term> terms = new HashSet<Term>();
        HashSet<Term> expected = new HashSet<Term>(DummyArrays.AsList(new Term("field1", "t1"), new Term("field1", "tm2"), new Term("field1", "tm3"), new Term("field1", "term4"), new Term("field1", "term5"), new Term("field1", "term6"), new Term("field1", "term7"), new Term("field2", "term10")));
        query.Visit(QueryVisitor.TermCollector(terms));
        AssertEquals(expected, terms);
    }
}