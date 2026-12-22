using Lucene.Index;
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

using static System.MatcherAssert.Matchers;
namespace Lucene.Search;
public class TestMaxClauseLimit : LuceneTestCase
{
    public virtual void TestIllegalArgumentExceptionOnZero()
    {
        int current = IndexSearcher.GetMaxClauseCount();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            IndexSearcher.SetMaxClauseCount(0);
        }));
        AssertEquals("attempt to change to 0 should have failed w/o modifying", current, IndexSearcher.GetMaxClauseCount());
    }

    public virtual void TestFlattenInnerDisjunctionsWithMoreThan1024Terms()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery.Builder builder1024 = new BooleanQuery.Builder();
        for (int i = 0; i < 1024; i++)
        {
            builder1024.Add(new TermQuery(new Term("foo", "bar-" + i)), BooleanClause.Occur.SHOULD);
        }

        Query inner = builder1024.Build();
        Query query = new BooleanQuery.Builder().Add(inner, BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), BooleanClause.Occur.SHOULD).Build();
        Exception e = ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            searcher.Rewrite(query);
        }));
        AssertThat("Should have been caught during flattening and not required full nested walk", e, Not(InstanceOf(typeof(IndexSearcher.TooManyNestedClauses))));
    }

    public virtual void TestLargeTermsNestedFirst()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery.Builder nestedBuilder = new BooleanQuery.Builder();
        nestedBuilder.SetMinimumNumberShouldMatch(5);
        for (int i = 0; i < 600; i++)
        {
            nestedBuilder.Add(new TermQuery(new Term("foo", "bar-" + i)), BooleanClause.Occur.SHOULD);
        }

        Query inner = nestedBuilder.Build();
        BooleanQuery.Builder builderMixed = new BooleanQuery.Builder().Add(inner, BooleanClause.Occur.SHOULD);
        builderMixed.SetMinimumNumberShouldMatch(5);
        for (int i = 0; i < 600; i++)
        {
            builderMixed.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
        }

        Query query = builderMixed.Build();
        // Can't be flattened, but high clause count should still be cause during nested walk...
        ExpectThrows<IndexSearcher.TooManyNestedClauses>(typeof(IndexSearcher.TooManyNestedClauses), (() =>
        {
            searcher.Rewrite(query);
        }));
    }

    public virtual void TestLargeTermsNestedLast()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        BooleanQuery.Builder nestedBuilder = new BooleanQuery.Builder();
        nestedBuilder.SetMinimumNumberShouldMatch(5);
        for (int i = 0; i < 600; i++)
        {
            nestedBuilder.Add(new TermQuery(new Term("foo", "bar-" + i)), BooleanClause.Occur.SHOULD);
        }

        Query inner = nestedBuilder.Build();
        BooleanQuery.Builder builderMixed = new BooleanQuery.Builder();
        builderMixed.SetMinimumNumberShouldMatch(5);
        for (int i = 0; i < 600; i++)
        {
            builderMixed.Add(new TermQuery(new Term("foo", "bar")), BooleanClause.Occur.SHOULD);
        }

        builderMixed.Add(inner, BooleanClause.Occur.SHOULD);
        Query query = builderMixed.Build();
        // Can't be flattened, but high clause count should still be cause during nested walk...
        ExpectThrows<IndexSearcher.TooManyNestedClauses>(typeof(IndexSearcher.TooManyNestedClauses), (() =>
        {
            searcher.Rewrite(query);
        }));
    }

    public virtual void TestLargeDisjunctionMaxQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query[] clausesQueryArray = new Query[1050];
        for (int i = 0; i < 1049; i++)
        {
            clausesQueryArray[i] = new TermQuery(new Term("field", "a"));
        }

        PhraseQuery pq = new PhraseQuery("field", new string[0]);
        clausesQueryArray[1049] = pq;
        DisjunctionMaxQuery dmq = new DisjunctionMaxQuery(DummyArrays.AsList(clausesQueryArray), 0.5F);
        // Can't be flattened, but high clause count should still be cause during nested walk...
        ExpectThrows<IndexSearcher.TooManyNestedClauses>(typeof(IndexSearcher.TooManyNestedClauses), (() =>
        {
            searcher.Rewrite(dmq);
        }));
    }

    public virtual void TestMultiExactWithRepeats()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        for (int i = 0; i < 1050; i++)
        {
            qb.Add(new Term[] { new Term("foo", "bar-" + i), new Term("foo", "bar+" + i) }, 0);
        }

        // Can't be flattened, but high clause count should still be cause during nested walk...
        ExpectThrows<IndexSearcher.TooManyNestedClauses>(typeof(IndexSearcher.TooManyNestedClauses), (() =>
        {
            searcher.Rewrite(qb.Build());
        }));
    }
}