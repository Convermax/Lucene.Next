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
public class TestSimpleSearchEquivalence : SearchEquivalenceTestBase
{
    // TODO: we could go a little crazy for a lot of these,
    // but these are just simple minimal cases in case something
    // goes horribly wrong. Put more intense tests elsewhere.
    /// <summary>
    /// A ⊆ (A B)
    /// </summary>
    public virtual void TestTermVersusBooleanOr()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.SHOULD);
        q2.Add(new TermQuery(t2), Occur.SHOULD);
        AssertSubsetOf(q1, q2.Build());
    }

    /// <summary>
    /// A ⊆ (+A B)
    /// </summary>
    public virtual void TestTermVersusBooleanReqOpt()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        TermQuery q1 = new TermQuery(t1);
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.MUST);
        q2.Add(new TermQuery(t2), Occur.SHOULD);
        AssertSubsetOf(q1, q2.Build());
    }

    /// <summary>
    /// (A -B) ⊆ A
    /// </summary>
    public virtual void TestBooleanReqExclVersusTerm()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(new TermQuery(t1), Occur.MUST);
        q1.Add(new TermQuery(t2), Occur.MUST_NOT);
        TermQuery q2 = new TermQuery(t1);
        AssertSubsetOf(q1.Build(), q2);
    }

    /// <summary>
    /// (+A +B) ⊆ (A B)
    /// </summary>
    public virtual void TestBooleanAndVersusBooleanOr()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(new TermQuery(t1), Occur.SHOULD);
        q1.Add(new TermQuery(t2), Occur.SHOULD);
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.SHOULD);
        q2.Add(new TermQuery(t2), Occur.SHOULD);
        AssertSubsetOf(q1.Build(), q2.Build());
    }

    /// <summary>
    /// (A B) = (A | B)
    /// </summary>
    public virtual void TestDisjunctionSumVersusDisjunctionMax()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        BooleanQuery.Builder q1 = new BooleanQuery.Builder();
        q1.Add(new TermQuery(t1), Occur.SHOULD);
        q1.Add(new TermQuery(t2), Occur.SHOULD);
        DisjunctionMaxQuery q2 = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(t1), new TermQuery(t2)), 0.5F);
        AssertSameSet(q1.Build(), q2);
    }

    /// <summary>
    /// "A B" ⊆ (+A +B)
    /// </summary>
    public virtual void TestExactPhraseVersusBooleanAnd()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery q1 = new PhraseQuery(t1.Field(), t1.Bytes(), t2.Bytes());
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.MUST);
        q2.Add(new TermQuery(t2), Occur.MUST);
        AssertSubsetOf(q1, q2.Build());
    }

    /// <summary>
    /// same as above, with posincs
    /// </summary>
    public virtual void TestExactPhraseVersusBooleanAndWithHoles()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(t1, 0);
        builder.Add(t2, 2);
        PhraseQuery q1 = builder.Build();
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.MUST);
        q2.Add(new TermQuery(t2), Occur.MUST);
        AssertSubsetOf(q1, q2.Build());
    }

    /// <summary>
    /// "A B" ⊆ "A B"~1
    /// </summary>
    public virtual void TestPhraseVersusSloppyPhrase()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery q1 = new PhraseQuery(t1.Field(), t1.Bytes(), t2.Bytes());
        PhraseQuery q2 = new PhraseQuery(1, t1.Field(), t1.Bytes(), t2.Bytes());
        AssertSubsetOf(q1, q2);
    }

    /// <summary>
    /// same as above, with posincs
    /// </summary>
    public virtual void TestPhraseVersusSloppyPhraseWithHoles()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(t1, 0);
        builder.Add(t2, 2);
        PhraseQuery q1 = builder.Build();
        builder.SetSlop(2);
        PhraseQuery q2 = builder.Build();
        AssertSubsetOf(q1, q2);
    }

    /// <summary>
    /// "A B" ⊆ "A (B C)"
    /// </summary>
    public virtual void TestExactPhraseVersusMultiPhrase()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery q1 = new PhraseQuery(t1.Field(), t1.Bytes(), t2.Bytes());
        Term t3 = RandomTerm();
        MultiPhraseQuery.Builder q2b = new MultiPhraseQuery.Builder();
        q2b.Add(t1);
        q2b.Add(new Term[] { t2, t3 });
        AssertSubsetOf(q1, q2b.Build());
    }

    /// <summary>
    /// same as above, with posincs
    /// </summary>
    public virtual void TestExactPhraseVersusMultiPhraseWithHoles()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(t1, 0);
        builder.Add(t2, 2);
        PhraseQuery q1 = builder.Build();
        Term t3 = RandomTerm();
        MultiPhraseQuery.Builder q2b = new MultiPhraseQuery.Builder();
        q2b.Add(t1);
        q2b.Add(new Term[] { t2, t3 }, 2);
        AssertSubsetOf(q1, q2b.Build());
    }

    /// <summary>
    /// "A B"~∞ = +A +B if A != B
    /// </summary>
    public virtual void TestSloppyPhraseVersusBooleanAnd()
    {
        Term t1 = RandomTerm();
        Term t2 = null;
        // semantics differ from SpanNear: SloppyPhrase handles repeats,
        // so we must ensure t1 != t2
        do
        {
            t2 = RandomTerm();
        }
        while (t1.Equals(t2));
        PhraseQuery q1 = new PhraseQuery(int.MaxValue, t1.Field(), t1.Bytes(), t2.Bytes());
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.MUST);
        q2.Add(new TermQuery(t2), Occur.MUST);
        AssertSameSet(q1, q2.Build());
    }

    /// <summary>
    /// Phrase positions are relative.
    /// </summary>
    public virtual void TestPhraseRelativePositions()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery q1 = new PhraseQuery(t1.Field(), t1.Bytes(), t2.Bytes());
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(t1, 10000);
        builder.Add(t2, 10001);
        PhraseQuery q2 = builder.Build();
        AssertSameScores(q1, q2);
    }

    /// <summary>
    /// Sloppy-phrase positions are relative.
    /// </summary>
    public virtual void TestSloppyPhraseRelativePositions()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        PhraseQuery q1 = new PhraseQuery(2, t1.Field(), t1.Bytes(), t2.Bytes());
        PhraseQuery.Builder builder = new PhraseQuery.Builder();
        builder.Add(t1, 10000);
        builder.Add(t2, 10001);
        builder.SetSlop(2);
        PhraseQuery q2 = builder.Build();
        AssertSameScores(q1, q2);
    }

    public virtual void TestBoostQuerySimplification()
    {
        float b1 = Random().NextFloat() * 10;
        float b2 = Random().NextFloat() * 10;
        Term term = RandomTerm();
        Query q1 = new BoostQuery(new BoostQuery(new TermQuery(term), b2), b1);
        // Use AssertingQuery to prevent BoostQuery from merging inner and outer boosts
        Query q2 = new BoostQuery(new AssertingQuery(Random(), new BoostQuery(new TermQuery(term), b2)), b1);
        AssertSameScores(q1, q2);
    }

    public virtual void TestBooleanBoostPropagation()
    {
        float boost1 = Random().NextFloat();
        Query tq = new BoostQuery(new TermQuery(RandomTerm()), boost1);
        float boost2 = Random().NextFloat();
        // Applying boost2 over the term or boolean query should have the same effect
        Query q1 = new BoostQuery(tq, boost2);
        Query q2 = new BooleanQuery.Builder().Add(tq, Occur.MUST).Add(tq, Occur.FILTER).Build();
        q2 = new BoostQuery(q2, boost2);
        AssertSameScores(q1, q2);
    }

    public virtual void TestBooleanOrVsSynonym()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        AssertEquals(t1.Field(), t2.Field());
        SynonymQuery q1 = new SynonymQuery.Builder(t1.Field()).AddTerm(t1).AddTerm(t2).Build();
        BooleanQuery.Builder q2 = new BooleanQuery.Builder();
        q2.Add(new TermQuery(t1), Occur.SHOULD);
        q2.Add(new TermQuery(t2), Occur.SHOULD);
        AssertSameSet(q1, q2.Build());
    }
}