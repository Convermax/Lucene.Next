using Org.Apache.Lucene.Index;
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
public class TestSloppyPhraseQuery2 : SearchEquivalenceTestBase
{
    /// <summary>
    /// "A B"~N ⊆ "A B"~N+1
    /// </summary>
    public virtual void TestIncreasingSloppiness()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery q1 = new PhraseQuery(i, t1.Field(), t1.Bytes(), t2.Bytes());
            PhraseQuery q2 = new PhraseQuery(i + 1, t1.Field(), t1.Bytes(), t2.Bytes());
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// same as the above with posincr
    /// </summary>
    public virtual void TestIncreasingSloppinessWithHoles()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            builder.Add(t1, 0);
            builder.Add(t2, 2);
            builder.SetSlop(i);
            PhraseQuery q1 = builder.Build();
            builder.SetSlop(i + 1);
            PhraseQuery q2 = builder.Build();
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// "A B C"~N ⊆ "A B C"~N+1
    /// </summary>
    public virtual void TestIncreasingSloppiness3()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery q1 = new PhraseQuery(i, t1.Field(), t1.Bytes(), t2.Bytes(), t3.Bytes());
            PhraseQuery q2 = new PhraseQuery(i + 1, t1.Field(), t1.Bytes(), t2.Bytes(), t3.Bytes());
            AssertSubsetOf(q1, q2);
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// same as the above with posincr
    /// </summary>
    public virtual void TestIncreasingSloppiness3WithHoles()
    {
        Term t1 = RandomTerm();
        Term t2 = RandomTerm();
        Term t3 = RandomTerm();
        int pos1 = 1 + Random().NextInt(3);
        int pos2 = pos1 + 1 + Random().NextInt(3);
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            builder.Add(t1, 0);
            builder.Add(t2, pos1);
            builder.Add(t3, pos2);
            builder.SetSlop(i);
            PhraseQuery q1 = builder.Build();
            builder.SetSlop(i + 1);
            PhraseQuery q2 = builder.Build();
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// "A A"~N ⊆ "A A"~N+1
    /// </summary>
    public virtual void TestRepetitiveIncreasingSloppiness()
    {
        Term t = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery q1 = new PhraseQuery(i, t.Field(), t.Bytes(), t.Bytes());
            PhraseQuery q2 = new PhraseQuery(i + 1, t.Field(), t.Bytes(), t.Bytes());
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// same as the above with posincr
    /// </summary>
    public virtual void TestRepetitiveIncreasingSloppinessWithHoles()
    {
        Term t = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            builder.Add(t, 0);
            builder.Add(t, 2);
            builder.SetSlop(i);
            PhraseQuery q1 = builder.Build();
            builder.SetSlop(i + 1);
            PhraseQuery q2 = builder.Build();
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// "A A A"~N ⊆ "A A A"~N+1
    /// </summary>
    public virtual void TestRepetitiveIncreasingSloppiness3()
    {
        Term t = RandomTerm();
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery q1 = new PhraseQuery(i, t.Field(), t.Bytes(), t.Bytes(), t.Bytes());
            PhraseQuery q2 = new PhraseQuery(i + 1, t.Field(), t.Bytes(), t.Bytes(), t.Bytes());
            AssertSubsetOf(q1, q2);
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// same as the above with posincr
    /// </summary>
    public virtual void TestRepetitiveIncreasingSloppiness3WithHoles()
    {
        Term t = RandomTerm();
        int pos1 = 1 + Random().NextInt(3);
        int pos2 = pos1 + 1 + Random().NextInt(3);
        for (int i = 0; i < 10; i++)
        {
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            builder.Add(t, 0);
            builder.Add(t, pos1);
            builder.Add(t, pos2);
            builder.SetSlop(i);
            PhraseQuery q1 = builder.Build();
            builder.SetSlop(i + 1);
            PhraseQuery q2 = builder.Build();
            AssertSubsetOf(q1, q2);
            AssertSubsetOf(q1, q2);
        }
    }

    /// <summary>
    /// MultiPhraseQuery~N ⊆ MultiPhraseQuery~N+1
    /// </summary>
    public virtual void TestRandomIncreasingSloppiness()
    {
        long seed = Random().NextLong();
        for (int i = 0; i < 10; i++)
        {
            MultiPhraseQuery q1 = RandomPhraseQuery(seed);
            MultiPhraseQuery q2 = RandomPhraseQuery(seed);
            q1 = new MultiPhraseQuery.Builder(q1).SetSlop(i).Build();
            q2 = new MultiPhraseQuery.Builder(q2).SetSlop(i + 1).Build();
            AssertSubsetOf(q1, q2);
        }
    }

    private MultiPhraseQuery RandomPhraseQuery(long seed)
    {
        Random random = new Random(seed);
        int length = TestUtil.NextInt(random, 2, 5);
        MultiPhraseQuery.Builder pqb = new MultiPhraseQuery.Builder();
        int position = 0;
        for (int i = 0; i < length; i++)
        {
            int depth = TestUtil.NextInt(random, 1, 3);
            Term[] terms = new Term[depth];
            for (int j = 0; j < depth; j++)
            {
                terms[j] = new Term("field", "" + (char)(TestUtil.NextInt(random, 'a', 'z')));
            }

            pqb.Add(terms, position);
            position += TestUtil.NextInt(random, 1, 3);
        }

        return pqb.Build();
    }
}