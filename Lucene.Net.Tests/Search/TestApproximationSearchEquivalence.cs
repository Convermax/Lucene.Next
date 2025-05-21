using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Tests.Search;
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
public class TestApproximationSearchEquivalence : SearchEquivalenceTestBase
{
    public virtual void TestConjunction()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.MUST);
        bq1.Add(q2, Occur.MUST);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new RandomApproximationQuery(q1, Random()), Occur.MUST);
        bq2.Add(new RandomApproximationQuery(q2, Random()), Occur.MUST);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestNestedConjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.MUST);
        bq1.Add(q2, Occur.MUST);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.MUST);
        bq2.Add(q3, Occur.MUST);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.MUST);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.MUST);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.MUST);
        bq4.Add(q3, Occur.MUST);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestDisjunction()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.SHOULD);
        bq1.Add(q2, Occur.SHOULD);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new RandomApproximationQuery(q1, Random()), Occur.SHOULD);
        bq2.Add(new RandomApproximationQuery(q2, Random()), Occur.SHOULD);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestNestedDisjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.SHOULD);
        bq1.Add(q2, Occur.SHOULD);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.SHOULD);
        bq2.Add(q3, Occur.SHOULD);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.SHOULD);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.SHOULD);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.SHOULD);
        bq4.Add(q3, Occur.SHOULD);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestDisjunctionInConjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.SHOULD);
        bq1.Add(q2, Occur.SHOULD);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.MUST);
        bq2.Add(q3, Occur.MUST);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.SHOULD);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.SHOULD);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.MUST);
        bq4.Add(q3, Occur.MUST);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestConjunctionInDisjunction()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.MUST);
        bq1.Add(q2, Occur.MUST);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.SHOULD);
        bq2.Add(q3, Occur.SHOULD);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.MUST);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.MUST);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.SHOULD);
        bq4.Add(q3, Occur.SHOULD);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestConstantScore()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(new ConstantScoreQuery(q1), Occur.MUST);
        bq1.Add(new ConstantScoreQuery(q2), Occur.MUST);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new ConstantScoreQuery(new RandomApproximationQuery(q1, Random())), Occur.MUST);
        bq2.Add(new ConstantScoreQuery(new RandomApproximationQuery(q2, Random())), Occur.MUST);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestExclusion()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.MUST);
        bq1.Add(q2, Occur.MUST_NOT);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new RandomApproximationQuery(q1, Random()), Occur.MUST);
        bq2.Add(new RandomApproximationQuery(q2, Random()), Occur.MUST_NOT);
        AssertSameScores(bq1.Build(), bq2.Build());
    }

    public virtual void TestNestedExclusion()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.MUST);
        bq1.Add(q2, Occur.MUST_NOT);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.MUST);
        bq2.Add(q3, Occur.MUST);
        // Both req and excl have approximations
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.MUST);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.MUST_NOT);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.MUST);
        bq4.Add(q3, Occur.MUST);
        AssertSameScores(bq2.Build(), bq4.Build());
        // Only req has an approximation
        bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.MUST);
        bq3.Add(q2, Occur.MUST_NOT);
        bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.MUST);
        bq4.Add(q3, Occur.MUST);
        AssertSameScores(bq2.Build(), bq4.Build());
        // Only excl has an approximation
        bq3 = new BooleanQuery.Builder();
        bq3.Add(q1, Occur.MUST);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.MUST_NOT);
        bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.MUST);
        bq4.Add(q3, Occur.MUST);
        AssertSameScores(bq2.Build(), bq4.Build());
    }

    public virtual void TestReqOpt()
    {
        Term t1 = RandomTerm();
        Term t2;
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        Term t3 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        TermQuery q2 = new TermQuery(t2);
        TermQuery q3 = new TermQuery(t3);
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(q1, Occur.MUST);
        bq1.Add(q2, Occur.SHOULD);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(bq1.Build(), Occur.MUST);
        bq2.Add(q3, Occur.MUST);
        BooleanQuery.Builder bq3 = new BooleanQuery.Builder();
        bq3.Add(new RandomApproximationQuery(q1, Random()), Occur.MUST);
        bq3.Add(new RandomApproximationQuery(q2, Random()), Occur.SHOULD);
        BooleanQuery.Builder bq4 = new BooleanQuery.Builder();
        bq4.Add(bq3.Build(), Occur.MUST);
        bq4.Add(q3, Occur.MUST);
        AssertSameScores(bq2.Build(), bq4.Build());
    }
}